using UnityEngine;

namespace CaringFailures
{
    public abstract class CommonAnimHashes
    {
        // 基礎状態
        public static readonly int Speed = Animator.StringToHash("Speed");

        // 動作系
        public static readonly int Action_Eat = Animator.StringToHash("Eat");
        public static readonly int Action_Excrete = Animator.StringToHash("Excrete");
        public static readonly int Action_Voice = Animator.StringToHash("Voice");

        /// <summary>食事のステート（Base Layer）。トリガーと同じ名前。再生し終えるまで食事を続ける</summary>
        public static readonly int State_Eat = Animator.StringToHash("Eat");

        /// <summary>排泄のステート（Base Layer）。トリガーと同じ名前。再生し終えるまで排泄を続ける</summary>
        public static readonly int State_Excrete = Animator.StringToHash("Excrete");

        // インタラクト系
        public static readonly int Interact_FeelGood_Blend = Animator.StringToHash("FeelGoodBlend");

        // ステータス系
        public static readonly int IsAngry = Animator.StringToHash("IsAngry"); // 噴火
        public static readonly int IsMelancholy = Animator.StringToHash("IsMelancholy"); // メランコリー
        public static readonly int IsHighEnergy = Animator.StringToHash("IsHighEnergy"); // ハイテンション
        public static readonly int IsFun = Animator.StringToHash("IsFun"); // ルンルン
        public static readonly int IsSleep = Animator.StringToHash("IsSleep"); // 睡眠

        // ゲームオーバー系（全種類共通）

        /// <summary>不満度Maxになった瞬間の叫び（Base Layer の Trigger）。叫び終わってからプレイヤーを追い始める</summary>
        public static readonly int GameOver_MaxDissatisfaction = Animator.StringToHash("maxDissatisfaction");

        /// <summary>叫びのステート（Base Layer）。このステートを再生し終えたら追跡へ移る</summary>
        public static readonly int State_GameOverStart = Animator.StringToHash("GameOver_Start");
    }
}
