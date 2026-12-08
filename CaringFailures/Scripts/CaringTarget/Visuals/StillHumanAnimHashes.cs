using UnityEngine;

namespace CaringFailures
{
    public class StillHumanAnimHashes : CommonAnimHashes
    {
        public static readonly int Action_EyeMove = Animator.StringToHash("EyeMove");
        public static readonly int Action_NeckStretches = Animator.StringToHash("NeckStretches");
        public static readonly int Attack_Punch = Animator.StringToHash("Punch");
        public static readonly int Attack_Stabbing = Animator.StringToHash("Stabbing");
        public static readonly int Attack_Sweep = Animator.StringToHash("Sweep");
        public static readonly int Action_Nudge = Animator.StringToHash("Nudge");

        // 攻撃・小突きのステート（Base Layer）。トリガーと同じ名前。再生し終えるまで行動を続けるのに使う
        public static readonly int State_Punch = Animator.StringToHash("Punch");
        public static readonly int State_Stabbing = Animator.StringToHash("Stabbing");
        public static readonly int State_Sweep = Animator.StringToHash("Sweep");
        public static readonly int State_Nudge = Animator.StringToHash("Nudge");

        public static readonly int Action_Grab = Animator.StringToHash("Grab");
        public static readonly int Action_Dance = Animator.StringToHash("Dance");

        /// <summary>喜びの舞のステート（Base Layer）。トリガーと同じ名前。再生位置で区間を判断し、再生し終えるまで行動を続けるのに使う</summary>
        public static readonly int State_Dance = Animator.StringToHash("Dance");
        public static readonly int Dirty_Scratch = Animator.StringToHash("BodyScratch");
        public static readonly int Action_JawShaking = Animator.StringToHash("JawShaking");
        /// <summary>寝不足のときの寝かけの仕草（舟を漕ぐ）。目玉・顎などの仕草と同じく待機中に割り込ませる</summary>
        public static readonly int Action_Rowing = Animator.StringToHash("Rowing");

        /// <summary>暴走危機の地団太（Base Layer の Trigger）。体を掻く仕草と同じく待機中に割り込ませる全身の動き</summary>
        public static readonly int Action_Stomp = Animator.StringToHash("Stomp");

        // 待機中に割り込む全身の仕草のステート（Base Layer）。再生中は体がその場の動きになるため、移動させてはいけない
        public static readonly int State_Stomp = Animator.StringToHash("Stomp");
        public static readonly int State_LackOfSleep = Animator.StringToHash("LackOfSleep");
        public static readonly int State_BodyScratch = Animator.StringToHash("BodyScratch");

        /// <summary>
        /// 眠り始める（Base Layer の Trigger）。AnyState から Sleep_start へ遷移する。
        /// IsSleep（Bool）で AnyState から入ると、Sleep_start → Sleeping へ進んだ瞬間に再び AnyState が成立して
        /// Sleep_start へ引き戻され続けるため、入るきっかけは単発の合図にし、IsSleep は「寝続ける／起きる」だけに使う。
        /// </summary>
        public static readonly int Action_FallAsleep = Animator.StringToHash("FallAsleep");

        /// <summary>寝ている（眠り込みの Sleep_start を終えた）ステート（Base Layer）。ここに入って初めて「眠っている」とみなす</summary>
        public static readonly int State_Sleeping = Animator.StringToHash("Sleeping");

        /// <summary>
        /// 居眠り中に触られて怒って起きる（Base Layer の Trigger）。AnyState から怒り覚醒へ遷移する。
        /// 寝ているかどうかは IsSleep が表すため、こちらは「起こされた瞬間」だけを伝える単発の合図にしている。
        /// </summary>
        public static readonly int Action_AngryWakeUp = Animator.StringToHash("AngryWakeUp");

        /// <summary>怒り覚醒のステート（Base Layer）。再生し終えるまで行動を止めておくために使う</summary>
        public static readonly int State_AngryWakeUp = Animator.StringToHash("WakeUp_angry");

        /// <summary>
        /// 座り込んでいるか。人形の体勢をマネする・テレビを視聴する間 true にする。
        /// 座る→座り続ける→立ち上がる、と続く一連の動きを保つため、トリガーではなく Bool で制御する。
        /// </summary>
        public static readonly int IsSitting = Animator.StringToHash("IsSitting");

        // 座り込む・立ち上がる途中のステート（Base Layer）。動き終えるまで次の遊び方へ進まないために使う
        public static readonly int State_SitDown = Animator.StringToHash("SitDown");
        public static readonly int State_StandUp = Animator.StringToHash("Stand Up");

        /// <summary>
        /// 体の通常待機（Base Layer の既定ステート）。Speed が0なら待機、進むと歩きへブレンドされる。
        /// 演出中に体を待機で固定したいとき、このステートへ引き戻す。
        /// </summary>
        public static readonly int State_BaseIdle = Animator.StringToHash("Idle Walk Blend Tree");

        // Jumpscare系
        // 演出が終わるまで同じ絵を保ち続けるため、単発のトリガーではなく Bool で制御する。

        /// <summary>眼球を体へ埋めて窪みにする顔アニメーション（Face Layer）。体は通常の待機のままにする</summary>
        public static readonly int Jumpscare_NoEye = Animator.StringToHash("NoEye");

        /// <summary>ディスコの踊り（Base Layer）。イースターエッグ演出用</summary>
        public static readonly int Jumpscare_DiscoTime = Animator.StringToHash("DiscoTime!!");

        /// <summary>
        /// ゲームオーバー専用の演出（掴んで叫ぶ→突き刺す）。Base Layer の Trigger。
        /// 演出の区切り（叫び始め・突き刺し開始・突き刺さった瞬間）はクリップのアニメーションイベントで
        /// StillHumanGameOverSequence へ伝える。
        /// </summary>
        public static readonly int Jumpscare_GameOver = Animator.StringToHash("GameOver");
    }
}
