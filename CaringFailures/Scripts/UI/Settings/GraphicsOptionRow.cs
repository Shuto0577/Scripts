using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// 選択肢の行（SettingsOptionRow）を、グラフィック設定の1項目につなぐ。音量の VolumeSlider と対になる。
    /// 値の保持と反映は DisplaySettings / RenderQualitySettings が行う。
    /// </summary>
    [RequireComponent(typeof(SettingsOptionRow))]
    public class GraphicsOptionRow : MonoBehaviour
    {
        public enum Option
        {
            ScreenMode,
            Resolution,
            VSync,
            FrameRateCap,
            QualityPreset,
            Shadow,
            AntiAliasing,
        }

        [Tooltip("この行で変える項目")]
        [SerializeField] private Option _option;

        private SettingsOptionRow _row;

        private void Awake()
        {
            _row = GetComponent<SettingsOptionRow>();
            _row.IndexChanged += OnIndexChanged;
        }

        private void OnEnable()
        {
            // 画面を開くたびに、保存されている値を表示し直す
            Refresh();
            RenderQualitySettings.Changed += Refresh;
        }

        private void OnDisable()
        {
            RenderQualitySettings.Changed -= Refresh;
            // 設定画面を閉じたときにまとめて書き出す
            DisplaySettings.Save();
            RenderQualitySettings.Save();
        }

        private void OnDestroy() => _row.IndexChanged -= OnIndexChanged;

        /// <summary>画質プリセットを選ぶと影・AA の表示も、影・AA を変えるとプリセットの表示も変わるため、品質が変わるたびに呼ぶ。</summary>
        private void Refresh()
        {
            switch (_option)
            {
                case Option.ScreenMode:
                    _row.SetOptions(DisplaySettings.ScreenModeLabels, DisplaySettings.ScreenModeIndex);
                    break;
                case Option.Resolution:
                    _row.SetOptions(DisplaySettings.ResolutionLabels, DisplaySettings.ResolutionIndex);
                    break;
                case Option.VSync:
                    _row.SetOptions(DisplaySettings.VSyncLabels, DisplaySettings.VSyncIndex);
                    break;
                case Option.FrameRateCap:
                    _row.SetOptions(DisplaySettings.FrameRateCapLabels, DisplaySettings.FrameRateCapIndex);
                    break;
                case Option.QualityPreset:
                    _row.SetOptions(RenderQualitySettings.PresetLabels, RenderQualitySettings.PresetIndex, RenderQualitySettings.CustomPresetLabel);
                    break;
                case Option.Shadow:
                    _row.SetOptions(RenderQualitySettings.ShadowLabels, RenderQualitySettings.ShadowIndex);
                    break;
                case Option.AntiAliasing:
                    _row.SetOptions(RenderQualitySettings.AntiAliasingLabels, RenderQualitySettings.AntiAliasingIndex);
                    break;
            }
        }

        private void OnIndexChanged(int index)
        {
            switch (_option)
            {
                case Option.ScreenMode:
                    DisplaySettings.SetScreenMode(index);
                    break;
                case Option.Resolution:
                    DisplaySettings.SetResolution(index);
                    break;
                case Option.VSync:
                    DisplaySettings.SetVSync(index);
                    break;
                case Option.FrameRateCap:
                    DisplaySettings.SetFrameRateCap(index);
                    break;
                case Option.QualityPreset:
                    RenderQualitySettings.SetPreset(index);
                    break;
                case Option.Shadow:
                    RenderQualitySettings.SetShadow(index);
                    break;
                case Option.AntiAliasing:
                    RenderQualitySettings.SetAntiAliasing(index);
                    break;
            }
        }
    }
}
