using System.Collections.Generic;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 残り時間から、ブザーを鳴らす時を決める。残り時間に当てはまる段階（<see cref="BuzzerStage"/>）の間隔で鳴らし、
    /// 段階が変わった瞬間（間隔が短くなった瞬間）にも鳴らす（急かされ始めたことが分かるように）。
    /// どの段階にも当てはまらない残り時間の間は鳴らさない。
    /// </summary>
    public sealed class BuzzerSchedule
    {
        private readonly IReadOnlyList<BuzzerStage> _stages;
        private int _currentStage = -1;
        private float _nextRingRemaining;

        public BuzzerSchedule(IReadOnlyList<BuzzerStage> stages)
        {
            _stages = stages;
        }

        /// <summary>今の残り時間を渡し、ブザーを鳴らす時なら true を返す。残り時間は減っていく前提。</summary>
        public bool ShouldRing(float remaining)
        {
            int stage = FindStage(remaining);
            if (stage < 0)
                return false;

            if (stage != _currentStage)
            {
                _currentStage = stage;
                _nextRingRemaining = remaining - _stages[stage].IntervalSeconds;
                return true;
            }

            if (remaining > _nextRingRemaining)
                return false;

            _nextRingRemaining -= _stages[stage].IntervalSeconds;
            return true;
        }

        // 残り時間が「この秒数以下」に当てはまる段階のうち、一番残りが少ない段階
        private int FindStage(float remaining)
        {
            int found = -1;
            float smallest = float.MaxValue;
            for (int i = 0; i < _stages.Count; i++)
            {
                float from = _stages[i].FromRemainingSeconds;
                if (remaining <= from && from < smallest)
                {
                    smallest = from;
                    found = i;
                }
            }
            return found;
        }
    }
}
