using UnityEngine;
using UnityEngine.UI;

namespace CaringFailures
{
    /// <summary>
    /// スライダー1本を、視点の感度（LookSensitivitySettings）につなぐ。音量の VolumeSlider と対になる。
    /// </summary>
    [RequireComponent(typeof(Slider))]
    public class LookSensitivitySlider : MonoBehaviour
    {
        private Slider _slider;

        private void Awake()
        {
            _slider = GetComponent<Slider>();
            _slider.minValue = LookSensitivitySettings.Min;
            _slider.maxValue = LookSensitivitySettings.Max;
            _slider.wholeNumbers = false;
            _slider.onValueChanged.AddListener(LookSensitivitySettings.Set);
        }

        private void OnEnable()
        {
            // 画面を開くたびに、保存されている値を表示し直す
            _slider.SetValueWithoutNotify(LookSensitivitySettings.Multiplier);
        }

        private void OnDisable()
        {
            LookSensitivitySettings.Save();
        }
    }
}
