using UnityEngine;
using UnityEngine.UI;

namespace CaringFailures
{
    /// <summary>
    /// スライダー1本を、指定した音量（全体・BGM・環境音・効果音・UI）につなぐ。
    /// 設定画面の各スライダーに付ける。値の保持とミキサーへの反映は AudioVolumeSettings が行う。
    /// </summary>
    [RequireComponent(typeof(Slider))]
    public class VolumeSlider : MonoBehaviour
    {
        [Tooltip("このスライダーで変える音量")]
        [SerializeField] private VolumeChannel _channel;

        private Slider _slider;

        private void Awake()
        {
            _slider = GetComponent<Slider>();
            _slider.minValue = 0f;
            _slider.maxValue = 1f;
            _slider.wholeNumbers = false;
            _slider.onValueChanged.AddListener(OnValueChanged);
        }

        private void OnEnable()
        {
            // 画面を開くたびに、保存されている値を表示し直す（反映済みの値なので通知はしない）
            _slider.SetValueWithoutNotify(AudioVolumeSettings.Get(_channel));
        }

        private void OnDisable()
        {
            // 設定画面を閉じたときにまとめて書き出す
            AudioVolumeSettings.Save();
        }

        private void OnValueChanged(float value) => AudioVolumeSettings.Set(_channel, value);
    }
}
