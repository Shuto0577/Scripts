using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.Assertions;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CaringFailures
{
    /// <summary>
    /// カート画面。中身と合計金額を出し、購入ボタンで一括購入する。
    /// 買った物は OwnedItemRegistry に登録され、世話シーンに配置済みの実体が表示されるようになる。
    /// </summary>
    public class CartScreenUI : MonoBehaviour
    {
        [Header("一覧")]
        [SerializeField] private Transform _entryListContent;
        [SerializeField] private CartEntryView _entryPrefab;

        [Tooltip("カートが空のときに出す表示")]
        [SerializeField] private GameObject _emptyLabel;

        [Header("合計・操作")]
        [SerializeField] private TMP_Text _totalText;
        [SerializeField] private Button _purchaseButton;
        [SerializeField] private Button _backButton;

        [Tooltip("購入できない理由などを出すテキスト")]
        [SerializeField] private TMP_Text _messageText;

        [SerializeField] private ComputerScreenUI _screen;

        [Tooltip("購入できたときの音")]
        [SerializeField] private SoundCue _purchaseSe;

        private readonly List<CartEntryView> _entries = new List<CartEntryView>();

        private void Awake()
        {
            Assert.IsNotNull(_entryPrefab, "[カート] 行のプレハブが未設定。");
            Assert.IsNotNull(_screen, "[カート] ComputerScreenUI が未設定。");

            _purchaseButton.onClick.AddListener(Purchase);
            _backButton.onClick.AddListener(_screen.ShowShop);
        }

        private void OnDestroy() => Unsubscribe();

        /// <summary>
        /// 画面を開いたときにキー操作の起点として選ぶもの。
        /// 買えるなら購入ボタン、買えなければ（外して減らせるよう）最初の行、空なら戻るボタン。
        /// </summary>
        public Selectable DefaultSelection
        {
            get
            {
                if (_purchaseButton.interactable) return _purchaseButton;
                if (_entries.Count > 0) return _entries[0].RemoveButton;
                return _backButton;
            }
        }

        public void SetVisible(bool visible)
        {
            gameObject.SetActive(visible);

            if (!visible)
            {
                Unsubscribe();
                return;
            }

            Subscribe();
            SetMessage(string.Empty);
            Rebuild();
        }

        private void Subscribe()
        {
            if (Shop.Instance == null) return;
            Shop.Instance.Cart.OnChanged -= Rebuild;
            Shop.Instance.Cart.OnChanged += Rebuild;
        }

        private void Unsubscribe()
        {
            if (Shop.Instance == null) return;
            Shop.Instance.Cart.OnChanged -= Rebuild;
        }

        private void Rebuild()
        {
            foreach (var entry in _entries) Destroy(entry.gameObject);
            _entries.Clear();

            var shop = Shop.Instance;
            if (shop == null) return;

            foreach (var cartEntry in shop.Cart.Entries)
            {
                var view = Instantiate(_entryPrefab, _entryListContent);
                view.Setup(cartEntry.Item, shop.GetItemPrice(cartEntry.Item), item => shop.Cart.Remove(item));
                _entries.Add(view);
            }

            float total = shop.GetCartTotal();
            _totalText.text = $"合計 {total:F0} G";

            if (_emptyLabel != null) _emptyLabel.SetActive(shop.Cart.IsEmpty);
            _purchaseButton.interactable = !shop.Cart.IsEmpty && shop.CanAffordCart();

            KeepKeyboardSelection();
        }

        /// <summary>
        /// 外した行（作り直しで消える）や、押せなくなった購入ボタンを選んだままだと、キー操作が効かなくなる。
        /// その場合は起点を選び直す。
        /// </summary>
        private void KeepKeyboardSelection()
        {
            var eventSystem = EventSystem.current;
            if (eventSystem == null) return;

            var selected = eventSystem.currentSelectedGameObject;
            bool lost = selected == null
                        || selected.transform.IsChildOf(_entryListContent)
                        || (selected.TryGetComponent<Selectable>(out var selectable) && !selectable.interactable);
            if (!lost) return;

            UINavigationHelper.Instance?.ForceSelectAsync(DefaultSelection.gameObject, this.GetCancellationTokenOnDestroy()).Forget();
        }

        private void Purchase()
        {
            var shop = Shop.Instance;
            if (shop == null) return;

            if (!shop.CanAffordCart())
            {
                SetMessage("所持金が足りません。");
                return;
            }

            if (!shop.PurchaseCart()) return;

            SoundEffectPlayer.Play(_purchaseSe, this);
            SetMessage("購入しました。買った道具は世話部屋に届きます。");
        }

        private void SetMessage(string message)
        {
            if (_messageText != null) _messageText.text = message;
        }
    }
}
