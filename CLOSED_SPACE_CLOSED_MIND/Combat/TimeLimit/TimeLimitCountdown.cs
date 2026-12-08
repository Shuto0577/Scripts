namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 制限時間の残りを数える。始めてから決めた秒数が過ぎたら、1回だけ「時間切れ」を返す。
    /// 時間は Tick に渡された経過時間で数えるので、テストから時間を進められる。
    /// </summary>
    public sealed class TimeLimitCountdown
    {
        private bool _hasExpired;

        public TimeLimitCountdown(float limitSeconds)
        {
            Remaining = limitSeconds;
        }

        /// <summary>残り時間（秒）。0 未満にはならない。</summary>
        public float Remaining { get; private set; }

        /// <summary>数えている最中か（始めていて、止めておらず、時間切れになっていない）。</summary>
        public bool IsRunning { get; private set; }

        /// <summary>数え始める。</summary>
        public void Start() => IsRunning = !_hasExpired;

        /// <summary>数えるのをやめる（戦闘に勝った・倒れたなど）。残り時間はそのまま残す。</summary>
        public void Stop() => IsRunning = false;

        /// <summary>経過時間を進め、このフレームで時間切れになったら true を返す。</summary>
        public bool Tick(float deltaTime)
        {
            if (!IsRunning)
                return false;

            Remaining -= deltaTime;
            if (Remaining > 0f)
                return false;

            Remaining = 0f;
            IsRunning = false;
            _hasExpired = true;
            return true;
        }
    }
}
