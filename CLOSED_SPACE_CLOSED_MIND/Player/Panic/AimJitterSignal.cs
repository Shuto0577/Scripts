using System;
using System.Collections.Generic;
using UnityEngine;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 指標3: ジッター（照準の不安定さ）
    /// 交戦中に弓を構えている間、照準がどれだけ定まらずに揺れているかを測る。
    ///
    /// 直近の一定時間の照準の向き（左右と上下）を、時間に対する直線で近似し、直線からのずれの大きさ（度）を揺れとする。
    /// 動き回るボスを一定の速さで滑らかに追う操作は直線に乗るので揺れにならず、狙いが定まらずにふらつく動きだけが残る。
    /// 以前は「行き過ぎては戻す」切り返しの回数で数えていたが、測りたいのは回数ではなく照準の不安定さそのものなので、揺れの大きさで測る。
    /// </summary>
    [Serializable]
    public class AimJitterSignal : PanicSignal
    {
        // スコアがこの値に達したら兆候として通知する
        private const float SignalScore = 0.5f;

        // 裏付けの確信度は中の段（不安で狙いのばらつきが増え、別の研究でも同じ向き：Causer et al., 2011、
        // ただし測ったのは試行ごとのばらつきで、マウスの研究では差が出なかった）。1つでは「焦り」に届かない高さにする
        private const float DefaultWeight = 0.45f;

        [Tooltip("揺れを測る直近の時間幅（秒）")]
        [SerializeField]
        [Min(0.1f)]
        private float _window = 1f;

        [Tooltip(
            "構えてからこの秒数は測らない。構えた直後に狙いへ向け直す動きを揺れと数えないため"
        )]
        [SerializeField]
        [Min(0f)]
        private float _aimStartGrace = 0.3f;

        [Tooltip(
            "照準の記録がこの秒数分たまるまでは揺れを0とする。短すぎる記録では直線の近似が当てにならないため"
        )]
        [SerializeField]
        [Min(0.05f)]
        private float _minSpan = 0.5f;

        [Tooltip("揺れ（度）がこの値以下なら0点。落ち着いて狙っていても出る細かな揺れを除くため")]
        [SerializeField]
        [Min(0f)]
        private float _calmWobbleDegrees = 0.3f;

        [Tooltip("揺れ（度）がこの値以上なら満点")]
        [SerializeField]
        [Min(0.01f)]
        private float _maxWobbleDegrees = 2f;

        private struct AimSample
        {
            public float Time;
            public float Yaw;
            public float Pitch;
        }

        // 判定の時間幅内の照準の記録（古い順）。角度は 0/360 度をまたいでも連続するよう積み上げた値
        private readonly Queue<AimSample> _samples = new Queue<AimSample>();

        // Time.time は EditMode で進まないため、経過時間は Tick の deltaTime で数える
        private float _clock;
        private float _aimingSeconds;
        private bool _hasPrevAngles;
        private float _prevYaw;
        private float _prevPitch;
        private float _unwrappedYaw;
        private float _unwrappedPitch;
        private float _wobbleDegrees;
        private bool _isSignalActive;

        public AimJitterSignal()
            : base(DefaultWeight) { }

        public override PanicCategory Category => PanicCategory.Indecision;

        public override string DisplayName => "ジッター";

        public override float Score =>
            Mathf.Clamp01(
                (_wobbleDegrees - _calmWobbleDegrees) / (_maxWobbleDegrees - _calmWobbleDegrees)
            );

        public override float RawValue => _wobbleDegrees;

        public override string RawValueUnit => "照準の揺れ度";

        /// <summary>直近の時間幅での照準の揺れ（直線からのずれの大きさ、度）</summary>
        public float WobbleDegrees => _wobbleDegrees;

        public override void Tick(PanicContext context, float deltaTime)
        {
            _clock += deltaTime;

            if (!context.IsInCombat || !context.IsAiming)
            {
                // 構えを解いたら照準の迷いは終わったとみなし、記録ごと捨てる
                ClearAim();
                UpdateActiveState(ref _isSignalActive, false);
                return;
            }

            AccumulateAngles(context.CameraYaw, context.CameraPitch);
            _aimingSeconds += deltaTime;
            if (_aimingSeconds < _aimStartGrace)
                return;

            _samples.Enqueue(
                new AimSample
                {
                    Time = _clock,
                    Yaw = _unwrappedYaw,
                    Pitch = _unwrappedPitch,
                }
            );
            while (_samples.Count > 0 && _clock - _samples.Peek().Time > _window)
            {
                _samples.Dequeue();
            }

            _wobbleDegrees = MeasureWobble();
            UpdateActiveState(ref _isSignalActive, Score >= SignalScore);
        }

        /// <summary>前フレームからの回転を足し、0/360 度をまたいでも連続する角度にする。</summary>
        private void AccumulateAngles(float yaw, float pitch)
        {
            if (!_hasPrevAngles)
            {
                _hasPrevAngles = true;
                _unwrappedYaw = yaw;
                _unwrappedPitch = pitch;
            }
            else
            {
                _unwrappedYaw += Mathf.DeltaAngle(_prevYaw, yaw);
                _unwrappedPitch += Mathf.DeltaAngle(_prevPitch, pitch);
            }
            _prevYaw = yaw;
            _prevPitch = pitch;
        }

        /// <summary>左右・上下それぞれの直線からのずれ（二乗平均の平方根）を合わせた揺れ（度）。</summary>
        private float MeasureWobble()
        {
            if (_samples.Count < 3 || _clock - _samples.Peek().Time < _minSpan)
                return 0f;

            float yawResidual = LinearFitResidual(sample => sample.Yaw);
            float pitchResidual = LinearFitResidual(sample => sample.Pitch);
            return Mathf.Sqrt(yawResidual * yawResidual + pitchResidual * pitchResidual);
        }

        /// <summary>角度を時間の直線（最小二乗）で近似した時の、ずれの二乗平均の平方根（度）。</summary>
        private float LinearFitResidual(Func<AimSample, float> angleOf)
        {
            int count = _samples.Count;
            float meanTime = 0f;
            float meanAngle = 0f;
            foreach (AimSample sample in _samples)
            {
                meanTime += sample.Time;
                meanAngle += angleOf(sample);
            }
            meanTime /= count;
            meanAngle /= count;

            float covariance = 0f;
            float timeVariance = 0f;
            foreach (AimSample sample in _samples)
            {
                float dt = sample.Time - meanTime;
                covariance += dt * (angleOf(sample) - meanAngle);
                timeVariance += dt * dt;
            }
            float slope = timeVariance > 0f ? covariance / timeVariance : 0f;

            float squaredError = 0f;
            foreach (AimSample sample in _samples)
            {
                float predicted = meanAngle + slope * (sample.Time - meanTime);
                float error = angleOf(sample) - predicted;
                squaredError += error * error;
            }
            return Mathf.Sqrt(squaredError / count);
        }

        private void ClearAim()
        {
            _samples.Clear();
            _aimingSeconds = 0f;
            _hasPrevAngles = false;
            _wobbleDegrees = 0f;
        }
    }
}
