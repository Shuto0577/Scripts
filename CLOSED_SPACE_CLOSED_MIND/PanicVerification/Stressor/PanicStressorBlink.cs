namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 本物のボスの目を、ゆっくり点滅させるための点灯・消灯の時刻を決める。
    /// 光り続けると本物がすぐ分かってしまうため、間隔をばらつかせて「よく見れば分かる」程度にとどめる。
    /// 乱数は呼ぶ側が渡すので、テストでは結果を固定できる。
    /// </summary>
    public sealed class PanicStressorBlink
    {
        private readonly float _onSeconds;
        private readonly float _offSecondsMin;
        private readonly float _offSecondsMax;
        private readonly System.Random _random;
        private float _remaining;

        /// <param name="onSeconds">1回光っている時間（秒）。</param>
        /// <param name="offSecondsMin">消えている時間の最小（秒）。</param>
        /// <param name="offSecondsMax">消えている時間の最大（秒）。</param>
        public PanicStressorBlink(
            float onSeconds,
            float offSecondsMin,
            float offSecondsMax,
            System.Random random
        )
        {
            _onSeconds = onSeconds;
            _offSecondsMin = offSecondsMin;
            _offSecondsMax = offSecondsMax;
            _random = random;
            Restart();
        }

        /// <summary>今光っているか。</summary>
        public bool IsOn { get; private set; }

        /// <summary>消えた状態から数え直す（出てきた直後に光らないように）。</summary>
        public void Restart()
        {
            IsOn = false;
            _remaining = NextOffSeconds();
        }

        /// <summary>経過時間を進め、光る・消えるを切り替える。切り替わったフレームは true を返す。</summary>
        public bool Tick(float deltaTime)
        {
            _remaining -= deltaTime;
            if (_remaining > 0f)
                return false;

            IsOn = !IsOn;
            _remaining = IsOn ? _onSeconds : NextOffSeconds();
            return true;
        }

        private float NextOffSeconds() =>
            _offSecondsMin + (float)_random.NextDouble() * (_offSecondsMax - _offSecondsMin);
    }
}
