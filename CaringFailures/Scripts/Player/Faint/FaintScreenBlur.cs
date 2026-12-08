using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace CaringFailures
{
    /// <summary>
    /// 体力0で気を失う演出の、視界がぼやけていく絵。ぼかし（Depth Of Field）・周辺の暗さ（Vignette）・色の抜け（Saturation）を重ねる。
    ///
    /// シーンの Volume やプロファイルのアセットを書き換えないよう、演出の開始時に専用の Global Volume を最優先で作る。
    /// 上書きするのは上の3つの値だけなので、それ以外（Bloom・ジャンプスケアの赤み等）はシーンの Volume の値がそのまま効く。
    ///
    /// ぼかしは Gaussian 方式。手前（距離0）から「ぼけきる距離」までで段々ぼけ、それより遠い物は最大までぼける。
    /// ぼやけ具合が上がるほど「ぼけきる距離」を手前へ寄せ、遠くからぼやけて手元まで見えなくなっていくようにする。
    /// 絵は「ぼやけ具合（0〜1）」だけから決まる（Apply）。
    /// </summary>
    public class FaintScreenBlur : MonoBehaviour
    {
        /// <summary>シーンのどの Volume よりも優先させる</summary>
        private const float VolumePriority = 1000f;

        [Header("ぼかし")]
        [Tooltip("ぼやけ始め（ぼやけ具合0）の「ぼけきる距離」（m）。遠いほど最初はほとんどぼけない")]
        [SerializeField, Min(0.01f)] private float _blurDistanceAtStart = 30f;

        [Tooltip("ぼやけきった（ぼやけ具合1）ときの「ぼけきる距離」（m）。これより遠い物は最大までぼける")]
        [SerializeField, Min(0.01f)] private float _blurDistanceAtFull = 0.3f;

        [Tooltip("ぼかしの最大の強さ（URP の Max Radius。0.5〜1.5）")]
        [SerializeField, Range(0.5f, 1.5f)] private float _maxBlurRadius = 1.5f;

        [Header("周辺の暗さ・色")]
        [Tooltip("ぼやけきったときの画面周辺の暗さ（Vignette の Intensity）")]
        [SerializeField, Range(0f, 1f)] private float _vignetteAtFull = 0.45f;

        [Tooltip("周辺の暗さのぼかし具合（Vignette の Smoothness）")]
        [SerializeField, Range(0.01f, 1f)] private float _vignetteSmoothness = 0.6f;

        [Tooltip("ぼやけきったときに色を抜く量（Saturation をこれだけ下げる。100で白黒）")]
        [SerializeField, Range(0f, 100f)] private float _desaturationAtFull = 60f;

        private Volume _volume;
        private VolumeProfile _profile;
        private DepthOfField _depthOfField;
        private Vignette _vignette;
        private ColorAdjustments _colorAdjustments;

        private void OnDestroy() => End();

        /// <summary>演出用の Volume を作る（ぼやけ具合0の状態）。</summary>
        public void Begin()
        {
            End();

            _profile = ScriptableObject.CreateInstance<VolumeProfile>();

            _depthOfField = _profile.Add<DepthOfField>();
            _depthOfField.mode.Override(DepthOfFieldMode.Gaussian);
            _depthOfField.gaussianStart.Override(0f);
            _depthOfField.gaussianEnd.Override(_blurDistanceAtStart);
            _depthOfField.gaussianMaxRadius.Override(_maxBlurRadius);
            _depthOfField.highQualitySampling.Override(true);

            _vignette = _profile.Add<Vignette>();
            _vignette.intensity.Override(0f);
            _vignette.smoothness.Override(_vignetteSmoothness);

            _colorAdjustments = _profile.Add<ColorAdjustments>();
            _colorAdjustments.saturation.Override(0f);

            var volumeObject = new GameObject("FaintVolume");
            _volume = volumeObject.AddComponent<Volume>();
            _volume.isGlobal = true;
            _volume.priority = VolumePriority;
            _volume.sharedProfile = _profile;

            Apply(0f);
        }

        /// <summary>ぼやけ具合（0＝素の画面、1＝ぼやけきった）から、その時の値を決める。</summary>
        public void Apply(float blur)
        {
            if (_volume == null) return;

            blur = Mathf.Clamp01(blur);

            // ぼやけ具合0では DoF を切る。遠くの物がわずかにぼける絵が、倒れた瞬間から出ないように
            _depthOfField.active = blur > 0f;
            // 距離は比で縮めた方が、遠くから手前へ一定の速さでぼやけが迫って見える
            _depthOfField.gaussianEnd.value = Mathf.Exp(Mathf.Lerp(
                Mathf.Log(_blurDistanceAtStart), Mathf.Log(_blurDistanceAtFull), blur));
            _depthOfField.gaussianMaxRadius.value = _maxBlurRadius;

            _vignette.intensity.value = _vignetteAtFull * blur;
            _vignette.smoothness.value = _vignetteSmoothness;
            _colorAdjustments.saturation.value = -_desaturationAtFull * blur;
        }

        /// <summary>演出用の Volume を消し、素の画面へ戻す。</summary>
        public void End()
        {
            if (_volume != null) Destroy(_volume.gameObject);
            if (_profile != null) Destroy(_profile);
            _volume = null;
            _profile = null;
        }
    }
}
