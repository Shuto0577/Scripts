using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// シフト開始時にパラメータへ与える傾向。
    /// 仕様書では初期パラメータは「値」ではなく「傾向」で提示されるため、
    /// 実際の初期値はシフト適用時にこの傾向の範囲内から抽選する。
    ///
    /// 「普通」を用意していないのは、シフトを選ぶ判断材料にならず、
    /// 傾向を指定していないパラメータ（シーンの初期値のまま）と区別がつかないため。
    /// </summary>
    public enum TendencyLevel
    {
        Low,  // 低め
        High, // 高め
    }

    /// <summary>どのパラメータをどの傾向にするかの1件分。</summary>
    public readonly struct ParameterTendency
    {
        public ParameterTendency(ParameterType parameter, TendencyLevel level)
        {
            Parameter = parameter;
            Level = level;
        }

        public ParameterType Parameter { get; }
        public TendencyLevel Level { get; }
    }

    /// <summary>
    /// 傾向から実際の初期値を決める。
    /// 範囲はパラメータ最大値に対する割合で持つため、上限値が変わっても直す必要がない。
    ///
    /// 「高め」はステータス付与の閾値（既定350/500）を必ず超える範囲にしてある。
    /// 喜怒哀楽に「高め」を与えると対応するステータスも付く、という関係を保つため。
    /// </summary>
    public static class TendencyRange
    {
        private static readonly Vector2 LowRatio = new Vector2(0.00f, 0.25f);
        private static readonly Vector2 HighRatio = new Vector2(0.75f, 1.00f);

        public static float Roll(TendencyLevel level)
        {
            Vector2 ratio = level == TendencyLevel.Low ? LowRatio : HighRatio;
            return CaringTargetParameters.MaxValue * Random.Range(ratio.x, ratio.y);
        }
    }
}
