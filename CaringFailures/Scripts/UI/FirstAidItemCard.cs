using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CaringFailures
{
    /// <summary>
    /// 救急箱の一覧に並べる1つ分のカード（アイコンと、その下に名前）。
    /// 選ばれる（クリックする・キーで移る）と、一覧の下の詳細に内容を出させる。
    /// マウスを乗せただけでは選ばない。「取り出す」へマウスを動かす途中で別のカードを通ると、
    /// 取り出す物がすり替わってしまうため。
    /// 枠は「いま詳細を出している物」を示すため、取り出すボタンへ移っても消さない（画面側が切り替える）。
    /// </summary>
    public class FirstAidItemCard : MonoBehaviour, ISelectHandler, ISelectionVisual
    {
        [SerializeField] private Button _button;
        [SerializeField] private Image _icon;
        [SerializeField] private TextMeshProUGUI _nameText;
        [Tooltip("選ばれている間だけ出す枠")]
        [SerializeField] private GameObject _selectionFrame;

        private Action<ItemData> _onSelected;
        private Action<ItemData> _onSubmitted;

        public ItemData Item { get; private set; }
        public Button Button => _button;

        public void Setup(ItemData item, Action<ItemData> onSelected, Action<ItemData> onSubmitted)
        {
            Item = item;
            _onSelected = onSelected;
            _onSubmitted = onSubmitted;

            _icon.sprite = item.Icon;
            _icon.enabled = item.Icon != null;
            _nameText.text = item.ItemName;
            _selectionFrame.SetActive(false);

            _button.onClick.RemoveAllListeners();
            _button.onClick.AddListener(() => _onSubmitted?.Invoke(Item));
        }

        public void OnSelect(BaseEventData eventData)
        {
            ScrollIntoView.OnSelected((RectTransform)transform, eventData);
            _onSelected?.Invoke(Item);
        }

        public void SetHighlighted(bool highlighted) => _selectionFrame.SetActive(highlighted);
    }
}
