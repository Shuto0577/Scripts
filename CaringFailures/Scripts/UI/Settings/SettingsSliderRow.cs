using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CaringFailures
{
    /// <summary>
    /// 設定画面のスライダー1行の見た目（項目名・今の値の表示と、選ばれている行の強調）。
    /// 値の保存先へのつなぎ込みは、同じオブジェクトの VolumeSlider / LookSensitivitySlider が行う。
    ///
    /// 上下キーで行を移り、左右キーで値を変える（左右に隣のボタンを設定しないこと。設定すると値が変わらず移動してしまう）。
    /// メニューのボタンと同じく、マウスを乗せた行を選択状態にする。
    /// </summary>
    [RequireComponent(typeof(Slider))]
    public class SettingsSliderRow : MonoBehaviour, ISelectHandler, IDeselectHandler, IPointerEnterHandler, ISelectionVisual
    {
        [SerializeField] private TextMeshProUGUI _label;
        [SerializeField] private TextMeshProUGUI _valueText;

        [Tooltip("値の表示の書式。{0} にスライダーの値が入る（音量は「{0:0%}」→ 80%、感度は「x{0:0.0}」→ x1.0）")]
        [SerializeField] private string _valueFormat = "{0:0%}";

        [Tooltip("選ばれていないときの文字色")]
        [SerializeField] private Color _normalColor = new Color(0.78f, 0.78f, 0.78f, 1f);
        [Tooltip("選ばれているときの文字色")]
        [SerializeField] private Color _highlightColor = new Color(1f, 0.92f, 0.3f, 1f);

        private Slider _slider;
        private float _shownValue = float.NaN;

        private void Awake()
        {
            _slider = GetComponent<Slider>();
            SetHighlighted(false);
        }

        /// <summary>
        /// 値の表示は毎フレーム見比べて書き換える。
        /// 開いたときの値の読み込み（VolumeSlider 等の OnEnable）は通知を出さないため、変更の通知だけでは表示が古いまま残る。
        /// </summary>
        private void Update()
        {
            if (_valueText == null || Mathf.Approximately(_shownValue, _slider.value)) return;

            _shownValue = _slider.value;
            _valueText.text = string.Format(_valueFormat, _shownValue);
        }

        public void OnSelect(BaseEventData eventData)
        {
            SetHighlighted(true);
            // キーで行を移ったときだけ鳴らす（開いた直後の自動選択では鳴らさない。UIButtonSound と同じ）
            if (eventData is AxisEventData) UISounds.PlaySelect(this);
        }

        public void OnDeselect(BaseEventData eventData) => SetHighlighted(false);

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (EventSystem.current == null || EventSystem.current.currentSelectedGameObject == gameObject) return;
            // 薄く出しているだけの詳細（グループを決定する前）は、マウスを乗せても選ばせない
            if (!_slider.IsInteractable()) return;
            EventSystem.current.SetSelectedGameObject(gameObject);
            UISounds.PlaySelect(this);
        }

        private void SetHighlighted(bool highlighted)
        {
            Color color = highlighted ? _highlightColor : _normalColor;
            if (_label != null) _label.color = color;
            if (_valueText != null) _valueText.color = color;
        }
    }
}
