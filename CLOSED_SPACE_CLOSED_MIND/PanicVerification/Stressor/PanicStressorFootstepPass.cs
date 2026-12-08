using UnityEngine;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 姿のないボスの気配として、プレイヤーのそばを横切って走り抜ける足音の通り道。
    /// 決めた向きの直線上を、始点から終点まで走る速さで進み、1歩の間隔ごとに「今ここで1歩鳴らす」を返す。
    /// 音を鳴らすのは呼ぶ側（どの音を使うかを知らなくて済むように）。
    /// </summary>
    public sealed class PanicStressorFootstepPass
    {
        private readonly Vector3 _start;
        private readonly Vector3 _end;
        private readonly float _duration;
        private readonly float _stepInterval;
        private float _elapsed;
        private float _nextStepTime;

        /// <param name="start">走り始める位置。</param>
        /// <param name="end">走り終える位置。</param>
        /// <param name="speed">走る速さ（m/秒）。</param>
        /// <param name="stepInterval">1歩の間隔（秒）。</param>
        public PanicStressorFootstepPass(
            Vector3 start,
            Vector3 end,
            float speed,
            float stepInterval
        )
        {
            _start = start;
            _end = end;
            _duration = Vector3.Distance(start, end) / Mathf.Max(0.1f, speed);
            _stepInterval = Mathf.Max(0.05f, stepInterval);
        }

        /// <summary>
        /// center のそばを横切る通り道を作る。angleDegrees の向き（水平、Z 前方から時計回り）へ走り、
        /// 通り道が center に最も近づく所で、横に passDistance だけ離れる。
        /// </summary>
        /// <param name="length">通り道の長さ（m）。center の前後に半分ずつ伸ばす。</param>
        public static PanicStressorFootstepPass Across(
            Vector3 center,
            float angleDegrees,
            float passDistance,
            float length,
            float speed,
            float stepInterval
        )
        {
            float radians = angleDegrees * Mathf.Deg2Rad;
            var direction = new Vector3(Mathf.Sin(radians), 0f, Mathf.Cos(radians));
            Vector3 side = Vector3.Cross(Vector3.up, direction);
            Vector3 start = center + side * passDistance - direction * (length * 0.5f);
            Vector3 end = start + direction * length;
            return new PanicStressorFootstepPass(start, end, speed, stepInterval);
        }

        /// <summary>走り終えたか。</summary>
        public bool IsFinished => _elapsed >= _duration;

        /// <summary>時間を進め、1歩鳴らす時なら true と、鳴らす位置を返す。</summary>
        public bool Tick(float deltaTime, out Vector3 stepPosition)
        {
            _elapsed += deltaTime;
            stepPosition = Vector3.Lerp(_start, _end, Mathf.Clamp01(_elapsed / _duration));
            if (_elapsed < _nextStepTime || _elapsed > _duration)
                return false;

            _nextStepTime = _elapsed + _stepInterval;
            return true;
        }
    }
}
