using System;
using System.Collections.Generic;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CaringFailures
{
    /// <summary>
    /// 設定画面の「項目名　＜ 値 ＞」の1行。決められた選択肢を順に切り替える（画面モード・画質など）。
    /// 値の保存先へのつなぎ込みは、同じオブジェクトの GraphicsOptionRow が行う。
    ///
    /// 上下キーで行を移り、左右キーで選択肢を切り替える（左右キーはこの行が受け取るため、左右の移動先は設定しない）。
    /// 決定キー・マウスのクリックでも切り替わる（クリックは、行の左半分で前へ、右半分で次へ）。端まで行くと反対側へ回る。
    /// スライダーの行（SettingsSliderRow）と同じく、マウスを乗せた行を選択状態にする。
    /// </summary>
    public class SettingsOptionRow : Selectable, ISubmitHandler, IPointerClickHandler, ISelectionVisual
    {
        [SerializeField] private TextMeshProUGUI _label;
        [SerializeField] private TextMeshProUGUI _valueText;

        [Tooltip("選ばれていないときの文字色")]
        [SerializeField] private Color _normalColor = new Color(0.78f, 0.78f, 0.78f, 1f);
        [Tooltip("選ばれているときの文字色")]
        [SerializeField] private Color _highlightColor = new Color(1f, 0.92f, 0.3f, 1f);

        [Tooltip("切り替えたときに値の文字を弾ませる強さ")]
        [SerializeField] private float _punchScale = 0.12f;
        [SerializeField] private float _punchDuration = 0.2f;

        private IReadOnlyList<string> _options = Array.Empty<string>();
        private int _index;
        private string _customLabel;

        /// <summary>利用者が選択肢を切り替えたときの、新しい番号。SetOptions では出ない。</summary>
        public event Action<int> IndexChanged;

        protected override void Awake()
        {
            base.Awake();
            SetHighlighted(false);
        }

        /// <summary>
        /// 選択肢と今の番号を設定する（通知は出さない）。
        /// index が -1 のときは customLabel を出す（どの選択肢にも当てはまらない状態。画質プリセットの「カスタム」など）。
        /// </summary>
        public void SetOptions(IReadOnlyList<string> options, int index, string customLabel = null)
        {
            _options = options;
            _index = index;
            _customLabel = customLabel;
            Refresh();
        }

        public override void OnMove(AxisEventData eventData)
        {
            switch (eventData.moveDir)
            {
                case MoveDirection.Left:
                    Step(-1);
                    eventData.Use();
                    break;
                case MoveDirection.Right:
                    Step(1);
                    eventData.Use();
                    break;
                default:
                    base.OnMove(eventData);
                    break;
            }
        }

        public void OnSubmit(BaseEventData eventData) => Step(1);

        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left || !IsInteractable()) return;

            RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)transform, eventData.position,
                eventData.pressEventCamera, out Vector2 local);
            Step(local.x < 0f ? -1 : 1);
        }

        public override void OnSelect(BaseEventData eventData)
        {
            base.OnSelect(eventData);
            SetHighlighted(true);
            // キーで行を移ったときだけ鳴らす（開いた直後の自動選択では鳴らさない。UIButtonSound と同じ）
            if (eventData is AxisEventData) UISounds.PlaySelect(this);
        }

        public override void OnDeselect(BaseEventData eventData)
        {
            base.OnDeselect(eventData);
            SetHighlighted(false);
        }

        public override void OnPointerEnter(PointerEventData eventData)
        {
            base.OnPointerEnter(eventData);
            if (EventSystem.current == null || EventSystem.current.currentSelectedGameObject == gameObject) return;
            // 薄く出しているだけの詳細（グループを決定する前）は、マウスを乗せても選ばせない
            if (!IsInteractable()) return;
            EventSystem.current.SetSelectedGameObject(gameObject);
            UISounds.PlaySelect(this);
        }

        private void Step(int direction)
        {
            if (_options.Count == 0) return;

            // 「カスタム」(-1) から前へ行くと最後、次へ行くと最初の選択肢になる
            _index = _index < 0
                ? (direction > 0 ? 0 : _options.Count - 1)
                : ((_index + direction) % _options.Count + _options.Count) % _options.Count;
            Refresh();
            UISounds.PlaySelect(this);
            Punch();
            IndexChanged?.Invoke(_index);
        }

        private void Refresh()
        {
            if (_valueText == null) return;
            string text = _index >= 0 && _index < _options.Count ? _options[_index] : _customLabel;
            _valueText.text = $"<  {text}  >";
        }

        private void Punch()
        {
            if (_valueText == null) return;
            var rect = _valueText.rectTransform;
            rect.DOKill(true);
            rect.DOPunchScale(Vector3.one * _punchScale, _punchDuration, 1, 0.5f).SetUpdate(true).SetLink(rect.gameObject);
        }

        private void SetHighlighted(bool highlighted)
        {
            Color color = highlighted ? _highlightColor : _normalColor;
            if (_label != null) _label.color = color;
            if (_valueText != null) _valueText.color = color;
        }
    }
}
