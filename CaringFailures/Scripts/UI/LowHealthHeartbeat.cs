using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

namespace CaringFailures
{
    /// <summary>
    /// 体力が少ない間、心臓の音を鳴らし、その鼓動に合わせて画面の縁の薄い赤を内側へ少し広げて戻す。
    /// 縁の赤は設定（PresentationSettings.LowHealthVignette）でオフにできる。
    /// 赤の濃さは変えず、届く範囲だけを動かす。体力が戻るか 0 になったら（気絶演出に任せる）消える。
    ///
    /// シーンの Volume には元から黒いビネットがあるため、ポストエフェクトのビネットは書き換えず、
    /// HUD の Canvas に重ねる画面いっぱいの RawImage で赤を出す。縁の赤い絵は起動時に作る。
    /// 範囲の広げ方：絵の端は赤のまま伸びる（Clamp）ので、uvRect で絵を縮めて見せると赤が内側へ広がる。
    /// </summary>
    [RequireComponent(typeof(RawImage))]
    [RequireComponent(typeof(AudioSource))]
    public class LowHealthHeartbeat : MonoBehaviour
    {
        /// <summary>縁の赤い絵の一辺の画素数。なめらかなぼかしだけなので小さくて足りる</summary>
        private const int TextureSize = 128;

        [SerializeField] private PlayerStats _playerStats;

        [Tooltip("1回分の心臓の音（ドクン）。鼓動ごとに1回鳴らす")]
        [SerializeField] private SoundCue _heartbeatSound;

        [Header("いつ出すか")]
        [Tooltip("体力がこの割合を下回ると出る（0.3 で3割）")]
        [SerializeField, Range(0.05f, 1f)] private float _healthRatioThreshold = 0.3f;

        [Tooltip("出し始めと消すときのフェード（秒）")]
        [SerializeField, Min(0f)] private float _fadeDuration = 0.6f;

        [Header("鼓動の間隔（体力が減るほど速く）")]
        [Tooltip("体力が上の割合ちょうどのときの、鼓動から次の鼓動までの秒数")]
        [SerializeField, Min(0.1f)] private float _beatIntervalAtThreshold = 1.0f;

        [Tooltip("体力が 0 に近いときの、鼓動から次の鼓動までの秒数")]
        [SerializeField, Min(0.1f)] private float _beatIntervalNearEmpty = 0.5f;

        [Header("縁の赤")]
        [Tooltip("赤の色。A（不透明度）で薄さを決める")]
        [SerializeField] private Color _vignetteColor = new Color(0.8f, 0f, 0f, 0.35f);

        [Tooltip("画面中央からの距離（中央0、上下左右の端1）で、ここから外側へ赤くなり始める")]
        [SerializeField, Range(0f, 1.5f)] private float _innerRadius = 0.6f;

        [Tooltip("画面中央からの距離（中央0、上下左右の端1）で、ここより外側は赤が最も濃い")]
        [SerializeField, Range(0.05f, 1.5f)] private float _outerRadius = 1.1f;

        [Header("鼓動の広がり")]
        [Tooltip("鼓動の瞬間に、赤が内側へ広がる量（0.1 で画面の約1割ぶん縁の赤が太る）")]
        [SerializeField, Range(0f, 0.5f)] private float _pulseWiden = 0.1f;

        [Tooltip("広がりきるまでの時間（秒）")]
        [SerializeField, Min(0.01f)] private float _pulseExpandDuration = 0.08f;

        [Tooltip("広がった状態から元に戻るまでの時間（秒）")]
        [SerializeField, Min(0.01f)] private float _pulseReturnDuration = 0.4f;

        private RawImage _image;
        private AudioSource _audioSource;
        private Texture2D _texture;
        private bool _isShowing;
        private bool _isVignetteShowing;
        private float _timeUntilNextBeat;
        private float _currentWiden;
        private Tween _fadeTween;
        private Sequence _pulseSequence;

        private void Awake()
        {
            _image = GetComponent<RawImage>();
            _audioSource = GetComponent<AudioSource>();
            _audioSource.playOnAwake = false;

            if (_playerStats == null)
            {
                Debug.LogError("[LowHealthHeartbeat] Player Stats が未設定のため、体力が少ないときの鼓動を出さない。", this);
                enabled = false;
                return;
            }

            // 画面いっぱいに広げ、クリックを邪魔しない
            var rect = (RectTransform)transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            _image.raycastTarget = false;

            RebuildTexture();
            _image.color = WithAlpha(_vignetteColor, 0f);
            ApplyWiden(0f);
        }

