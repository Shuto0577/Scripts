using System;
using UnityEngine;
using UnityEngine.Assertions;

namespace CaringFailures
{
    /// <summary>
    /// 申請済みシフトの内容を、世話シーンの世話対象と部屋へ反映する。
    /// 世話シーン側に1つ置いて使う。
    ///
    /// パラメータは「加算」ではなく「設定」する。シフトが決めるのは開始時点の値であり、
    /// 世話対象が自前で持っている初期値に足してしまうと傾向どおりの値にならないため。
    /// </summary>
    public class ShiftApplier : MonoBehaviour
    {
        /// <summary>
        /// 閾値をどれだけ踏み越えた値にするか。
        /// 閾値ちょうどに設定すると、時間経過の減衰で次のフレームには条件から外れてしまう。
        /// </summary>
        private const float ThresholdMargin = 5f;

        /// <summary>
        /// 喜怒哀楽由来のステータス。これらは排他的に付与されるため、
        /// 狙ったもの以外は条件を満たさないようにしておく必要がある。
        /// </summary>
        private static readonly StatusType[] EmotionStatuses =
        {
            StatusType.Eruption,
            StatusType.Melancholy,
            StatusType.HighTension,
            StatusType.Cheerful,
        };

        [Tooltip("シーン内の世話対象のパラメータ。未設定ならシーンから探す")]
        [SerializeField] private CaringTargetParameters _targetParameters;

        [Tooltip("シーン内の世話対象のステータス。未設定ならシーンから探す")]
        [SerializeField] private CaringTargetStatus _targetStatus;

        private void Start()
        {
            if (_targetParameters == null) _targetParameters = FindAnyObjectByType<CaringTargetParameters>();
            if (_targetStatus == null) _targetStatus = FindAnyObjectByType<CaringTargetStatus>();

            Assert.IsNotNull(_targetParameters, "[Shift] 世話対象の CaringTargetParameters が見つからない。");
            Assert.IsNotNull(_targetStatus, "[Shift] 世話対象の CaringTargetStatus が見つからない。");

            Apply();
        }

        private void Apply()
        {
            var scheduler = ShiftScheduler.Instance;
            if (scheduler == null || !scheduler.HasSelectedShift)
            {
                // 世話シーンを直接再生した場合はここを通る。シーン側の初期値のまま進める。
                Debug.Log("[Shift] 申請済みのシフトが無いため、シーンの初期値のまま世話を開始する。");
                return;
            }

            var offer = scheduler.SelectedOffer;

            if (RoomEnvironment.Instance != null)
                RoomEnvironment.Instance.SetTimeOfDay(offer.ShiftTimeOfDay);

            foreach (var tendency in offer.Tendencies)
                _targetParameters.SetParameter(tendency.Parameter, TendencyRange.Roll(tendency.Level));

            EnforceGuaranteedStatus(offer.GuaranteedStatus);

            Debug.Log($"[Shift] シフト「{offer.ShiftName}」を適用した。");
        }

        /// <summary>
        /// 「必ず与えられるステータス」を確実に成立させる。
        ///
        /// ステータスは CaringTargetParameters が毎フレーム閾値で付け外しするため、
        /// AddStatus を呼ぶだけではパラメータ起因のものは即座に解除されてしまう。
        /// パラメータ起因のものは閾値を踏ませ、そうでないもの（寝不足・かまちょ）だけ直接付与する。
        /// </summary>
        private void EnforceGuaranteedStatus(StatusType status)
        {
            var species = _targetParameters.SpeciesData;
            if (species == null)
            {
                Debug.LogError("[Shift] 世話対象に種族データが無いため、閾値からステータスを成立させられない。" +
                               "そのまま付与するが、パラメータ起因のものは解除される可能性がある。", this);
                _targetStatus.AddStatus(status);
                return;
            }

            if (!species.TryGetParameterThreshold(status, out var parameter, out float threshold, out bool isUpper))
            {
                _targetStatus.AddStatus(status);
                return;
            }

            // 別の感情が閾値を超えたままだと、優先度によって狙ったステータスが解除される
            if (Array.IndexOf(EmotionStatuses, status) >= 0) SuppressOtherEmotions(species, status);

            _targetParameters.SetParameter(parameter,
                isUpper ? threshold + ThresholdMargin : threshold - ThresholdMargin);
        }

        /// <summary>
        /// 狙った感情ステータス以外が条件を満たさないよう、該当パラメータを閾値未満へ下げる。
        /// すでに条件を満たしていないパラメータは、抽選された傾向を残すためそのままにする。
        /// </summary>
        private void SuppressOtherEmotions(CaringTargetSpeciesData species, StatusType guaranteedStatus)
        {
            foreach (var emotion in EmotionStatuses)
            {
                if (emotion == guaranteedStatus) continue;
                if (!species.TryGetParameterThreshold(emotion, out var parameter, out float threshold, out _)) continue;
                if (_targetParameters.GetParameter(parameter) < threshold) continue;

                _targetParameters.SetParameter(parameter, threshold - ThresholdMargin);
            }
        }
    }
}
