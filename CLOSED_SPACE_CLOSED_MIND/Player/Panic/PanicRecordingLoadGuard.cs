namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 録画がゲームの動きを重くしていないかを見張り、重い状態が続いたら録画のコマを段階的に落とす。
    /// 録画でカクつくと、それ自体が遊ぶ人を焦らせて検証を歪めるため、録画よりゲームの動きを優先する。
    ///
    /// 重いフレームの時間を溜め、軽いフレームでは溜まった分を減らす（一瞬の引っかかりでは落とさない）。
    /// 溜まった時間が一定を超えたら1段落とし、一度落としたら戻さない（上げ下げを繰り返して揺れないように）。
    /// 時間は Tick に渡された値で数えるので、テストから進められる。
    /// </summary>
    public sealed class PanicRecordingLoadGuard
    {
        /// <summary>通常のコマ数で録画している段階。</summary>
        public const int FullRate = 0;

        /// <summary>コマ数を半分に落とした段階。</summary>
        public const int HalfRate = 1;

        /// <summary>録画を止めた段階。</summary>
        public const int Stopped = 2;

        private readonly float _slowFrameSeconds;
        private readonly float _slowSecondsBeforeStepDown;
        private float _slowSeconds;

        public PanicRecordingLoadGuard(float slowFrameSeconds, float slowSecondsBeforeStepDown)
        {
            _slowFrameSeconds = slowFrameSeconds;
            _slowSecondsBeforeStepDown = slowSecondsBeforeStepDown;
        }

        /// <summary>今の段階（<see cref="FullRate"/>・<see cref="HalfRate"/>・<see cref="Stopped"/>）。</summary>
        public int Level { get; private set; } = FullRate;

        public bool IsStopped => Level >= Stopped;

        /// <summary>設定のコマ数に掛ける倍率。</summary>
        public float RateScale =>
            Level switch
            {
                FullRate => 1f,
                HalfRate => 0.5f,
                _ => 0f,
            };

        /// <summary>1フレーム分の時間を渡す。段階が変わったら true。</summary>
        public bool Tick(float frameSeconds)
        {
            if (IsStopped)
                return false;

            if (frameSeconds > _slowFrameSeconds)
                _slowSeconds += frameSeconds;
            else
                _slowSeconds = System.Math.Max(0f, _slowSeconds - frameSeconds);

            if (_slowSeconds < _slowSecondsBeforeStepDown)
                return false;

            Level++;
            _slowSeconds = 0f;
            return true;
        }
    }
}
