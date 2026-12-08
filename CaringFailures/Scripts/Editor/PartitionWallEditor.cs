using RipVertices.QuickDestruction.Editor;
using UnityEditor;
using UnityEngine;

namespace CaringFailures.EditorTools
{
    /// <summary>
    /// 隔てる壁（PartitionWall）の Inspector。
    /// ・箱の中の壁の部品をまとめて選択し、Quick Destruction の Whole Building（建物全体）モードで
    /// 　壁とガラスをそれぞれ1回ずつベイクできるようにする（部品は名前が同じものが十数個並ぶため、手で選ぶと漏れる）
    /// </summary>
    [CustomEditor(typeof(PartitionWall))]
    public class PartitionWallEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();

            var wall = (PartitionWall)target;

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Quick Destruction でベイク", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "壁とガラスは割れ方が違うので、別々に1回ずつ焼く。どちらも手順は同じ。\n" +
                "1. 下のボタンを押す。対象の部品がまとめて選択され、Quick Destruction のウィンドウが開く\n" +
                "　（自動ドアの羽は動く物なので選ばれない）\n" +
                "2. Start タブの Mode を「Whole Building」にする（選択した部品をまとめて1つの破壊物にする）\n" +
                "3. 割り方（壁：CONCRETE、ガラス：GLASS）→「CREATE NEW / FROM SELECTED」で専用プロファイルを作る\n" +
                "4. 壁は Collider Mode を「Exact Mesh」にする（Convex だと扉・窓の開口部が埋まり通れなくなる）\n" +
                "5.「ONE-CLICK: MERGE ○ MESHES + BAKE AS ONE」で焼く\n" +
                "詳しい設定は Docs/ゲームオーバー（不満度Max）のセットアップ.md。\n" +
                "焼いた物にトリガーやコンポーネントを足す必要は無い。化け物が殴った所（Hole Radius / Hole Height）だけが抜ける。",
                MessageType.Info);

            if (GUILayout.Button("① 壁（ガラス以外）を選択して Quick Destruction を開く", GUILayout.Height(28f)))
                SelectAndOpen(wall, glass: false);

            if (GUILayout.Button("② ガラスを選択して Quick Destruction を開く", GUILayout.Height(28f)))
                SelectAndOpen(wall, glass: true);
        }

        private static void SelectAndOpen(PartitionWall wall, bool glass)
        {
            string kind = glass ? "ガラス" : "壁（ガラス以外）";
            var targets = wall.CollectBakeTargets(glass);
            if (targets.Count == 0)
            {
                EditorUtility.DisplayDialog("隔てる壁",
                    $"箱の中に{kind}の部品が見つからない。\n" +
                    "すでに焼いてある場合は、元の部品が非表示になっているため選ばれない。\n" +
                    "焼き直すときは、Quick Destruction の Bake & Output タブ →「Generated Assets」で" +
                    "対象の行の Clean を押して元に戻してから選ぶこと。", "OK");
                return;
            }

            Debug.Log($"[PartitionWall] ベイクする{kind}の部品を {targets.Count} 個選択した。", wall);
            Selection.objects = targets.ToArray();
            QuickDestructionWindow.Open();
        }
    }
}
