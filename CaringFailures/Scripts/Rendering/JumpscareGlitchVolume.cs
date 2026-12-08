using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace CaringFailures
{
    /// <summary>
    /// ジャンプスケア演出の砂嵐・グリッチを制御する Volume Override。
    /// 値の変化は JumpscareGlitchRendererFeature が毎フレーム読み取り、
    /// JumpscareGlitch.shadergraph のマテリアルへ渡す。
    ///
    /// Intensity を 0 にしておけばパス自体が走らないため、演出していない間の描画コストは無い。
    /// 演出中の増減は JumpscareCameraEffect が Volume の weight を動かして行う。
    /// </summary>
    [Serializable]
    [VolumeComponentMenu("Caring Failures/Jumpscare Glitch")]
    [SupportedOnRenderPipeline(typeof(UniversalRenderPipelineAsset))]
    public class JumpscareGlitchVolume : VolumeComponent, IPostProcessComponent
    {
        [Tooltip("エフェクト全体の強さ。0のときは描画自体を行わない")]
        public ClampedFloatParameter Intensity = new ClampedFloatParameter(0f, 0f, 1f);

        [Tooltip("砂嵐（ピクセル単位のノイズ）の量")]
        public ClampedFloatParameter StaticAmount = new ClampedFloatParameter(0.35f, 0f, 1f);

        [Tooltip("RGBずれ（色収差）の幅。画面幅に対する割合")]
        public ClampedFloatParameter RgbSplit = new ClampedFloatParameter(0.006f, 0f, 0.05f);

        [Tooltip("走査線単位の横ズレの幅。画面幅に対する割合")]
        public ClampedFloatParameter LineJitter = new ClampedFloatParameter(0.05f, 0f, 0.3f);

        [Tooltip("横ズレを起こす走査線の割合。0で誰もずれず、1で全帯がずれる")]
        public ClampedFloatParameter BlockGlitch = new ClampedFloatParameter(0.4f, 0f, 1f);

        [Tooltip("走査線による暗い縞の濃さ")]
        public ClampedFloatParameter ScanLine = new ClampedFloatParameter(0.25f, 0f, 1f);

        public bool IsActive() => Intensity.value > 0f;
    }
}
