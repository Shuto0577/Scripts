using System;
using UnityEngine;
using Random = UnityEngine.Random;

namespace CaringFailures
{
    /// <summary>
    /// 化け物の遊び方。遊びの相手（IPlayTarget）が一拍ごとに抽選する。
    ///
    /// 「殴る」だけだと機械的に見えるため、見つめ方だけでも
    /// 近寄る／その場から／座り込む、の3種を用意している。
    /// </summary>
    public enum ToyPlayAction
    {
        /// <summary>腕が届く距離まで近づいて叩く</summary>
        Strike,

        /// <summary>すぐそばまで寄って、まじまじと見つめる</summary>
        StareNear,

        /// <summary>その場から体だけ向けて見つめる</summary>
        StareInPlace,

        /// <summary>叩かずに追いかけ回す（レーザーの光の点のように動く相手向け）</summary>
        Chase,

        /// <summary>座り込んで見つめ続ける（テレビの視聴・人形の体勢のマネ）</summary>
        SitAndWatch,
    }

    /// <summary>
    /// 遊び方1種と、その選ばれやすさ。ToyData に並べて遊び方の配分を決める。
    /// 重みは合計値に対する比で扱うため、合計が1になるよう揃える必要はない。
    /// </summary>
    [Serializable]
    public struct ToyPlayActionWeight
    {
        /// <summary>遊び方</summary>
        public ToyPlayAction action;

        /// <summary>選ばれやすさ。0にするとその遊び方は出ない</summary>
        public float weight;

        public ToyPlayActionWeight(ToyPlayAction action, float weight)
        {
            this.action = action;
            this.weight = weight;
        }

        /// <summary>
        /// 配分に従って遊び方を1つ抽選します。
        /// 配分が未設定（重みの合計が0）なら、叩くだけの相手として扱います。
        /// </summary>
        public static ToyPlayAction Pick(ToyPlayActionWeight[] weights)
        {
            float total = 0f;
            foreach (var entry in weights) total += Mathf.Max(0f, entry.weight);

            if (total <= 0f) return ToyPlayAction.Strike;

            float roll = Random.value * total;
            foreach (var entry in weights)
            {
                roll -= Mathf.Max(0f, entry.weight);
                if (roll <= 0f) return entry.action;
            }

            // 浮動小数の誤差で最後まで引き切れなかった場合の保険
            return weights[weights.Length - 1].action;
        }
    }

    public static class ToyPlayActionExtensions
    {
        /// <summary>
        /// 相手を見つめている遊び方かどうか。
        /// 「見つめることで効果が出る」道具（人形・テレビ）が、効果を出してよい間を判定するのに使う。
        /// </summary>
        public static bool IsStare(this ToyPlayAction action)
            => action == ToyPlayAction.StareNear
            || action == ToyPlayAction.StareInPlace
            || action == ToyPlayAction.SitAndWatch;
    }
}
