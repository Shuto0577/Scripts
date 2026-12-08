using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace CaringFailures
{
    /// <summary>
    /// 描画の品質設定（影の品質・アンチエイリアス・それらをまとめた画質プリセット）の保持と反映。
    ///
    /// 反映先は使用中の URP アセット。再生中にアセットを書き換えるため、Editor ではアセットの値が残らないよう、
    /// 最初に控えた元の値を終了時に戻す。影の「高」は元のアセットの値そのもので、「中」「低」はそこから軽くした値にする。
    /// 音量と同じく好みの設定なので、セーブデータではなく PlayerPrefs に保存する。
    /// 一度も変えていない間は何も反映せず、アセットの値のまま動く。
    /// </summary>
    public static class RenderQualitySettings
    {
        private const string ShadowKey = "Quality.Shadow";
        private const string AntiAliasingKey = "Quality.AntiAliasing";

        /// <summary>影の品質。数値は ShadowLabels の並びと一致させる。</summary>
        private const int ShadowLow = 0;
        private const int ShadowMedium = 1;
        private const int ShadowHigh = 2;

        public static readonly string[] PresetLabels = { "低", "中", "高" };
        public static readonly string[] ShadowLabels = { "低", "中", "高" };
        public static readonly string[] AntiAliasingLabels = { "オフ", "MSAA 2x", "MSAA 4x", "MSAA 8x" };
        public const string CustomPresetLabel = "カスタム";

        /// <summary>URP の msaaSampleCount に渡す値。AntiAliasingLabels と同じ並び（1 = オフ）。</summary>
        private static readonly int[] MsaaSampleCounts = { 1, 2, 4, 8 };

        /// <summary>画質プリセットごとの影の品質とアンチエイリアス（MsaaSampleCounts の番号）。AA は自分で上げる前提で、プリセットではオフにする。</summary>
        private static readonly (int shadow, int antiAliasing)[] Presets =
        {
            (ShadowLow, 0),
            (ShadowMedium, 0),
            (ShadowHigh, 0),
        };

        // 「低」「中」の影は、元のアセットの値に対する割合で決める。元より重くならないよう、解像度・段数は上限を取る。
        private const int LowShadowResolution = 512;
        private const float LowShadowDistanceRatio = 0.35f;
        private const int LowShadowCascades = 1;
        private const int MediumShadowResolution = 1024;
        private const float MediumShadowDistanceRatio = 0.6f;
        private const int MediumShadowCascades = 2;

        /// <summary>URP アセットに書き換えた値の控え。</summary>
        private struct AssetValues
        {
            public int MainLightResolution;
            public int AdditionalLightsResolution;
            public float ShadowDistance;
            public int Cascades;
            public int MsaaSampleCount;
        }

        private static AssetValues _original;
        private static bool _captured;
        private static bool _missingAssetReported;

        /// <summary>品質が変わった。表示中の行がお互いの値を更新するのに使う。</summary>
        public static event Action Changed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            _captured = false;
            _missingAssetReported = false;
            Changed = null;
            Application.quitting -= RestoreOriginal;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void ApplySavedOnStartup()
        {
            if (!PlayerPrefs.HasKey(ShadowKey) && !PlayerPrefs.HasKey(AntiAliasingKey)) return;
            ApplyShadow(ShadowIndex);
            ApplyAntiAliasing(AntiAliasingIndex);
        }

        public static int ShadowIndex => PlayerPrefs.GetInt(ShadowKey, ShadowHigh);

        public static int AntiAliasingIndex
        {
            get
            {
                if (PlayerPrefs.HasKey(AntiAliasingKey)) return PlayerPrefs.GetInt(AntiAliasingKey);
                // 一度も変えていなければ、アセットの値に一番近い物
                return Capture(out var asset) ? Mathf.Max(0, Array.IndexOf(MsaaSampleCounts, _original.MsaaSampleCount)) : 0;
            }
        }

        /// <summary>今の影・AA に当てはまるプリセットの番号。どれにも当てはまらなければ -1（カスタム）。</summary>
        public static int PresetIndex
        {
            get
            {
                for (int i = 0; i < Presets.Length; i++)
                    if (Presets[i].shadow == ShadowIndex && Presets[i].antiAliasing == AntiAliasingIndex) return i;
                return -1;
            }
        }

        public static void SetShadow(int index)
        {
            PlayerPrefs.SetInt(ShadowKey, index);
            ApplyShadow(index);
            Changed?.Invoke();
        }

        public static void SetAntiAliasing(int index)
        {
            PlayerPrefs.SetInt(AntiAliasingKey, index);
            ApplyAntiAliasing(index);
            Changed?.Invoke();
        }

        public static void SetPreset(int index)
        {
            var preset = Presets[Mathf.Clamp(index, 0, Presets.Length - 1)];
            PlayerPrefs.SetInt(ShadowKey, preset.shadow);
            PlayerPrefs.SetInt(AntiAliasingKey, preset.antiAliasing);
            ApplyShadow(preset.shadow);
            ApplyAntiAliasing(preset.antiAliasing);
            Changed?.Invoke();
        }

        /// <summary>変えた設定をファイルへ書き出す。変えるたびに書き出すと重いため、設定画面を閉じるときに呼ぶ。</summary>
        public static void Save() => PlayerPrefs.Save();

        private static void ApplyShadow(int index)
        {
            if (!Capture(out var asset)) return;

            switch (index)
            {
                case ShadowLow:
                    SetShadowValues(asset, LowShadowResolution, LowShadowDistanceRatio, LowShadowCascades);
                    break;
                case ShadowMedium:
                    SetShadowValues(asset, MediumShadowResolution, MediumShadowDistanceRatio, MediumShadowCascades);
                    break;
                default:
                    asset.mainLightShadowmapResolution = _original.MainLightResolution;
                    asset.additionalLightsShadowmapResolution = _original.AdditionalLightsResolution;
                    asset.shadowDistance = _original.ShadowDistance;
                    asset.shadowCascadeCount = _original.Cascades;
                    break;
            }
        }

        private static void SetShadowValues(UniversalRenderPipelineAsset asset, int resolution, float distanceRatio, int cascades)
        {
            asset.mainLightShadowmapResolution = Mathf.Min(_original.MainLightResolution, resolution);
            asset.additionalLightsShadowmapResolution = Mathf.Min(_original.AdditionalLightsResolution, resolution);
            asset.shadowDistance = _original.ShadowDistance * distanceRatio;
            asset.shadowCascadeCount = Mathf.Min(_original.Cascades, cascades);
        }

        private static void ApplyAntiAliasing(int index)
        {
            if (!Capture(out var asset)) return;
            asset.msaaSampleCount = MsaaSampleCounts[Mathf.Clamp(index, 0, MsaaSampleCounts.Length - 1)];
        }

        /// <summary>使用中の URP アセットを返し、初回だけ元の値を控える。URP を使っていなければ false。</summary>
        private static bool Capture(out UniversalRenderPipelineAsset asset)
        {
            asset = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (asset == null)
            {
                if (!_missingAssetReported)
                {
                    _missingAssetReported = true;
                    Debug.LogError("[画質設定] 使用中のレンダーパイプラインが URP アセットではないため、影・AA の設定を反映できない。");
                }
                return false;
            }
            if (_captured) return true;

            _original = new AssetValues
            {
                MainLightResolution = asset.mainLightShadowmapResolution,
                AdditionalLightsResolution = asset.additionalLightsShadowmapResolution,
                ShadowDistance = asset.shadowDistance,
                Cascades = asset.shadowCascadeCount,
                MsaaSampleCount = asset.msaaSampleCount,
            };
            _captured = true;
            Application.quitting += RestoreOriginal;
            return true;
        }

        private static void RestoreOriginal()
        {
            if (!_captured || !(GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset asset)) return;

            asset.mainLightShadowmapResolution = _original.MainLightResolution;
            asset.additionalLightsShadowmapResolution = _original.AdditionalLightsResolution;
            asset.shadowDistance = _original.ShadowDistance;
            asset.shadowCascadeCount = _original.Cascades;
            asset.msaaSampleCount = _original.MsaaSampleCount;
        }
    }
}
