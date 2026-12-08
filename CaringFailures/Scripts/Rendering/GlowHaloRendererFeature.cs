using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace CaringFailures
{
    /// <summary>
    /// GlowHaloSource に登録された物の周りに、マテリアルの「光の色」でぼけた光を重ねる Renderer Feature。
    ///
    /// URP のブルームは明るい所を拾って足すだけなので、黒い光（周りを暗くする）や、
    /// 黒いメッシュの周りの白い光は作れない。ここでは光らせる物だけをマスクに描いてぼかし、
    /// 画面の色との間を補間して重ねるため、白でも黒でも同じ仕組みで出せる。
    /// 光る物が1つも無いフレームはパスごと省くので、平常時の描画コストは無い。
    /// </summary>
    [DisallowMultipleRendererFeature("Glow Halo")]
    public class GlowHaloRendererFeature : ScriptableRendererFeature
    {
        [Tooltip("GlowHalo.shader（Hidden/Caring Failures/GlowHalo）")]
        [SerializeField] private Shader _haloShader;

        [Tooltip("光の広がり。画面の高さに対する割合（0.03 なら画面の高さの 3%）。画面上の幅なので、遠くの物ほど光が相対的に大きく見える")]
        [SerializeField, Range(0.002f, 0.2f)] private float _radius = 0.03f;

        [Tooltip("光の濃さ。マテリアルの「光の強さ」に掛かる。濃さは 100% に近づくほど伸びが緩やかになり、張り付かない")]
        [SerializeField, Range(0f, 8f)] private float _intensity = 3f;

        [Tooltip("ぼかしを行う解像度の縮小率。2 なら縦横半分。大きいほど軽いが、細い物の光がちらつきやすい")]
        [SerializeField, Range(1, 4)] private int _downsample = 2;

        [Tooltip("重ねる順番。ポストプロセスの前に重ねると、白い光はブルームでさらににじみ、トーンマッピングも掛かる")]
        [SerializeField] private RenderPassEvent _renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing;

        private Material _material;
        private GlowHaloPass _pass;

        public override void Create()
        {
            // 毎フレーム出すと埋もれるため、設定ミスの通知はここで一度だけ行う
            if (_haloShader == null)
            {
                Debug.LogError("[GlowHaloRendererFeature] シェーダーが未設定のため、周りの光が描画されない。", this);
                return;
            }

            _material = CoreUtils.CreateEngineMaterial(_haloShader);
            _pass = new GlowHaloPass(_material) { renderPassEvent = _renderPassEvent };
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            if (_material == null) return;

            // ゲーム画面以外（マテリアルのサムネイルや反射プローブ）へは掛けない
            var cameraType = renderingData.cameraData.cameraType;
            if (cameraType != CameraType.Game && cameraType != CameraType.SceneView) return;

            if (!_pass.CollectVisibleTargets(renderingData.cameraData.camera)) return;

            _pass.Setup(_radius, _intensity, _downsample);
            renderer.EnqueuePass(_pass);
        }

        protected override void Dispose(bool disposing)
        {
            CoreUtils.Destroy(_material);
        }

        private class GlowHaloPass : ScriptableRenderPass
        {
            private const int MaskPass = 0;
            private const int BlurHorizontalPass = 1;
            private const int BlurVerticalPass = 2;
            private const int CompositePass = 3;

            private static readonly int RadiusId = Shader.PropertyToID("_HaloRadius");
            private static readonly int IntensityId = Shader.PropertyToID("_HaloIntensity");
            private static readonly int GlowColorId = Shader.PropertyToID("_HaloGlowColor");
            private static readonly int MaskTextureId = Shader.PropertyToID("_HaloMaskTexture");
            // マスクを自分で描くシェーダー（SaberWing など）に、今はマスクを描いていると知らせるグローバル値
            private static readonly int OwnMaskModeId = Shader.PropertyToID("_GlowHaloMaskPass");

            /// <summary>マスクに描く1回分。色はマテリアルから読んで、描く直前にシェーダーへ渡す。</summary>
            private struct MaskDraw
            {
                public Renderer Renderer;
                public int SubmeshIndex;
                public Vector4 Color;
                /// <summary>マスクを自分で描くマテリアルなら、そのマテリアル。普通のメッシュなら null。</summary>
                public Material OwnMaskMaterial;
                public int OwnMaskPass;
            }

            private class MaskPassData
            {
                public readonly List<MaskDraw> Draws = new List<MaskDraw>();
                public Material Material;
            }

            private class BlitPassData
            {
                public TextureHandle Source;
                public Material Material;
                public int ShaderPass;
            }

            private readonly Material _material;
            private readonly List<MaskDraw> _visibleDraws = new List<MaskDraw>();
            private int _downsample;

            public GlowHaloPass(Material material)
            {
                _material = material;
                requiresIntermediateTexture = true;
            }

            /// <summary>
            /// このカメラのシーンにあり、見えていて強さが 0 より大きい対象を集める。1つも無ければ false を返し、パスごと省かせる。
            /// マスクを自分で描く対象（羽）は、空のマスクへ最初に描く必要があるので先頭に並べる。
            /// </summary>
            public bool CollectVisibleTargets(Camera camera)
            {
                _visibleDraws.Clear();
                bool linear = QualitySettings.activeColorSpace == ColorSpace.Linear;
                int ownMaskCount = 0;
                foreach (var target in GlowHaloSource.Targets)
                {
                    if (!target.Renderer.enabled || !target.Renderer.isVisible) continue;
                    if (!IsInCameraScene(target.Renderer, camera)) continue;

                    var material = target.Material;
                    float strength = material.GetFloat(GlowHaloSource.GlowStrengthId);
                    if (strength <= 0f) continue;

                    // マテリアルの色はガンマ空間で保存されている。シェーダーへ自動変換されないグローバル値で渡すので、ここで直す
                    Color color = material.GetColor(GlowHaloSource.GlowColorId);
                    if (linear) color = color.linear;

                    var draw = new MaskDraw
                    {
                        Renderer = target.Renderer,
                        SubmeshIndex = target.SubmeshIndex,
                        Color = new Vector4(color.r * strength, color.g * strength, color.b * strength, strength),
                        OwnMaskMaterial = target.OwnMaskPass >= 0 ? material : null,
                        OwnMaskPass = target.OwnMaskPass,
                    };
                    if (draw.OwnMaskMaterial != null) _visibleDraws.Insert(ownMaskCount++, draw);
                    else _visibleDraws.Add(draw);
                }
                return _visibleDraws.Count > 0;
            }

            /// <summary>
            /// エディターでは、プレハブの編集画面などの別シーンの物も登録されている。
            /// それを別のカメラ（ゲーム画面やシーンビュー）に描くと、関係ない場所に光が出るため除く。
            /// ビルドには別シーンのカメラが無いので、判定はエディターだけで行う。
            /// </summary>
            private static bool IsInCameraScene(Renderer renderer, Camera camera)
            {
#if UNITY_EDITOR
                var rendererScene = renderer.gameObject.scene;
                // プレハブの編集画面やプレビューのカメラは、自分のシーンだけを描く
                if (camera.scene.IsValid()) return rendererScene == camera.scene;
                return !UnityEditor.SceneManagement.EditorSceneManager.IsPreviewScene(rendererScene);
#else
                return true;
#endif
            }

            public void Setup(float radius, float intensity, int downsample)
            {
                _material.SetFloat(RadiusId, radius);
                _material.SetFloat(IntensityId, intensity);
                _downsample = downsample;
            }

            public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
            {
                var resourceData = frameData.Get<UniversalResourceData>();
                if (!resourceData.activeColorTexture.IsValid() || !resourceData.activeDepthTexture.IsValid()) return;

                // マスクは画面の深度で前後判定するので、画面と同じ大きさで作る。色は HDR の光にも対応させる
                var maskDesc = renderGraph.GetTextureDesc(resourceData.activeColorTexture);
                maskDesc.name = "_GlowHaloMask";
                maskDesc.colorFormat = GraphicsFormat.R16G16B16A16_SFloat;
                maskDesc.depthBufferBits = DepthBits.None;
                maskDesc.clearBuffer = true;
                maskDesc.clearColor = Color.clear;
                TextureHandle mask = renderGraph.CreateTexture(maskDesc);

                using (var builder = renderGraph.AddRasterRenderPass<MaskPassData>("Glow Halo Mask", out var passData))
                {
                    passData.Draws.Clear();
                    passData.Draws.AddRange(_visibleDraws);
                    passData.Material = _material;

                    builder.SetRenderAttachment(mask, 0);
                    builder.SetRenderAttachmentDepth(resourceData.activeDepthTexture, AccessFlags.Read);
                    builder.SetGlobalTextureAfterPass(mask, MaskTextureId);
                    // 対象ごとに色をグローバル値で差し替えるため
                    builder.AllowGlobalStateModification(true);
                    builder.SetRenderFunc((MaskPassData data, RasterGraphContext context) =>
                    {
                        foreach (var draw in data.Draws)
                        {
                            context.cmd.SetGlobalVector(GlowColorId, draw.Color);
                            if (draw.OwnMaskMaterial == null)
                            {
                                context.cmd.DrawRenderer(draw.Renderer, data.Material, draw.SubmeshIndex, MaskPass);
                                continue;
                            }

                            // 自分のシェーダーで、普段の色の代わりに光の色を塗ってもらう。描き終えたら必ず戻す
                            context.cmd.SetGlobalFloat(OwnMaskModeId, 1f);
                            context.cmd.DrawRenderer(draw.Renderer, draw.OwnMaskMaterial, draw.SubmeshIndex, draw.OwnMaskPass);
                            context.cmd.SetGlobalFloat(OwnMaskModeId, 0f);
                        }
                    });
                }

                var blurDesc = maskDesc;
                blurDesc.width = Mathf.Max(1, maskDesc.width / _downsample);
                blurDesc.height = Mathf.Max(1, maskDesc.height / _downsample);
                blurDesc.msaaSamples = MSAASamples.None;
                blurDesc.clearBuffer = false;

                blurDesc.name = "_GlowHaloBlurH";
                TextureHandle blurH = renderGraph.CreateTexture(blurDesc);
                AddBlit(renderGraph, "Glow Halo Blur H", mask, blurH, BlurHorizontalPass);

                blurDesc.name = "_GlowHaloBlurV";
                TextureHandle blurV = renderGraph.CreateTexture(blurDesc);
                AddBlit(renderGraph, "Glow Halo Blur V", blurH, blurV, BlurVerticalPass);

                AddBlit(renderGraph, "Glow Halo Composite", blurV, resourceData.activeColorTexture, CompositePass, MaskTextureId);
            }

            private void AddBlit(RenderGraph renderGraph, string passName, TextureHandle source, TextureHandle destination,
                int shaderPass, int globalTextureId = 0)
            {
                using (var builder = renderGraph.AddRasterRenderPass<BlitPassData>(passName, out var passData))
                {
                    passData.Source = source;
                    passData.Material = _material;
                    passData.ShaderPass = shaderPass;

                    builder.UseTexture(source);
                    if (globalTextureId != 0) builder.UseGlobalTexture(globalTextureId);
                    builder.SetRenderAttachment(destination, 0);
                    builder.SetRenderFunc((BlitPassData data, RasterGraphContext context) =>
                        Blitter.BlitTexture(context.cmd, data.Source, new Vector4(1, 1, 0, 0), data.Material, data.ShaderPass));
                }
            }
        }
    }
}