        private void OnDestroy()
        {
            if (_texture != null) Destroy(_texture);
        }

        private void OnValidate()
        {
            if (_outerRadius < _innerRadius + 0.05f) _outerRadius = _innerRadius + 0.05f;

            // 再生中に Inspector で変えた形・色をすぐ見えるようにする
            if (!Application.isPlaying || _texture == null) return;
            RebuildTexture();
            if (_isVignetteShowing && (_fadeTween == null || !_fadeTween.IsActive())) _image.color = _vignetteColor;
        }

        private void Update()
        {
            float max = _playerStats.MaxHealth;
            float ratio = max > 0f ? _playerStats.CurrentHealth / max : 1f;
            // 0 は気絶演出に任せる（まぶた・ぼかしの上に赤と鼓動を重ねない）
            bool shouldShow = ratio > 0f && ratio < _healthRatioThreshold;

            if (shouldShow != _isShowing)
            {
                _isShowing = shouldShow;
                // 下回った瞬間に1回目を打つ
                _timeUntilNextBeat = 0f;
            }

            // 縁の赤は設定画面の「瀕死時の演出」でオフにできる（心臓の音は残す）。設定を変えた時点で消える・出る
            bool shouldShowVignette = shouldShow && PresentationSettings.LowHealthVignette;
            if (shouldShowVignette != _isVignetteShowing)
            {
                _isVignetteShowing = shouldShowVignette;
                FadeTo(shouldShowVignette ? _vignetteColor.a : 0f);
            }

            if (!_isShowing) return;

            _timeUntilNextBeat -= Time.deltaTime;
            if (_timeUntilNextBeat > 0f) return;

            Beat();
            _timeUntilNextBeat = Mathf.Lerp(_beatIntervalNearEmpty, _beatIntervalAtThreshold, ratio / _healthRatioThreshold);
        }

        private void Beat()
        {
            if (_heartbeatSound == null || !_heartbeatSound.HasClip)
            {
                UnassignedSoundWarning.WarnOnce(this, _heartbeatSound == null ? null : $"音「{_heartbeatSound.name}」の素材");
            }
            else
            {
                _heartbeatSound.ApplyTo(_audioSource);
                _audioSource.PlayOneShot(_heartbeatSound.PickClip());
            }

            _pulseSequence?.Kill();
            _pulseSequence = DOTween.Sequence()
                .Append(DOTween.To(() => _currentWiden, ApplyWiden, _pulseWiden, _pulseExpandDuration).SetEase(Ease.OutQuad))
                .Append(DOTween.To(() => _currentWiden, ApplyWiden, 0f, _pulseReturnDuration).SetEase(Ease.InOutSine))
                .SetLink(gameObject);
        }

        private void FadeTo(float alpha)
        {
            _fadeTween?.Kill();
            _image.color = WithAlpha(_vignetteColor, _image.color.a);
            _fadeTween = _image.DOFade(alpha, _fadeDuration).SetLink(gameObject);
        }

        /// <summary>絵を縮めて見せ、縁の赤を内側へ広げる（0 で元の範囲）。</summary>
        private void ApplyWiden(float widen)
        {
            _currentWiden = widen;
            _image.uvRect = new Rect(-widen * 0.5f, -widen * 0.5f, 1f + widen, 1f + widen);
        }

        /// <summary>中央が透明で、縁へ向かって不透明になる白い絵を作る。色と薄さは RawImage の色で付ける。</summary>
        private void RebuildTexture()
        {
            if (_texture == null)
            {
                _texture = new Texture2D(TextureSize, TextureSize, TextureFormat.RGBA32, false)
                {
                    name = "LowHealthVignette",
                    wrapMode = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Bilinear,
                };
                _image.texture = _texture;
            }

            var pixels = new Color32[TextureSize * TextureSize];
            for (int y = 0; y < TextureSize; y++)
            {
                for (int x = 0; x < TextureSize; x++)
                {
                    // 画素の中心で測る。中央0、上下左右の端の中点で1
                    float u = (x + 0.5f) / TextureSize * 2f - 1f;
                    float v = (y + 0.5f) / TextureSize * 2f - 1f;
                    float distance = Mathf.Sqrt(u * u + v * v);
                    float alpha = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(_innerRadius, _outerRadius, distance));
                    pixels[y * TextureSize + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(alpha * 255f));
                }
            }
            _texture.SetPixels32(pixels);
            _texture.Apply();
        }

        private static Color WithAlpha(Color color, float alpha)
        {
            color.a = alpha;
            return color;
        }
    }
}
