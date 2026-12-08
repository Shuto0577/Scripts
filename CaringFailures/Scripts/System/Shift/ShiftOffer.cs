using System.Collections.Generic;

namespace CaringFailures
{
    /// <summary>
    /// シフト1件分の内容。
    /// 仕様書「3. 一日終了」に従い、「世話対象に必ず与えられるステータス」と
    /// 「初期付与パラメータの傾向」の2つをセットで持つ。
    ///
    /// 内容は ShiftOfferGenerator が毎日その場で抽選するため、アセットとしては持たない。
    /// </summary>
    public class ShiftOffer
    {
        public ShiftOffer(string shiftName, TimeOfDay timeOfDay, StatusType guaranteedStatus,
                          IReadOnlyList<ParameterTendency> tendencies)
        {
            ShiftName = shiftName;
            ShiftTimeOfDay = timeOfDay;
            GuaranteedStatus = guaranteedStatus;
            Tendencies = tendencies;
        }

        public string ShiftName { get; }
        public TimeOfDay ShiftTimeOfDay { get; }
        public StatusType GuaranteedStatus { get; }
        public IReadOnlyList<ParameterTendency> Tendencies { get; }
    }
}
