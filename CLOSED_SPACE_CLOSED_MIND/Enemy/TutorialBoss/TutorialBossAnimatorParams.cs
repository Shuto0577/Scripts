using UnityEngine;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// チュートリアルボスの AnimatorController のパラメータ名とステート名。
    /// 文字列の直書きを散らさず、ここを唯一の対応表にする。Animator 側で名前を変えたらここも変える。
    /// </summary>
    public static class TutorialBossAnimatorParams
    {
        /// <summary>移動の速さ（ボスから見た横方向）。</summary>
        public static readonly int VelocityX = Animator.StringToHash("VelocityX");

        /// <summary>移動の速さ（ボスから見た前後方向）。</summary>
        public static readonly int VelocityZ = Animator.StringToHash("VelocityZ");

        /// <summary>走っているか（歩きと走りのブレンドを切り替える）。</summary>
        public static readonly int IsRunning = Animator.StringToHash("IsRunning");

        /// <summary>腕の鎌で受け止めているか。</summary>
        public static readonly int IsGuarding = Animator.StringToHash("IsGuarding");

        /// <summary>受け止めながらにじり寄っているか。</summary>
        public static readonly int IsGuardAdvancing = Animator.StringToHash("IsGuardAdvancing");

        /// <summary>にじり寄りのモーションの再生速度。</summary>
        public static readonly int GuardAdvanceSpeed = Animator.StringToHash("GuardAdvanceSpeed");

        // 以下はトリガーと、それで入る同じ名前のステートの両方に使う

        /// <summary>通常攻撃（踏み込んで振る）。</summary>
        public static readonly int Attack = Animator.StringToHash("Attack");

        /// <summary>通常攻撃2（腕を伸ばした鎌）。</summary>
        public static readonly int Attack2 = Animator.StringToHash("Attack2");

        /// <summary>特殊攻撃（ワイヤーの触手）。</summary>
        public static readonly int SpecialAttack = Animator.StringToHash("SpecialAttack");

        /// <summary>怯み。</summary>
        public static readonly int Flinch = Animator.StringToHash("Flinch");

        /// <summary>大きく崩れる。</summary>
        public static readonly int Parried = Animator.StringToHash("Parried");

        /// <summary>周りを見渡す。</summary>
        public static readonly int Look = Animator.StringToHash("Look");

        /// <summary>連打をはじき返す。</summary>
        public static readonly int Repel = Animator.StringToHash("Repel");

        /// <summary>歩き・走りのステート(攻撃の途中で打ち切って戻すときの行き先)。</summary>
        public static readonly int Locomotion = Animator.StringToHash("Locomotion");

        /// <summary>死亡。</summary>
        public static readonly int Die = Animator.StringToHash("Die");

        // 行動のトリガー。使われずに残ると後で状況と無関係に再生されるため、ステートが変わるたびに戻す
        private static readonly int[] ActionTriggers =
        {
            Attack,
            Attack2,
            SpecialAttack,
            Flinch,
            Parried,
            Look,
            Repel,
        };

        /// <summary>行動のトリガーをすべて戻す。</summary>
        public static void ResetActionTriggers(Animator animator)
        {
            foreach (int trigger in ActionTriggers)
            {
                animator.ResetTrigger(trigger);
            }
        }
    }
}
