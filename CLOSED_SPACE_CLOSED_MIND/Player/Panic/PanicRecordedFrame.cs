namespace CreativeAI.Gameplay
{
    /// <summary>録画した1コマ（撮った時刻と、画像ファイルの場所）。</summary>
    public readonly struct PanicRecordedFrame
    {
        /// <summary>撮った時刻（Time.time。焦り度ログの time 列と同じ基準）。</summary>
        public readonly float Time;

        /// <summary>画像ファイルの絶対パス。書き出しは別スレッドなので、読む時はファイルがあるか確かめる。</summary>
        public readonly string Path;

        public PanicRecordedFrame(float time, string path)
        {
            Time = time;
            Path = path;
        }
    }
}
