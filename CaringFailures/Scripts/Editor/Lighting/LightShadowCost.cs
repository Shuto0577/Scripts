using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace CaringFailures.EditorTools
{
    /// <summary>
    /// 追加ライトの影が、URP のシャドウアトラス上で占める面積の見積もり。
    /// 値は、このプロジェクトの URP パッケージのソース（ShadowUtils / UniversalRenderPipelineAsset）に合わせてある。
    /// </summary>
    public static class LightShadowCost
    {
        /// <summary>ライト1灯が使う影の枚数。URP の ShadowUtils.GetPunctualLightShadowSlicesCount と同じ値。</summary>
        public static int GetSliceCount(LightType type)
        {
            switch (type)
            {
                case LightType.Spot: return 1;
                case LightType.Point: return 6; // 全方向を6面のキューブで描くため
                default: return 0;
            }
        }

        /// <summary>
        /// 解像度段階（Low/Medium/High）から、影1枚あたりの解像度を返す。
        /// URP の GetAdditionalLightsShadowResolution は internal のため同じ対応をここで持つ
        /// （Custom の -1 は URP 側で Low 扱いになる）。
        /// </summary>
        public static int GetTierResolution(UniversalRenderPipelineAsset asset, int tier)
        {
            if (tier <= UniversalAdditionalLightData.AdditionalLightsShadowResolutionTierLow)
                return asset.additionalLightsShadowResolutionTierLow;
            if (tier == UniversalAdditionalLightData.AdditionalLightsShadowResolutionTierMedium)
                return asset.additionalLightsShadowResolutionTierMedium;
            return asset.additionalLightsShadowResolutionTierHigh;
        }

        /// <summary>影なし、または追加ライトでない場合は 0。</summary>
        public static long GetAtlasCost(UniversalRenderPipelineAsset asset, Light light)
        {
            if (light.shadows == LightShadows.None) return 0;

            int sliceCount = GetSliceCount(light.type);
            long resolution = GetTierResolution(asset, GetTier(light));
            return sliceCount * resolution * resolution;
        }

        /// <summary>カメラに映るライトの影がアトラスをどれだけ使うかの見積もり。</summary>
        public struct Usage
        {
            public int LightCount;
            public int SliceCount;
            public long Texels;
        }

        /// <summary>
        /// カメラの視錐台に照らす範囲が入っている、点灯中で影ありのライトだけを数える。
        /// URP も視錐台に入ったライトだけを影の対象にするため、シーン全体の合計より実際に近い。
        /// ただし URP の判定そのものではなく、ライトの届く範囲を箱で近似した見積もり。
        /// </summary>
        public static Usage EstimateVisibleUsage(UniversalRenderPipelineAsset asset, IReadOnlyList<Light> lights, Camera camera)
        {
            var usage = new Usage();
            Plane[] planes = GeometryUtility.CalculateFrustumPlanes(camera);

            foreach (Light light in lights)
            {
                if (light == null || !light.isActiveAndEnabled || light.shadows == LightShadows.None) continue;

                int sliceCount = GetSliceCount(light.type);
                if (sliceCount == 0) continue;

                var reach = new Bounds(light.transform.position, Vector3.one * light.range * 2f);
                if (!GeometryUtility.TestPlanesAABB(planes, reach)) continue;

                usage.LightCount++;
                usage.SliceCount += sliceCount;
                usage.Texels += GetAtlasCost(asset, light);
            }

            return usage;
        }

        /// <summary>
        /// アトラスに収めるために URP が影の解像度を何分の1にするか。1なら縮小なし。
        /// URP の AdditionalLightsShadowAtlasLayout.EstimateScaleFactorNeededToFitAllShadowsInAtlas と同じ計算。
        /// </summary>
        public static int EstimateScaleFactor(long requestedTexels, int atlasResolution)
        {
            long atlasTexels = (long)atlasResolution * atlasResolution;
            int factor = 1;
            while (requestedTexels > atlasTexels * factor * factor) factor *= 2;
            return factor;
        }

        /// <summary>
        /// ライトの影の解像度段階を返す。
        /// GetUniversalAdditionalLightData は無ければ追加してしまうため、読むだけの用途では使わない。
        /// </summary>
        public static int GetTier(Light light) =>
            light.TryGetComponent(out UniversalAdditionalLightData lightData)
                ? lightData.additionalLightsShadowResolutionTier
                : UniversalAdditionalLightData.AdditionalLightsShadowDefaultResolutionTier;
    }
}
