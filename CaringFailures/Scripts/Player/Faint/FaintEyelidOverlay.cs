using UnityEngine;
using UnityEngine.UI;

namespace CaringFailures
{
    /// <summary>
    /// 体力0で気を失う演出の、まぶたが閉じていく絵。画面の上下から黒いまぶたを寄せる。
    ///
    /// まぶたの縁は目の形に合わせて弓なりにする（上まぶたは中央が高く、下まぶたは中央が低い）。
    /// 寄せていくと目尻側から先に閉じ、最後に中央が閉じる。縁はぼかして、まぶた越しの柔らかい暗さにする。
    ///
    /// プレハブやシーンの設定を不要にするため、演出の開始時に画面いっぱいの Canvas とまぶたの絵を作る。
    /// 絵は「開き具合（1＝開いている、0＝閉じきった）」だけから決まる（Apply）。
    /// </summary>
    public class FaintEyelidOverlay : MonoBehaviour
    {
        [Tooltip("まぶたの色")]
        [SerializeField] private Color _lidColor = Color.black;

        [Tooltip("まぶたの縁の弓なりの深さ（画面の高さに対する割合）。0なら縁がまっすぐになる")]
        [SerializeField, Range(0f, 0.5f)] private float _curveDepth = 0.2f;

        [Tooltip("まぶたの縁のぼかしの幅（画面の高さに対する割合）")]
        [SerializeField, Range(0.001f, 0.3f)] private float _edgeSoftness = 0.08f;

        [Tooltip("Canvas の描画順。HUD より上、暗転（FaderCanvas の 300）より下にする")]
        [SerializeField] private int _sortingOrder = 290;

        /// <summary>まぶたの絵の解像度。縁はぼかすので粗くてよい</summary>
        private const int TextureSize = 128;

        private Canvas _canvas;
        private RectTransform _canvasRect;
        private RawImage _upperLid;
        private RawImage _lowerLid;
        private Texture2D _lidTexture;

        /// <summary>今の絵を作ったときの形。Inspector で変えられたら作り直す</summary>
        private float _builtCurveDepth = -1f;
        private float _builtEdgeSoftness = -1f;

        private void OnDestroy() => End();

        /// <summary>まぶたを開いた状態で出す。</summary>
        public void Begin()
        {
            End();

            var canvasObject = new GameObject("FaintEyelidCanvas");
            _canvas = canvasObject.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = _sortingOrder;
            _canvasRect = (RectTransform)canvasObject.transform;

            // 上まぶたは絵をそのまま、下まぶたは上下を反転して使う（縁が中央を向く）
            _upperLid = CreateLid("UpperLid", pivotY: 0f, new Rect(0f, 0f, 1f, 1f));
            _lowerLid = CreateLid("LowerLid", pivotY: 1f, new Rect(0f, 1f, 1f, -1f));

            Apply(1f);
        }

        /// <summary>開き具合（1＝開いている、0＝閉じきった）から、その時のまぶたの位置を決める。</summary>
        public void Apply(float openness)
        {
            if (_canvas == null) return;

            RebuildTextureIfChanged();

            // まぶたの下端（上まぶたの場合）の位置を、画面中央からの高さ（画面の高さに対する割合）で表す。
            // 開いている：画面の上端。閉じきった：縁の中央（一番高い所）がちょうど画面中央に来る位置
            float edge = Mathf.Lerp(-_curveDepth, 0.5f, Mathf.Clamp01(openness));
            float screenHeight = _canvasRect.rect.height;
            float lidHeight = LidHeightRatio * screenHeight;

            _upperLid.rectTransform.sizeDelta = new Vector2(0f, lidHeight);
            _upperLid.rectTransform.anchoredPosition = new Vector2(0f, edge * screenHeight);
            _lowerLid.rectTransform.sizeDelta = new Vector2(0f, lidHeight);
            _lowerLid.rectTransform.anchoredPosition = new Vector2(0f, -edge * screenHeight);

            _upperLid.color = _lidColor;
            _lowerLid.color = _lidColor;
        }

        /// <summary>まぶたを消す。</summary>
        public void End()
        {
            if (_canvas != null) Destroy(_canvas.gameObject);
            if (_lidTexture != null) Destroy(_lidTexture);
            _canvas = null;
            _lidTexture = null;
            _builtCurveDepth = _builtEdgeSoftness = -1f;
        }

        /// <summary>
        /// まぶた1枚の高さ（画面の高さに対する割合）。閉じきったときに、縁の中央から画面の端まで覆える高さ
        /// </summary>
        private float LidHeightRatio => 0.5f + _curveDepth;

        private RawImage CreateLid(string lidName, float pivotY, Rect uvRect)
        {
            var lidObject = new GameObject(lidName, typeof(RectTransform));
            lidObject.transform.SetParent(_canvas.transform, false);

            var rect = (RectTransform)lidObject.transform;
            rect.anchorMin = new Vector2(0f, 0.5f);
            rect.anchorMax = new Vector2(1f, 0.5f);
            rect.pivot = new Vector2(0.5f, pivotY);

            var image = lidObject.AddComponent<RawImage>();
            image.uvRect = uvRect;
            image.raycastTarget = false;
            return image;
        }

        /// <summary>
        /// 上まぶたの絵を作る。下端から上へ、縁より上は不透明、縁の下はぼかしの幅で透明へ抜ける。
        /// 縁の高さは横位置の2次曲線で、中央で弓なりの深さ、両端で0（絵の下端）になる。
        /// </summary>
        private void RebuildTextureIfChanged()
        {
            if (_lidTexture != null
                && Mathf.Approximately(_builtCurveDepth, _curveDepth)
                && Mathf.Approximately(_builtEdgeSoftness, _edgeSoftness)) return;

            if (_lidTexture == null)
            {
                _lidTexture = new Texture2D(TextureSize, TextureSize, TextureFormat.RGBA32, false)
                {
                    wrapMode = TextureWrapMode.Clamp,
                    name = "FaintEyelid",
                };
            }

            float lidHeight = LidHeightRatio;
            var pixels = new Color32[TextureSize * TextureSize];
            for (int y = 0; y < TextureSize; y++)
            {
                // 絵の下端からの高さ（画面の高さに対する割合）
                float height = (y + 0.5f) / TextureSize * lidHeight;
                for (int x = 0; x < TextureSize; x++)
                {
                    float across = (x + 0.5f) / TextureSize * 2f - 1f; // 左端 -1 〜 右端 1
                    float edgeHeight = _curveDepth * (1f - across * across);
                    float alpha = Mathf.SmoothStep(0f, 1f, (height - (edgeHeight - _edgeSoftness)) / _edgeSoftness);
                    pixels[y * TextureSize + x] = new Color32(255, 255, 255, (byte)(alpha * 255f));
                }
            }

            _lidTexture.SetPixels32(pixels);
            _lidTexture.Apply();
            _upperLid.texture = _lidTexture;
            _lowerLid.texture = _lidTexture;

            _builtCurveDepth = _curveDepth;
            _builtEdgeSoftness = _edgeSoftness;
        }
    }
}
