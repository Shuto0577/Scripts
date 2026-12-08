using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace CaringFailures
{
    /// <summary>
    /// 子の Renderer のうち、GlowHaloUnlit のマテリアル（光の色 _GlowColor を持つもの）を、
    /// GlowHaloRendererFeature の「周りの光」の対象として登録する。アイテムの一番上に1つ付ければよい。
    ///
    /// 光の色と強さはマテリアルから毎フレーム読むので、マテリアルの値を変えればそのまま光も変わる。
    /// 登録はサブメッシュ単位。ビームとリングのように1つの Renderer の中で光の色が違っても分けて扱える。
    /// 再生していないシーンビューでも光を確かめられるよう、エディター上でも登録する。
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    public class GlowHaloSource : MonoBehaviour
    {
        /// <summary>光らせる対象1つ分。Renderer と、その中のサブメッシュ番号。</summary>
        public readonly struct Target
        {
            public readonly Renderer Renderer;
            public readonly int SubmeshIndex;

            /// <summary>
            /// マスクを自分のシェーダーで描くマテリアルなら、そのパス番号。普通のメッシュなら -1。
            /// 羽のように形をマスク画像で抜いたり、頂点を動かしたりするシェーダーは、
            /// メッシュをそのまま塗る標準のマスクでは形が合わないため、自分で描く。
            /// </summary>
            public readonly int OwnMaskPass;

            public Target(Renderer renderer, int submeshIndex, int ownMaskPass)
            {
                Renderer = renderer;
                SubmeshIndex = submeshIndex;
                OwnMaskPass = ownMaskPass;
            }

            public Material Material => Renderer.sharedMaterials[SubmeshIndex];
        }

        public static readonly int GlowColorId = Shader.PropertyToID("_GlowColor");
        public static readonly int GlowStrengthId = Shader.PropertyToID("_GlowStrength");

        /// <summary>
        /// メッシュをそのまま塗ればよい標準のシェーダー。これ以外で光の色を持つシェーダー（SaberWing など）は、
        /// 形を抜いたり頂点を動かしたりしているので、マスクを自分で描く。
        /// </summary>
        private const string StandardShaderName = "Shader Graphs/GlowHaloUnlit";

        private static readonly List<Target> ActiveTargets = new List<Target>();

        /// <summary>今シーンにある、光らせる対象すべて。</summary>
        public static IReadOnlyList<Target> Targets => ActiveTargets;

        private readonly List<Target> _ownTargets = new List<Target>();

        private void OnEnable()
        {
            CollectTargets();
            ActiveTargets.AddRange(_ownTargets);
        }

        private void OnDisable()
        {
            foreach (var target in _ownTargets) ActiveTargets.Remove(target);
        }

        private void CollectTargets()
        {
            _ownTargets.Clear();
            foreach (var renderer in GetComponentsInChildren<Renderer>(true))
            {
                var materials = renderer.sharedMaterials;
                for (int i = 0; i < materials.Length; i++)
                {
                    var material = materials[i];
                    if (material == null || !material.HasProperty(GlowColorId)) continue;

                    bool drawsOwnMask = material.shader.name != StandardShaderName;
                    int ownMaskPass = drawsOwnMask ? FindForwardPass(material.shader) : -1;
                    if (drawsOwnMask && ownMaskPass < 0)
                    {
                        Debug.LogError($"[GlowHaloSource] {material.name} のシェーダーに描画パスが見つからないため、周りの光から外す。", this);
                        continue;
                    }
                    _ownTargets.Add(new Target(renderer, i, ownMaskPass));
                }
            }

            if (_ownTargets.Count == 0)
                Debug.LogError($"[GlowHaloSource] {name} の子に GlowHaloUnlit のマテリアルが無いため、周りの光が出ない。", this);
        }

        /// <summary>
        /// シェーダーグラフが作る、画面へ色を描くパスの番号を探す。
        /// Unlit の半透明は LightMode タグ無し（URP では SRPDefaultUnlit 扱い）、Lit などは UniversalForward(Only) になる。
        /// </summary>
        private static int FindForwardPass(Shader shader)
        {
            // ShaderTagId は MonoBehaviour の static 初期化では作れない（Unity が例外を出す）ため、ここで作る
            var lightModeTag = new ShaderTagId("LightMode");
            for (int pass = 0; pass < shader.passCount; pass++)
            {
                string lightMode = shader.FindPassTagValue(pass, lightModeTag).name;
                if (string.IsNullOrEmpty(lightMode) || lightMode == "SRPDefaultUnlit" ||
                    lightMode == "UniversalForwardOnly" || lightMode == "UniversalForward")
                    return pass;
            }
            return -1;
        }
    }
}
