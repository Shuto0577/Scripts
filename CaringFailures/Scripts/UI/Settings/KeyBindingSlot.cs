using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CaringFailures
{
    /// <summary>
    /// キーコンフィグの、キー1つ分の枠（ある操作の主または副のキー）。
    /// 押すと次に押したキー・マウスのボタンの入力待ちになり、押された物をそのスロットへ割り当てる。
    /// 割り当ての変更と保存は KeyBindingSettings、入力待ちは KeyRebinder が行う。
    ///
    /// 同じ行の項目名は、2つの枠で共有する（選ばれている枠の行の文字色を変えて、どの操作か分かるようにする）。
    /// 上下キーで行を、左右キーで主・副の枠を移る。メニューのボタンと同じく、マウスを乗せた枠を選択状態にする。
    /// </summary>
    [RequireComponent(typeof(Button))]
    public class KeyBindingSlot : MonoBehaviour, ISelectHandler, IDeselectHandler, IPointerEnterHandler, ISelectionVisual
    {
        [Tooltip("変える操作の名前（.inputactions の Player マップのアクション名。例: Jump）")]
        [SerializeField] private string _actionName;
        [Tooltip("移動のように方向ごとに分かれた操作の方向名（up / down / left / right）。それ以外は空")]
        [SerializeField] private string _partName;
        [Tooltip("0 = 主のキー、1 = 副のキー")]
        [SerializeField] private int _slot;

        [SerializeField] private TextMeshProUGUI _keyText;
        [Tooltip("同じ行の項目名。選ばれている間の色の変更に使う")]
        [SerializeField] private TextMeshProUGUI _rowLabel;

        [SerializeField] private Color _normalColor = new Color(0.93f, 0.93f, 0.93f, 1f);
        [SerializeField] private Color _highlightColor = new Color(1f, 0.92f, 0.3f, 1f);
        [Tooltip("キー未設定のときの文字色")]
        [SerializeField] private Color _emptyColor = new Color(0.62f, 0.66f, 0.72f, 1f);
        [Tooltip("入力待ちの間の文字色")]
        [SerializeField] private Color _listeningColor = new Color(1f, 0.6f, 0.35f, 1f);
        [Tooltip("行の項目名の、選ばれていないときの文字色")]
        [SerializeField] private Color _rowLabelNormalColor = new Color(0.78f, 0.78f, 0.78f, 1f);

        [SerializeField] private string _emptyText = "未設定";
        [SerializeField] private string _listeningText = "キーを押す…";
        [SerializeField] private string _swappedMessage = "すでに使われていたキーなので、その操作と入れ替えた";
        [SerializeField] private string _rejectedMessage = "そのキーを外すと、操作できなくなるため変更できない";

        private Button _button;
        private CancellationTokenSource _listenCts;
        private bool _isListening;
        private bool _bindingMissingReported;

        private void Awake()
        {
            _button = GetComponent<Button>();
            _button.onClick.AddListener(() => ListenAsync().Forget());
            if (_rowLabel != null) _rowLabel.color = _rowLabelNormalColor;
        }

        private void OnEnable()
        {
            KeyBindingSettings.Changed += Refresh;
            Refresh();
        }

        private void OnDisable()
        {
            KeyBindingSettings.Changed -= Refresh;
            _listenCts?.Cancel();
            KeyBindingSettings.Save();
        }

        private void OnDestroy()
        {
            _listenCts?.Cancel();
            _listenCts?.Dispose();
        }

        public void OnSelect(BaseEventData eventData)
        {
            SetRowHighlighted(true);
            ScrollIntoView.OnSelected((RectTransform)transform, eventData);
            // キーで枠を移ったときだけ鳴らす（開いた直後の自動選択では鳴らさない。UIButtonSound と同じ）
            if (eventData is AxisEventData) UISounds.PlaySelect(this);
        }

        public void OnDeselect(BaseEventData eventData) => SetRowHighlighted(false);

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (EventSystem.current == null || EventSystem.current.currentSelectedGameObject == gameObject) return;
            // 薄く出しているだけの詳細（グループを決定する前）は、マウスを乗せても選ばせない
            if (!_button.IsInteractable() || _isListening) return;
            EventSystem.current.SetSelectedGameObject(gameObject);
            UISounds.PlaySelect(this);
        }

        private async UniTaskVoid ListenAsync()
        {
            if (KeyRebinder.IsActive) return;

            int bindingIndex = KeyBindingSettings.FindBindingIndex(_actionName, _partName, _slot);
            if (bindingIndex < 0)
            {
                if (!_bindingMissingReported)
                {
                    _bindingMissingReported = true;
                    Debug.LogError($"[キー設定] 操作「{_actionName}{(string.IsNullOrEmpty(_partName) ? "" : "/" + _partName)}」の" +
                                   $"{_slot + 1}番目のキーが .inputactions に無い。副用の空の割り当てがあるか確認すること。", this);
                }
                return;
            }

            _listenCts?.Dispose();
            _listenCts = new CancellationTokenSource();
            _isListening = true;
            ShowListening();

            string path;
            try
            {
                path = await KeyRebinder.ListenAsync(_listenCts.Token);
            }
            catch (OperationCanceledException)
            {
                _isListening = false;
                if (this != null && isActiveAndEnabled) Refresh();
                return;
            }

            _isListening = false;
            if (path == null)
            {
                UISounds.PlayBack(this);
                Refresh();
                return;
            }

            var result = KeyBindingSettings.Assign(bindingIndex, path);
            switch (result)
            {
                case KeyBindingSettings.AssignResult.Swapped:
                    UISounds.PlayDecide(this);
                    ScreenToast.Show(_swappedMessage, ScreenToast.Kind.Info);
                    break;
                case KeyBindingSettings.AssignResult.Rejected:
                    ScreenToast.Show(_rejectedMessage, ScreenToast.Kind.Warning);
                    break;
                default:
                    UISounds.PlayDecide(this);
                    break;
            }
            Refresh();
            Punch();
        }

        private void Refresh()
        {
            if (_isListening) return;

            int bindingIndex = KeyBindingSettings.FindBindingIndex(_actionName, _partName, _slot);
            string label = bindingIndex >= 0 ? KeyBindingSettings.GetLabel(bindingIndex) : string.Empty;
            bool empty = string.IsNullOrEmpty(label);
            _keyText.text = empty ? _emptyText : label;
            _keyText.color = empty ? _emptyColor : _normalColor;
        }

        private void ShowListening()
        {
            _keyText.text = _listeningText;
            _keyText.color = _listeningColor;
        }

        private void SetRowHighlighted(bool highlighted)
        {
            if (_rowLabel != null) _rowLabel.color = highlighted ? _highlightColor : _rowLabelNormalColor;
        }

        private void Punch()
        {
            var rect = _keyText.rectTransform;
            rect.DOKill(true);
            rect.DOPunchScale(Vector3.one * 0.12f, 0.2f, 1, 0.5f).SetUpdate(true).SetLink(rect.gameObject);
        }
    }
}
