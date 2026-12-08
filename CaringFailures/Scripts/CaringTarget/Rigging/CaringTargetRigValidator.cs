using UnityEngine;
using UnityEngine.Animations.Rigging;

namespace CaringFailures
{
    /// <summary>
    /// Animation Rigging の設定漏れを名指しで報告する。
    ///
    /// 制約の weight をコードから動かしていても、Rig の下に置かれていない・RigBuilder に
    /// 登録されていない・Rig 自体の Weight が0、といった設定漏れがあると「何も起きない」まま
    /// 無言で失敗する。原因の切り分けに時間がかかるため、起動時に一度だけ調べて理由を出す。
    /// </summary>
    public static class CaringTargetRigValidator
    {
        /// <summary>
        /// 制約が実際に効く状態かどうかを調べ、問題があれば原因を Console へ出します。
        /// RigBuilder のビルドが終わったあと（Start 以降）に呼ぶこと。
        /// </summary>
        /// <param name="constraint">調べる制約コンポーネント</param>
        /// <param name="label">ログに出す用途名（「注視」「掴み」など）</param>
        public static void ValidateRuntime(Component constraint, string label)
        {
            if (constraint == null) return;

            var rig = constraint.GetComponentInParent<Rig>();
            if (rig == null)
            {
                Debug.LogError($"[{label}] 制約 {constraint.name} が Rig の下に置かれていないため、まったく効かない。" +
                               "Rig コンポーネントを付けた空オブジェクトの子にすること。", constraint);
                return;
            }

            if (rig.weight <= 0f)
            {
                Debug.LogError($"[{label}] Rig「{rig.name}」の Weight が0のため、制約がまったく効かない。", rig);
            }

            var builder = constraint.GetComponentInParent<RigBuilder>();
            if (builder == null)
            {
                Debug.LogError($"[{label}] Rig「{rig.name}」の親に RigBuilder が無いため、制約が組み込まれていない。" +
                               "世話対象のルート（Animator と同じオブジェクト）に RigBuilder を付けること。", rig);
                return;
            }

            if (!IsRegistered(builder, rig))
            {
                Debug.LogError($"[{label}] Rig「{rig.name}」が RigBuilder の Rig Layers に登録されていない" +
                               "（または Active が外れている）ため、制約が組み込まれていない。", builder);
            }
        }

        private static bool IsRegistered(RigBuilder builder, Rig rig)
        {
            foreach (var layer in builder.layers)
            {
                if (layer.rig == rig && layer.active) return true;
            }
            return false;
        }
    }
}
