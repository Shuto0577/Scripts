using UnityEngine;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// プレイヤーの AnimatorController(PlayerAnimator)のパラメータ名とステート名。
    /// 文字列の直書きを散らさず、ここを唯一の対応表にする。Animator 側で名前を変えたらここも変える。
    /// 必要なパラメータが揃っているかは <see cref="PlayerModel"/> が起動時に検査する。
    /// </summary>
    public static class PlayerAnimatorParams
    {
        // --- 移動(PlayerController) ---
        public static readonly int Speed = Animator.StringToHash("Speed");
        public static readonly int MotionSpeed = Animator.StringToHash("MotionSpeed");
        public static readonly int Aim = Animator.StringToHash("Aim");
        public static readonly int StrafeX = Animator.StringToHash("StrafeX");
        public static readonly int StrafeZ = Animator.StringToHash("StrafeZ");

        /// <summary>
        /// 弓を持っているか(0 か 1)。移動の Blend Tree を弓用の歩きへ切り替える(BowController)。
        /// Blend Tree の切り替えに使うため Bool ではなく Float にしている。
        /// </summary>
        public static readonly int BowEquipped = Animator.StringToHash("BowEquipped");

        // --- 行動(Trigger 名 = 行き先のステート名) ---
        /// <summary>3段コンボの各段。index 0 が1段目。</summary>
        public static readonly int[] Attacks =
        {
            Animator.StringToHash("Attack1"),
            Animator.StringToHash("Attack2"),
            Animator.StringToHash("Attack3"),
        };
        public static readonly int Approach = Animator.StringToHash("Approach");
        public static readonly int Parry = Animator.StringToHash("Parry");
        public static readonly int Throw = Animator.StringToHash("Throw");
        public static readonly int Slam = Animator.StringToHash("Slam");
        public static readonly int Fire = Animator.StringToHash("Fire");
        public static readonly int IsGuarding = Animator.StringToHash("IsGuarding");

        /// <summary>Throw ステートの再生速度の倍率。0 で投げモーションを止め、鎌を受け取ったら 1 に戻して続きを再生する。</summary>
        public static readonly int ThrowSpeed = Animator.StringToHash("ThrowSpeed");

        /// <summary>行動ステートを抜けて移動へ戻す(ActionEnd イベント・硬直キャンセル時にスクリプトが送る)。</summary>
        public static readonly int ReturnToLocomotion = Animator.StringToHash("ReturnToLocomotion");

        // --- 被弾・拘束 ---
        public static readonly int Flinch = Animator.StringToHash("PlayerFlinch");
        public static readonly int Grabbed = Animator.StringToHash("Grabbed");

        /// <summary>クラゲボスのわっかに締め付けられてもがく(Grabbed とは掴まれ方が違うので別のモーション)。</summary>
        public static readonly int RingStruggle = Animator.StringToHash("RingStruggle");

        public static readonly int Escaped = Animator.StringToHash("Escaped");

        /// <summary>敵にはじき返された。掴みからの脱出と同じモーションへ、どの状態からでも入る(Escaped は拘束中からしか入れない)。</summary>
        public static readonly int Repelled = Animator.StringToHash("Repelled");

        // --- 死亡(PlayerDeathHandler) ---
        public static readonly int Die = Animator.StringToHash("Die");

        /// <summary>起動時の検査に使う、必須パラメータの一覧(名前, 種類)。</summary>
        public static readonly (string name, AnimatorControllerParameterType type)[] Required =
        {
            ("Speed", AnimatorControllerParameterType.Float),
            ("MotionSpeed", AnimatorControllerParameterType.Float),
            ("Aim", AnimatorControllerParameterType.Bool),
            ("StrafeX", AnimatorControllerParameterType.Float),
            ("StrafeZ", AnimatorControllerParameterType.Float),
            ("BowEquipped", AnimatorControllerParameterType.Float),
            ("Attack1", AnimatorControllerParameterType.Trigger),
            ("Attack2", AnimatorControllerParameterType.Trigger),
            ("Attack3", AnimatorControllerParameterType.Trigger),
            ("Approach", AnimatorControllerParameterType.Trigger),
            ("Parry", AnimatorControllerParameterType.Trigger),
            ("Throw", AnimatorControllerParameterType.Trigger),
            ("Slam", AnimatorControllerParameterType.Trigger),
            ("Fire", AnimatorControllerParameterType.Trigger),
            ("IsGuarding", AnimatorControllerParameterType.Bool),
            ("ThrowSpeed", AnimatorControllerParameterType.Float),
            ("ReturnToLocomotion", AnimatorControllerParameterType.Trigger),
            ("PlayerFlinch", AnimatorControllerParameterType.Trigger),
            ("Grabbed", AnimatorControllerParameterType.Trigger),
            ("RingStruggle", AnimatorControllerParameterType.Trigger),
            ("Escaped", AnimatorControllerParameterType.Trigger),
            ("Repelled", AnimatorControllerParameterType.Trigger),
            ("Die", AnimatorControllerParameterType.Trigger),
        };
    }

    /// <summary>プレイヤーの AnimatorController のステート名(shortNameHash で比較する。サブステートマシンに入れても変わらない)。</summary>
    public static class PlayerAnimatorStates
    {
        /// <summary>3段コンボの各段。index 0 が1段目。</summary>
        public static readonly int[] Attacks =
        {
            Animator.StringToHash("Attack1"),
            Animator.StringToHash("Attack2"),
            Animator.StringToHash("Attack3"),
        };
        public static readonly int Approach = Animator.StringToHash("Approach");
        public static readonly int Guard = Animator.StringToHash("Guard");
        public static readonly int Parry = Animator.StringToHash("Parry");
        public static readonly int Throw = Animator.StringToHash("Throw");
        public static readonly int Slam = Animator.StringToHash("Slam");
        public static readonly int Flinch = Animator.StringToHash("Flinch");

        /// <summary>掴みからの脱出・はじき返された時のモーション。</summary>
        public static readonly int Escaped = Animator.StringToHash("Escaped");

        /// <summary>弓の構え・発射を再生する上半身レイヤーの名前。</summary>
        public const string UpperBodyLayerName = "UpperBody Layer";

        // UpperBody Layer
        public static readonly int Aim = Animator.StringToHash("Aim");
        public static readonly int Fire = Animator.StringToHash("Fire");

        /// <summary>ログ用に、3段コンボの段数からステート名を得る。</summary>
        public static string AttackName(int step) => "Attack" + step;
    }
}
