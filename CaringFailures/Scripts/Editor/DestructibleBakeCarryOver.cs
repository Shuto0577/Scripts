using System.Collections.Generic;
using RipVertices.QuickDestruction.Editor;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;

namespace CaringFailures.EditorTools
{
    /// <summary>
    /// Quick Destruction でベイクしたときに、後から付けたコンポーネントと子オブジェクトを生成プレハブへ引き継ぐ。
    ///
    /// ベイクは生成プレハブの中身を毎回作り直すため、遊び道具のスクリプト・ItemPhysicsSetup・掴む位置
    /// （GripPoint）などがベイクのたびに消え、付け直す手間がかかっていた。
    /// 保存直前の通知（CaringFailuresBakeHooks）を受けて、次のものを移す。
    ///  ・ルートのコンポーネント（Quick Destruction・物理・見た目のものを除く。既に同じ種類がある物は移さない）
    ///  ・ルート直下の子オブジェクト
    ///      ベイクし直し：生成プレハブに無い名前の子（Quick Destruction が作る Intact / Fractured 等は同名なので移らない）
    ///      初めてのベイク：見た目（Renderer / MeshFilter）を含まない子だけ（見た目は Quick Destruction が作り直す）
    /// 移したコンポーネントが前の物を指していた参照は、移した先の物へ付け替える。
    /// </summary>
    [InitializeOnLoad]
    internal static class DestructibleBakeCarryOver
    {
        static DestructibleBakeCarryOver()
        {
            CaringFailuresBakeHooks.BeforeGeneratedPrefabSave += CarryOver;
        }

        private static void CarryOver(GameObject previous, GameObject buildRoot)
        {
            bool isRebake = previous.GetComponent<RipVertices.QuickDestruction.DestructibleRoot>() != null;
            var map = new Dictionary<Object, Object>
            {
                [previous] = buildRoot,
                [previous.transform] = buildRoot.transform,
            };
            var carried = new List<Component>();
            var report = new List<string>();

            CopyChildren(previous.transform, buildRoot.transform, isRebake, map, carried, report);
            CopyRootComponents(previous, buildRoot, map, carried, report);

            foreach (var component in carried)
                RemapReferences(component, previous.transform, buildRoot, map, report);

            buildRoot.layer = previous.layer;
            buildRoot.tag = previous.tag;

            AddBreakableIfMissing(buildRoot, report);

            if (report.Count == 0) return;
            Debug.Log($"[ベイク引き継ぎ] {buildRoot.name} へ {(isRebake ? "前回の生成プレハブ" : "ベイク元")} から引き継いだ：\n・" +
                      string.Join("\n・", report));
        }

        /// <summary>
        /// ルート直下の子を複製する。子の中身（孫・コンポーネント）も丸ごと複製し、対応表に登録する。
        /// </summary>
        private static void CopyChildren(Transform previousRoot, Transform buildRoot, bool isRebake,
            Dictionary<Object, Object> map, List<Component> carried, List<string> report)
        {
            var existingNames = new HashSet<string>();
            foreach (Transform child in buildRoot) existingNames.Add(child.name);
            var quickDestructionOwned = CollectQuickDestructionOwned(previousRoot);

            foreach (Transform child in previousRoot)
            {
                if (existingNames.Contains(child.name)) continue;
                if (!isRebake && HasVisual(child)) continue;
                // 今回のベイクで作られなかった Quick Destruction の生成物（設定で有無が変わる物）を古いまま持ち込まない
                if (ContainsAny(child, quickDestructionOwned)) continue;

                var copy = Object.Instantiate(child.gameObject, buildRoot, false);
                copy.name = child.name;
                RegisterHierarchy(child, copy.transform, map, carried);
                report.Add($"子オブジェクト「{child.name}」");
            }
        }

        /// <summary>
        /// Quick Destruction の物と見なす Transform を集める。
        /// Quick Destruction のコンポーネントが付いている物と、それらが参照している物（光の取得点など）。
        /// </summary>
        private static HashSet<Transform> CollectQuickDestructionOwned(Transform root)
        {
            var owned = new HashSet<Transform>();
            foreach (var component in root.GetComponentsInChildren<Component>(true))
            {
                if (component == null || !IsQuickDestruction(component)) continue;
                owned.Add(component.transform);

                var property = new SerializedObject(component).GetIterator();
                while (property.Next(true))
                {
                    if (property.propertyType != SerializedPropertyType.ObjectReference) continue;
                    switch (property.objectReferenceValue)
                    {
                        case Component referenced: owned.Add(referenced.transform); break;
                        case GameObject referenced: owned.Add(referenced.transform); break;
                    }
                }
            }
            return owned;
        }

        private static bool ContainsAny(Transform root, HashSet<Transform> targets)
        {
            foreach (var transform in root.GetComponentsInChildren<Transform>(true))
            {
                if (targets.Contains(transform)) return true;
            }
            return false;
        }

        private static bool IsQuickDestruction(Component component) =>
            (component.GetType().Namespace ?? string.Empty).StartsWith("RipVertices.QuickDestruction");

        private static bool HasVisual(Transform root) =>
            root.GetComponentInChildren<Renderer>(true) != null ||
            root.GetComponentInChildren<MeshFilter>(true) != null;

