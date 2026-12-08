using System.Collections.Generic;
using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// シフトの内容をその場で抽選する。
    ///
    /// 候補をアセットとして用意すると毎回同じ内容が並び、作る手間もかかるため、
    /// 「必ず与えられるステータス」と「初期付与パラメータの傾向」を実行時に組み立てる。
    ///
    /// ステータスはパラメータの閾値で自動的に付け外しされる（CaringTargetParameters）ので、
    /// ここでは「狙ったステータスが他のステータスに潰されない」組み合わせだけを作る。
    /// 実際に閾値を踏ませるのは ShiftApplier の役目。
    /// </summary>
    public static class ShiftOfferGenerator
    {
        /// <summary>1シフトにランダムで付ける傾向の数。必ず与えられるステータス分はこれに含まない。</summary>
        private const int TendencyCountMin = 0;
        private const int TendencyCountMax = 3;

        /// <summary>
        /// 必ず与えられるステータスの候補。
        ///
        /// 居眠りは寝不足からの派生で15秒で解除されるため、シフト開始時の状態にはならない。
        /// 暴走危機は「不満度が閾値（既定400/500）以上」という意味になり、開始時点で
        /// ゲームオーバー寸前になってしまうので外している。
        /// </summary>
        private static readonly StatusType[] StatusCandidates =
        {
            StatusType.Hungry,
            StatusType.Dirty,
            StatusType.Fat,
            StatusType.Eruption,
            StatusType.Melancholy,
            StatusType.HighTension,
            StatusType.Cheerful,
            StatusType.Clingy,
            StatusType.SleepDeprived,
        };

        /// <summary>
        /// 傾向を与えてよいパラメータ。
        /// 不満度はゲームオーバー条件そのものなので、シフト側では触らない。
        /// </summary>
        private static readonly ParameterType[] TendencyCandidates =
        {
            ParameterType.Joy,
            ParameterType.Anger,
            ParameterType.Sorrow,
            ParameterType.Fun,
            ParameterType.Cleanliness,
            ParameterType.Fullness,
        };

        /// <summary>喜怒哀楽のパラメータ。これらに由来するステータスは排他的に付与される。</summary>
        private static readonly ParameterType[] EmotionParameters =
        {
            ParameterType.Joy,
            ParameterType.Anger,
            ParameterType.Sorrow,
            ParameterType.Fun,
        };

        private static readonly TimeOfDay[] TimeOfDayValues =
        {
            TimeOfDay.Morning,
            TimeOfDay.Noon,
            TimeOfDay.Night,
        };

        /// <summary>
        /// シフトを指定数だけ抽選する。
        /// 同じ日に同じステータスのシフトが並ぶと選ぶ意味が薄いため、
        /// 必ず与えられるステータスは重複しないようにする。
        /// </summary>
        public static List<ShiftOffer> Generate(int count)
        {
            var statusPool = new List<StatusType>(StatusCandidates);
            var offers = new List<ShiftOffer>();

            int drawCount = Mathf.Min(count, statusPool.Count);
            for (int i = 0; i < drawCount; i++)
            {
                int pick = Random.Range(0, statusPool.Count);
                offers.Add(GenerateOne(statusPool[pick]));
                statusPool.RemoveAt(pick);
            }
            return offers;
        }

        private static ShiftOffer GenerateOne(StatusType guaranteedStatus)
        {
            var timeOfDay = TimeOfDayValues[Random.Range(0, TimeOfDayValues.Length)];
            var tendencies = RollTendencies(guaranteedStatus);

            string name = $"{GameTermLabels.Of(timeOfDay)}のシフト（{GameTermLabels.Of(guaranteedStatus)}）";
            return new ShiftOffer(name, timeOfDay, guaranteedStatus, tendencies);
        }

        private static List<ParameterTendency> RollTendencies(StatusType guaranteedStatus)
        {
            var pool = BuildTendencyPool(guaranteedStatus);
            var tendencies = new List<ParameterTendency>();

            int count = Mathf.Min(Random.Range(TendencyCountMin, TendencyCountMax + 1), pool.Count);
            for (int i = 0; i < count; i++)
            {
                int pick = Random.Range(0, pool.Count);
                tendencies.Add(new ParameterTendency(pool[pick], RollLevel()));
                pool.RemoveAt(pick);
            }
            return tendencies;
        }

        /// <summary>
        /// 必ず与えられるステータスと噛み合わないパラメータを除いた候補を作る。
        ///
        /// ・ステータスを決めているパラメータ自体
        ///   （ShiftApplier が閾値ちょうどに設定するので、傾向で上書きすると成立しなくなる）
        /// ・喜怒哀楽由来のステータスなら、喜怒哀楽すべて
        ///   （これらは排他的に付与されるため、別の感情が閾値を超えると狙ったものが解除される）
        /// </summary>
        private static List<ParameterType> BuildTendencyPool(StatusType guaranteedStatus)
        {
            var pool = new List<ParameterType>(TendencyCandidates);

            if (!CaringTargetSpeciesData.TryGetDrivingParameter(guaranteedStatus, out var drivingParameter, out _))
            {
                // 寝不足・かまちょはパラメータ起因ではないので、どの傾向とも衝突しない
                return pool;
            }

            pool.Remove(drivingParameter);

            if (System.Array.IndexOf(EmotionParameters, drivingParameter) >= 0)
            {
                foreach (var emotion in EmotionParameters) pool.Remove(emotion);
            }
            return pool;
        }

        /// <summary>傾向は「高め」か「低め」のどちらか。それぞれ同じ確率で出る。</summary>
        private static TendencyLevel RollLevel()
            => Random.value < 0.5f ? TendencyLevel.Low : TendencyLevel.High;
    }
}
