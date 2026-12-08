using UnityEngine;
using UnityEngine.Rendering;

namespace CaringFailures
{
    /// <summary>
    /// AsyncGPUReadback が返す配列の行順（UVのV=0が先頭か末尾か）を、起動時に一度だけ実測する。
    ///
    /// マスク全体の平均を取るだけなら行順は関係ないが、
    /// 体の汚れのように「マスクの一部分だけを読み戻す」場合は、
    /// 読み戻す矩形のY原点をどちらに取るかで測る場所が上下逆になり、
    /// 「落としきったのに汚れが消えない」という無言の失敗になる。
    ///
    /// この行順はグラフィックスAPIによって変わるため、決め打ちにせず実測する。
    /// </summary>
    public static class DirtMaskOrientation
    {
        private const int ProbeResolution = 4;

        private static bool _isCalibrating;

        /// <summary>実測が終わったか。終わるまで部分読み戻しを使ってはいけない</summary>
        public static bool IsCalibrated { get; private set; }

        /// <summary>読み戻し配列の先頭が UV の上側（V=1側）かどうか</summary>
        public static bool IsFlipped { get; private set; }

        /// <summary>
        /// 実測を開始する。何度呼んでも実際に走るのは一度だけ。
        /// </summary>
        public static void Calibrate(DirtMaskPainter painter)
        {
            if (IsCalibrated || _isCalibrating) return;
            _isCalibrating = true;

            RenderTexture probe = painter.CreateMask(ProbeResolution);
            // 読み戻し完了前にシーン遷移が挟まると、どこからも参照されていないこの RT は
            // UnloadUnusedAssets で破棄され、完了時の Release が MissingReferenceException になる。
            probe.hideFlags = HideFlags.HideAndDontSave;
            painter.Clear(probe);

            // UV の下半分（V < 0.5）だけを塗る
            painter.AddSplat(probe, Texture2D.whiteTexture,
                new Vector2(0.5f, 0.25f), new Vector2(0.6f, 0.26f), 0f, 1f);

            AsyncGPUReadback.Request(probe, 0, TextureFormat.RGBA32, request =>
            {
                if (request.hasError)
                {
                    Debug.LogError("[DirtMaskOrientation] 行順の実測に失敗した。" +
                                   "体の汚れを落としきった判定が正しく働かない可能性がある。");
                }
                else
                {
                    IsFlipped = IsTopHalfFirst(request);
                    IsCalibrated = true;
                }

                // 再生停止時は Unity 側が先に破棄していることがある
                if (probe != null)
                {
                    probe.Release();
                    Object.Destroy(probe);
                }
                _isCalibrating = false;
            });
        }

        /// <summary>
        /// UV座標の矩形を、読み戻しに渡すピクセル矩形へ変換する。
        /// </summary>
        public static RectInt ToReadbackRect(Vector2 centerUv, Vector2 radiusUv, int resolution)
        {
            int xMin = Mathf.Clamp(Mathf.FloorToInt((centerUv.x - radiusUv.x) * resolution), 0, resolution - 1);
            int xMax = Mathf.Clamp(Mathf.CeilToInt((centerUv.x + radiusUv.x) * resolution), xMin + 1, resolution);

            float vMin = centerUv.y - radiusUv.y;
            float vMax = centerUv.y + radiusUv.y;
            if (IsFlipped)
            {
                float swapped = 1f - vMax;
                vMax = 1f - vMin;
                vMin = swapped;
            }

            int yMin = Mathf.Clamp(Mathf.FloorToInt(vMin * resolution), 0, resolution - 1);
            int yMax = Mathf.Clamp(Mathf.CeilToInt(vMax * resolution), yMin + 1, resolution);

            return new RectInt(xMin, yMin, xMax - xMin, yMax - yMin);
        }

        /// <summary>塗った下半分が配列の後ろ側に来ていれば、行順は反転している。</summary>
        private static bool IsTopHalfFirst(AsyncGPUReadbackRequest request)
        {
            var pixels = request.GetData<Color32>();
            int half = pixels.Length / 2;

            int first = 0;
            int second = 0;
            for (int i = 0; i < half; i++) first += pixels[i].a;
            for (int i = half; i < pixels.Length; i++) second += pixels[i].a;

            return first < second;
        }
    }
}