        /// <summary>複製元と複製先の GameObject・コンポーネントを、階層と並び順で対応させる</summary>
        private static void RegisterHierarchy(Transform source, Transform copy,
            Dictionary<Object, Object> map, List<Component> carried)
        {
            map[source.gameObject] = copy.gameObject;

            var sourceComponents = source.GetComponents<Component>();
            var copyComponents = copy.GetComponents<Component>();
            for (int i = 0; i < sourceComponents.Length && i < copyComponents.Length; i++)
            {
                if (sourceComponents[i] == null || copyComponents[i] == null) continue;
                map[sourceComponents[i]] = copyComponents[i];
                if (!(copyComponents[i] is Transform)) carried.Add(copyComponents[i]);
            }

            for (int i = 0; i < source.childCount && i < copy.childCount; i++)
                RegisterHierarchy(source.GetChild(i), copy.GetChild(i), map, carried);
        }

        private static void CopyRootComponents(GameObject previous, GameObject buildRoot,
            Dictionary<Object, Object> map, List<Component> carried, List<string> report)
        {
            foreach (var component in previous.GetComponents<Component>())
            {
                // スクリプトが消えた（Missing）コンポーネントは null になる
                if (component == null) continue;

                // 生成プレハブにも同じ種類がある物（DestructibleRoot・Rigidbody 等）は移さず、参照の付け替え先にだけ使う
                var existing = buildRoot.GetComponent(component.GetType());
                if (existing != null)
                {
                    map[component] = existing;
                    continue;
                }
                if (!ShouldCarry(component)) continue;

                if (!ComponentUtility.CopyComponent(component) || !ComponentUtility.PasteComponentAsNew(buildRoot))
                {
                    Debug.LogError($"[ベイク引き継ぎ] {component.GetType().Name} を {buildRoot.name} へ移せなかった。手で付け直すこと。", previous);
                    continue;
                }

                var pasted = buildRoot.GetComponent(component.GetType());
                map[component] = pasted;
                carried.Add(pasted);
                report.Add(component.GetType().Name);
            }
        }

        /// <summary>
        /// 引き継ぐコンポーネントか。Quick Destruction・物理・見た目のものは Quick Destruction 側が作り直すので移さない。
        /// </summary>
        private static bool ShouldCarry(Component component)
        {
            if (component is Transform || component is Rigidbody || component is Collider ||
                component is Renderer || component is MeshFilter || component is LODGroup)
                return false;

            return !IsQuickDestruction(component);
        }

        /// <summary>
        /// 前の物の中を指していた参照を、移した先へ付け替える。
        /// 移していない物（初めてのベイクで作り直された見た目など）を指していた場合は、
        /// 生成プレハブ内の同じ種類のコンポーネントへ付け替え、それも無ければ外して知らせる。
        /// </summary>
        private static void RemapReferences(Component target, Transform previousRoot, GameObject buildRoot,
            Dictionary<Object, Object> map, List<string> report)
        {
            var serialized = new SerializedObject(target);
            var property = serialized.GetIterator();
            bool changed = false;

            while (property.Next(true))
            {
                if (property.propertyType != SerializedPropertyType.ObjectReference) continue;
                if (property.name == "m_GameObject" || property.name == "m_Script") continue;

                Object value = property.objectReferenceValue;
                if (value == null) continue;

                if (map.TryGetValue(value, out Object mapped))
                {
                    property.objectReferenceValue = mapped;
                    changed = true;
                    continue;
                }

                if (!IsInside(value, previousRoot)) continue;

                Object fallback = value is Component component
                    ? buildRoot.GetComponentInChildren(component.GetType(), true)
                    : null;
                property.objectReferenceValue = fallback;
                changed = true;
                report.Add(fallback != null
                    ? $"{target.GetType().Name}.{property.displayName} の参照を同じ種類の {fallback.name} へ付け替えた（要確認）"
                    : $"{target.GetType().Name}.{property.displayName} の参照先が無くなったため外した（要設定）");
            }

            if (changed) serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static bool IsInside(Object value, Transform root)
        {
            Transform transform = value switch
            {
                Component component => component.transform,
                GameObject gameObject => gameObject.transform,
                _ => null,
            };
            return transform != null && (transform == root || transform.IsChildOf(root));
        }

        /// <summary>
        /// 遊び道具・世話道具を Quick Destruction で割るなら、耐久値0で壊す BreakableObject が必須
        /// （壊れるのは耐久値0のときだけで、Quick Destruction 独自の壊れ方は BreakableObject が封じる）。
        /// 初めてのベイクで付け忘れないよう、無ければ足す。
        /// </summary>
        private static void AddBreakableIfMissing(GameObject buildRoot, List<string> report)
        {
            if (buildRoot.GetComponent<BreakableObject>() != null) return;
            if (buildRoot.GetComponent<BaseToyBehaviour>() == null &&
                buildRoot.GetComponent<BaseCaringToolBehaviour>() == null)
                return;

            buildRoot.AddComponent<BreakableObject>();
            report.Add("BreakableObject（無かったため新しく追加。破片プレハブ・音は未設定）");
        }
    }
}
