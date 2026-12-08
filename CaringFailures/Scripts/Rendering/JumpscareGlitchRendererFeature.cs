using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;
using UnityEngine.Rendering.Universal;

namespace CaringFailures
{
    /// <summary>
    /// JumpscareGlitchVolume の値に従って、カメラの絵に砂嵐・グリッチを掛ける Renderer Feature。
    ///
    /// URP 標準の Full Screen Pass Renderer Feature でも同じ描画はできるが、
    /// それだと Volume の値を見られず、演出していない間もフルスクリーンのブリットが毎フレーム走る。
    /// ここでは Volume の Intensity が 0 のときパスごと省くため、平常時の描画コストが無い。
    /// </summary>
    [DisallowMultipleRendererFeature("Jumpscare Glitch")]
    public class JumpscareGlitchRendererFeature : ScriptableRendererFeature
    {
        [Tooltip("JumpscareGlitch.shadergraph から作ったマテリアル")]
        [SerializeField] private Material _glitchMaterial;

        [Tooltip("描画する順番。既定のポストプロセス後に掛けたいので AfterRenderingPostProcessing")]
        [SerializeField] private RenderPassEvent _renderPassEvent = RenderPassEvent.AfterRenderingPostProcessing;

        private JumpscareGlitchPass _pass;

        public override void Create()
        {
            // 毎フレーム出すと埋もれるため、設定ミスの通知はここで一度だけ行う
            if (_glitchMaterial == null)
                Debug.LogError("[JumpscareGlitchRendererFeature] マテリアルが未設定のため、ジャンプスケアのグリッチが描画されない。", this);

            _pass = new JumpscareGlitchPass(_glitchMaterial) { renderPassEvent = _renderPassEvent };
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            if (_glitchMaterial == null) return;

            // ゲーム画面以外（マテリアルのサムネイルや反射プローブ）へは掛けない
            var cameraType = renderingData.cameraData.cameraType;
            if (cameraType != CameraType.Game && cameraType != CameraType.SceneView) return;

            var volume = VolumeManager.instance.stack.GetComponent<JumpscareGlitchVolume>();
            if (volume == null || !volume.IsActive()) return;

            _pass.Setup(volume);
            renderer.EnqueuePass(_pass);
        }

        private class JumpscareGlitchPass : ScriptableRenderPass
        {
            private static readonly int IntensityId = Shader.PropertyToID("_Intensity");
            private static readonly int StaticAmountId = Shader.PropertyToID("_StaticAmount");
            private static readonly int RgbSplitId = Shader.PropertyToID("_RgbSplit");
            private static readonly int LineJitterId = Shader.PropertyToID("_LineJitter");
            private static readonly int BlockGlitchId = Shader.PropertyToID("_BlockGlitch");
            private static readonly int ScanLineId = Shader.PropertyToID("_ScanLine");

            private readonly Material _material;

            /// <summary>
            /// Volume の値の受け渡しに使う。マテリアルへ直接書くとアセットそのものが書き換わり、
            /// 再生を止めても最後の強さが残ってしまうため、描画時だけの上書きにしている。
            /// </summary>
            private readonly MaterialPropertyBlock _propertyBlock = new MaterialPropertyBlock();

            public JumpscareGlitchPass(Material material)
            {
                _material = material;
                requiresIntermediateTexture = true;
            }

            /// <summary>Volume の値を、この描画だけに効く上書きとして書き込みます。</summary>
            public void Setup(JumpscareGlitchVolume volume)
            {
                _propertyBlock.SetFloat(IntensityId, volume.Intensity.value);
                _propertyBlock.SetFloat(StaticAmountId, volume.StaticAmount.value);
                _propertyBlock.SetFloat(RgbSplitId, volume.RgbSplit.value);
                _propertyBlock.SetFloat(LineJitterId, volume.LineJitter.value);
                _propertyBlock.SetFloat(BlockGlitchId, volume.BlockGlitch.value);
                _propertyBlock.SetFloat(ScanLineId, volume.ScanLine.value);
            }

            public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
            {
                var resourceData = frameData.Get<UniversalResourceData>();
                if (!resourceData.activeColorTexture.IsValid()) return;

                // 同じテクスチャを読みながら書くことはできないため、一度コピーしてから掛け直す。
                // URP 標準の Full Screen Pass Renderer Feature と同じ手順。
                var copyDesc = renderGraph.GetTextureDesc(resourceData.activeColorTexture);
                copyDesc.name = "_JumpscareGlitchSource";
                copyDesc.clearBuffer = false;

                TextureHandle source = renderGraph.CreateTexture(copyDesc);
                renderGraph.AddBlitPass(resourceData.activeColorTexture, source, Vector2.one, Vector2.zero,
                    passName: "Jumpscare Glitch Copy Color");

                var blitParameters = new RenderGraphUtils.BlitMaterialParameters(
                    source, resourceData.activeColorTexture, _material, shaderPass: 0, mpb: _propertyBlock);
                renderGraph.AddBlitPass(blitParameters, passName: "Jumpscare Glitch");
            }
        }
    }
}
