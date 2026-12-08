using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// 選択肢の行（SettingsOptionRow）を、演出のオン・オフ（PresentationSettings）の1項目につなぐ。GraphicsOptionRow と対になる。
    /// </summary>
    [RequireComponent(typeof(SettingsOptionRow))]
    public class PresentationOptionRow : MonoBehaviour
    {
        public enum Option
        {
            DamageThirdPerson,
            LowHealthVignette,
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
            bool enabled = _option == Option.DamageThirdPerson ? PresentationSettings.DamageThirdPerson : PresentationSettings.LowHealthVignette;
            _row.SetOptions(PresentationSettings.OnOffLabels, enabled ? 1 : 0);
        }

        // 設定画面を閉じたときにまとめて書き出す
        private void OnDisable() => PresentationSettings.Save();

        private void OnDestroy() => _row.IndexChanged -= OnIndexChanged;

        private void OnIndexChanged(int index)
        {
            bool enabled = index == 1;
            if (_option == Option.DamageThirdPerson) PresentationSettings.SetDamageThirdPerson(enabled);
            else PresentationSettings.SetLowHealthVignette(enabled);
        }
    }
}
