using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CaringFailures
{
    /// <summary>
    /// カート画面に並ぶ商品1行分。同じ物は1個までしか買えないため個数の増減は無く、カートから外す操作だけを受け付ける。
    /// </summary>
    public class CartEntryView : MonoBehaviour
    {
        [SerializeField] private Image _icon;
        [SerializeField] private TMP_Text _nameText;
        [SerializeField] private TMP_Text _unitPriceText;
        [Tooltip("カートから外すボタン")]
        [SerializeField] private Button _removeButton;

        public Button RemoveButton => _removeButton;

        public void Setup(ItemData item, float unitPrice, Action<ItemData> onRemove)
        {
            _icon.sprite = item.Icon;
            _icon.enabled = item.Icon != null;

            _nameText.text = item.ItemName;
            _unitPriceText.text = $"{unitPrice:F0} G";

            _removeButton.onClick.RemoveAllListeners();
            _removeButton.onClick.AddListener(() => onRemove?.Invoke(item));
        }
    }
}
