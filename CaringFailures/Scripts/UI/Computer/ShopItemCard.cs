using System;
using TMPro;
using UnityEngine;
using UnityEngine.Assertions;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CaringFailures
{
    /// <summary>
    /// ショップ画面のアイテム1つ分。
    /// アイコン、その右上に値段、下に名前を並べ、マウスを合わせるか、キー操作で選ぶと説明パネルを出す。
    /// クリック（決定）でカートへ入る。
    /// </summary>
    public class ShopItemCard : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, ISelectHandler, IDeselectHandler
    {
        [SerializeField] private Button _button;
        [SerializeField] private Image _icon;
        [SerializeField] private TMP_Text _priceText;
        [SerializeField] private TMP_Text _nameText;

        [Tooltip("カートに入っている個数の表示。0個のときは隠す")]
        [SerializeField] private GameObject _cartCountRoot;
        [SerializeField] private TMP_Text _cartCountText;

        [Tooltip("持っている物が買い替え時（耐久度・残量が残りわずか）のときの札の色")]
        [SerializeField] private Color _replaceBadgeColor = new Color(0.85f, 0.15f, 0.12f, 1f);

        private ItemData _item;
        private float _price;
        private ShopItemDetailPanel _detailPanel;

        /// <summary>札の背景。買い替え時だけ色を変え、普段の色へ戻すために元の色を覚えておく</summary>
        private Image _badgeImage;
        private Color _badgeColor;

        /// <summary>説明パネルに添える、持っている物の減り具合。持っていない・減らない物なら null</summary>
        private string _ownedNote;
        private bool _shouldReplace;

        public ItemData Item => _item;
        public Button Button => _button;

        private void Awake()
        {
            Assert.IsNotNull(_button, "[ショップ] アイテムカードの Button が未設定。");
            Assert.IsNotNull(_icon, "[ショップ] アイテムカードのアイコンが未設定。");

            _badgeImage = _cartCountRoot != null ? _cartCountRoot.GetComponent<Image>() : null;
            if (_badgeImage != null) _badgeColor = _badgeImage.color;
        }

        public void Setup(ItemData item, float price, ShopItemDetailPanel detailPanel, Action<ItemData> onClick)
        {
            _item = item;
            _price = price;
            _detailPanel = detailPanel;

            _icon.sprite = item.Icon;
            // アイコン未設定のアイテムでも枠だけ残ると何の商品か分からないので、その場合は透明にする
            _icon.enabled = item.Icon != null;

            _nameText.text = item.ItemName;
            SetPrice(price);

            _button.onClick.RemoveAllListeners();
            _button.onClick.AddListener(() => onClick?.Invoke(_item));

            SetState(false, false, false, false, null);
        }

        /// <summary>
        /// 値札を更新する。サプリメント・薬は購入回数で値上がりするため、
        /// 購入後も並べ直さずに新しい価格を反映できるようにしてある。
        /// </summary>
        public void SetPrice(float price)
        {
            _price = price;
            _priceText.text = $"{price:F0} G";
        }

        /// <summary>
        /// 所持中・カートに入っている商品であることを右上の札で示す。
        /// カートにある物と、所持中で買い替えできない物（同じ物は1個まで）はカードを押せなくする。
        /// 耐久度・残量がある物は所持中でも買い替えられる。残りわずかなら札を「替え時」にして目立たせる。
        /// </summary>
        /// <param name="canRebuy">持っていても買い替えられる物か</param>
        /// <param name="shouldReplace">持っている物が買い替え時か</param>
        /// <param name="ownedNote">説明パネルに添える、持っている物の減り具合。無ければ null</param>
        public void SetState(bool isOwned, bool isInCart, bool canRebuy, bool shouldReplace, string ownedNote)
        {
            _ownedNote = ownedNote;
            _shouldReplace = shouldReplace;

            bool showBadge = isOwned || isInCart;
            if (_cartCountRoot != null) _cartCountRoot.SetActive(showBadge);
            if (_cartCountText != null) _cartCountText.text = isInCart ? "カート" : shouldReplace ? "替え時" : "所持中";
            if (_badgeImage != null) _badgeImage.color = !isInCart && shouldReplace ? _replaceBadgeColor : _badgeColor;
            _button.interactable = !isInCart && (!isOwned || canRebuy);
        }

        public void OnPointerEnter(PointerEventData eventData) => ShowDetail();

        public void OnPointerExit(PointerEventData eventData) => _detailPanel?.Hide();

        public void OnSelect(BaseEventData eventData)
        {
            ScrollIntoView.OnSelected((RectTransform)transform, eventData);
            ShowDetail();
        }

        private void ShowDetail() => _detailPanel?.Show(_item, _price, _ownedNote, _shouldReplace);

        public void OnDeselect(BaseEventData eventData) => _detailPanel?.Hide();
    }
}
