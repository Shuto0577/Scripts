using System;
using System.Collections.Generic;
using System.Linq;

namespace CaringFailures
{
    /// <summary>
    /// パラメータの変動を原因ごとに記録し、直近数秒の合計を返す（デバッグ表示用）。
    /// 「何が要因でパラメータが上がっているのか」を確かめるためのもので、ゲームの進行には使わない。
    ///
    /// 1秒ごとの区切りに足していき、古い区切りから捨てる。
    /// 毎フレームの自然変動も単発の変動（ボールを殴った +30 など）も、同じ「直近N秒の合計」で並べて比べられる。
    /// </summary>
    public class ParameterChangeHistory
    {
        private const float BucketSeconds = 1f;

        /// <summary>合計が絶対値でこれ未満の原因は表示しない（丸めると0になる程度の揺れ）</summary>
        private const float DisplayThreshold = 0.05f;

        private readonly Dictionary<(ParameterType, ParameterChangeCause), float>[] _buckets;
        private int _currentBucket;
        private float _currentBucketStartTime;

        public int WindowSeconds => _buckets.Length;

        public ParameterChangeHistory(int windowSeconds)
        {
            _buckets = new Dictionary<(ParameterType, ParameterChangeCause), float>[windowSeconds];
            for (int i = 0; i < _buckets.Length; i++)
                _buckets[i] = new Dictionary<(ParameterType, ParameterChangeCause), float>();
        }

        public void Record(ParameterType type, float delta, ParameterChangeCause cause, float time)
        {
            Advance(time);

            var bucket = _buckets[_currentBucket];
            bucket.TryGetValue((type, cause), out float sum);
            bucket[(type, cause)] = sum + delta;
        }

        /// <summary>指定パラメータの、直近の変動量を原因ごとに合計し、大きい順に返す。</summary>
        public IEnumerable<(ParameterChangeCause cause, float total)> GetTotals(ParameterType type, float time)
        {
            Advance(time);

            var totals = new Dictionary<ParameterChangeCause, float>();
            foreach (var bucket in _buckets)
            {
                foreach (var pair in bucket)
                {
                    if (pair.Key.Item1 != type) continue;
                    totals.TryGetValue(pair.Key.Item2, out float sum);
                    totals[pair.Key.Item2] = sum + pair.Value;
                }
            }

            return totals
                .Where(pair => Math.Abs(pair.Value) >= DisplayThreshold)
                .OrderByDescending(pair => Math.Abs(pair.Value))
                .Select(pair => (pair.Key, pair.Value));
        }

        /// <summary>経過した区切りぶん先へ進め、進んだ先の区切りを空にする。</summary>
        private void Advance(float time)
        {
            int steps = 0;
            while (time - _currentBucketStartTime >= BucketSeconds && steps < _buckets.Length)
            {
                _currentBucket = (_currentBucket + 1) % _buckets.Length;
                _buckets[_currentBucket].Clear();
                _currentBucketStartTime += BucketSeconds;
                steps++;
            }

            // 長く記録が無かった（全区切りを空にした）場合は、今の時刻から数え直す
            if (time - _currentBucketStartTime >= BucketSeconds) _currentBucketStartTime = time;
        }
    }
}
