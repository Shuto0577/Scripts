using UnityEngine;
using UnityEngine.Rendering;

namespace CaringFailures
{
    /// <summary>
    /// 汚れマスクに残っているアルファの平均を AsyncGPUReadback で読み戻す。
    ///
    /// 汚れの残量は GPU 上のテクスチャにしか存在しないため、CPU から直接は分からない。
    /// ReadPixels は描画パイプラインを止めるので使えず、
    /// 「消した面積を CPU で見積もる」方式だと、すでに綺麗な場所を擦り続けたときに
    /// 見た目は変わらないのに数値だけ減っていく（シミが見えているのに消滅する）。
    ///
    /// そのため実測値を非同期で取り、それを残量の唯一の根拠とする。
    /// 0.2秒程度の遅れが出るが、掃除の手応えに影響する遅さではない。
    /// </summary>
    public sealed class DirtCoverageSampler
    {
        private bool _isRequesting;

        /// <summary>読み戻しが飛んでいる最中かどうか。多重リクエストを防ぐために見る</summary>
        public bool IsRequesting => _isRequesting;

        /// <summary>
        /// マスク全体の残量を1回だけ読み戻す。結果はフレームをまたいで返る。
        /// </summary>
        /// <param name="generation">
        /// 要求時点の世代。結果が返る前に対象が破棄・再利用される場合があるため、
        /// 受け取り側はこの値が今の世代と一致することを必ず確認すること。
        /// </param>
        /// <param name="onCompleted">第1引数は要求時の世代、第2引数は平均アルファ（0～1）</param>
        public void Request(RenderTexture mask, int generation, System.Action<int, float> onCompleted)
        {
            if (_isRequesting || mask == null) return;

            _isRequesting = true;
            AsyncGPUReadback.Request(mask, 0, TextureFormat.RGBA32,
                request => HandleResult(request, generation, onCompleted));
        }

        /// <summary>
        /// マスクの一部分だけを読み戻す。
        /// 体の汚れのように1枚のマスクへ複数の汚れが同居する場合、
        /// 全体を読むと個々の汚れを落としきったか判定できないため、範囲を絞って読む。
        /// </summary>
        public void RequestRect(RenderTexture mask, RectInt rect, int generation,
            System.Action<int, float> onCompleted)
        {
            if (_isRequesting || mask == null) return;
            if (rect.width <= 0 || rect.height <= 0) return;

            _isRequesting = true;
            // 2Dテクスチャでも z/depth の指定が要る（奥行き1枚ぶんを読む）
            AsyncGPUReadback.Request(mask, 0, rect.x, rect.width, rect.y, rect.height, 0, 1, TextureFormat.RGBA32,
                request => HandleResult(request, generation, onCompleted));
        }

        private void HandleResult(AsyncGPUReadbackRequest request, int generation,
            System.Action<int, float> onCompleted)
        {
            _isRequesting = false;

            if (request.hasError)
            {
                Debug.LogError("[DirtCoverageSampler] 汚れマスクの読み戻しに失敗した。汚れの残量が更新されない。");
                return;
            }

            onCompleted?.Invoke(generation, CalculateAverageAlpha(request));
        }

        private static float CalculateAverageAlpha(AsyncGPUReadbackRequest request)
        {
            var pixels = request.GetData<Color32>();
            if (pixels.Length == 0) return 0f;

            long total = 0;
            for (int i = 0; i < pixels.Length; i++) total += pixels[i].a;

            return total / (255f * pixels.Length);
        }
    }
}
