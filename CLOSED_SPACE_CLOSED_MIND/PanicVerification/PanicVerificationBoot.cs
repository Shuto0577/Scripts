using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Assertions;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 焦り度検証用ビルドの最初のシーンに置き、遊ぶ順番を決めて始める（<see cref="PanicVerificationFlow"/>）。
    /// どちらのボスから遊ぶかは無作為に決め、ボスごとに決めた回数ずつ続けて戦う（例：クラゲ → クラゲ → TBoss → TBoss）。
    /// 全員が同じボスから始めると、後に遊ぶボスほど慣れた状態になり、ボスの違いと慣れの影響を見分けられないため。
    /// どちらから始めたかは、各記録の情報ファイル（シーン名と記録開始の日時）で分かる。
    /// </summary>
    public sealed class PanicVerificationBoot : MonoBehaviour
    {
        [Tooltip("戦うボスのシーン名。順番はこの中から無作為に決める")]
        [SerializeField]
        private string[] _bossSceneNames = { "PanicVerify_TBoss", "PanicVerify_Kurage" };

        [Tooltip("ボスごとに続けて戦う回数")]
        [SerializeField]
        [Min(1)]
        private int _fightsPerBoss = 2;

        private void Start()
        {
            Assert.IsTrue(
                _bossSceneNames.Length > 0,
                $"{name}: 戦うボスのシーンが設定されていません"
            );
            PanicVerificationFlow.Start(
                BuildSequence(_bossSceneNames, _fightsPerBoss, new System.Random())
            );
        }

        /// <summary>ボスの並びを無作為に入れ替え、ボスごとに決めた回数ずつ続けて並べた順番を返す。</summary>
        public static string[] BuildSequence(
            IReadOnlyList<string> bossSceneNames,
            int fightsPerBoss,
            System.Random random
        )
        {
            var bosses = new List<string>(bossSceneNames);
            for (int i = bosses.Count - 1; i > 0; i--)
            {
                int j = random.Next(i + 1);
                (bosses[i], bosses[j]) = (bosses[j], bosses[i]);
            }

            var sequence = new List<string>();
            foreach (string boss in bosses)
            {
                for (int k = 0; k < fightsPerBoss; k++)
                    sequence.Add(boss);
            }
            return sequence.ToArray();
        }
    }
}
