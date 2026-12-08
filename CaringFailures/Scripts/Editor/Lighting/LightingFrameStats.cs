using Unity.Profiling;

namespace CaringFailures.EditorTools
{
    /// <summary>
    /// プレイ中の描画負荷の目安を、プロファイラのカウンタから読む。
    /// 影設定ツールで、設定を切り替えたときの負荷の変化をその場で見るために使う。
    ///
    /// エディタ上の値なので、エディタ自身の処理も含む。絶対値ではなく、
    /// 同じ視点で設定を切り替えたときの差を見るためのもの。正確な値はビルドを Profiler で測る。
    /// カウンタが取れない環境では IsValid が false になり、表示側で「取得不可」とする。
    /// </summary>
    public sealed class LightingFrameStats : System.IDisposable
    {
        /// <summary>平均を取るフレーム数。1フレームの値はぶれが大きく比較にならないため。</summary>
        private const int SampleCount = 30;

        private ProfilerRecorder _mainThread;
        private ProfilerRecorder _renderThread;
        private ProfilerRecorder _shadowCasters;

        public void Start()
        {
            _mainThread = ProfilerRecorder.StartNew(ProfilerCategory.Internal, "Main Thread", SampleCount);
            _renderThread = ProfilerRecorder.StartNew(ProfilerCategory.Internal, "Render Thread", SampleCount);
            _shadowCasters = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Shadow Casters Count", SampleCount);
        }

        public void Dispose()
        {
            _mainThread.Dispose();
            _renderThread.Dispose();
            _shadowCasters.Dispose();
        }

        public bool TryGetMainThreadMs(out double ms) => TryGetAverage(_mainThread, 1e-6, out ms);
        public bool TryGetRenderThreadMs(out double ms) => TryGetAverage(_renderThread, 1e-6, out ms);
        public bool TryGetShadowCasters(out double count) => TryGetAverage(_shadowCasters, 1.0, out count);

        private static bool TryGetAverage(ProfilerRecorder recorder, double scale, out double average)
        {
            average = 0;
            if (!recorder.Valid || recorder.Count == 0) return false;

            double sum = 0;
            for (int i = 0; i < recorder.Count; i++) sum += recorder.GetSample(i).Value;
            average = sum / recorder.Count * scale;
            return true;
        }
    }
}
