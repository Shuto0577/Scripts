using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.Assertions;
using UnityEngine.UI;

namespace CaringFailures
{
    /// <summary>
    /// ショップ画面。左にジャンル一覧、右に選択中ジャンルの商品を並べ、右下のカートボタンで
    /// カート画面へ移る。
    ///
    /// 商品の並びは ShopCatalog が持ち、価格は Shop が持つ。ここは表示と入力の受け渡しだけを行う。
    /// </summary>
    public class ShopScreenUI : MonoBehaviour
    {
        [Header("ジャンル一覧（画面左）")]
        [SerializeField] private Transform _genreListContent;
        [SerializeField] private ShopGenreButton _genreButtonPrefab;

        [Header("商品一覧（画面右）")]
        [SerializeField] private Transform _itemGridContent;
        [SerializeField] private ShopItemCard _itemCardPrefab;
        [SerializeField] private ShopItemDetailPanel _detailPanel;

        [Header("カート")]
        [Tooltip("画面右下のカートボタン")]
        [SerializeField] private Button _cartButton;
        [SerializeField] private TMP_Text _cartCountText;
        [SerializeField] private ComputerScreenUI _screen;

        private readonly List<ShopGenreButton> _genreButtons = new List<ShopGenreButton>();
        private readonly List<ShopItemCard> _itemCards = new List<ShopItemCard>();

        private int _selectedGenreIndex = -1;
        private bool _isBuilt;

        private void Awake()
        {
            Assert.IsNotNull(_genreButtonPrefab, "[ショップ] ジャンルボタンのプレハブが未設定。");
            Assert.IsNotNull(_itemCardPrefab, "[ショップ] アイテムカードのプレハブが未設定。");
            Assert.IsNotNull(_screen, "[ショップ] ComputerScreenUI が未設定。");

            _cartButton.onClick.AddListener(_screen.ShowCart);
        }

        private void OnDestroy() => Unsubscribe();

        /// <summary>画面を開いたときにキー操作の起点として選ぶもの。押せる最初の商品、無ければカートボタン。</summary>
        public Selectable DefaultSelection
        {
            get
            {
                foreach (var card in _itemCards)
                {
                    if (card.Button.interactable) return card.Button;
                }
                return _cartButton;
            }
        }

        public void SetVisible(bool visible)
        {
            gameObject.SetActive(visible);

            if (!visible)
            {
                Unsubscribe();
                _detailPanel?.Hide();
                return;
            }

            BuildGenresIfNeeded();
            Subscribe();
            RefreshCart();
        }

        private void Subscribe()
        {
            if (Shop.Instance == null) return;
            Shop.Instance.Cart.OnChanged -= RefreshCart;
            Shop.Instance.Cart.OnChanged += RefreshCart;
        }

        private void Unsubscribe()
        {
            if (Shop.Instance == null) return;
            Shop.Instance.Cart.OnChanged -= RefreshCart;
        }

        /// <summary>
        /// ジャンル一覧は買い物の間ずっと変わらないので、最初に開いたとき一度だけ作る。
        /// </summary>
        private void BuildGenresIfNeeded()
        {
            if (_isBuilt) return;

            // 原因で直し方が変わるため、「Shop が無い」と「カタログが未設定」を分けて伝える
            if (Shop.Instance == null)
            {
                Debug.LogError("[ショップ] Shop がどのシーンにも無いため商品を並べられない。" +
                               "Shop は GameDirector に載っていて、前のシーンから引き継がれる。" +
                               "このシーンから直接再生する場合は、GameDirector のプレハブ（Prefabs/System/GameDirector）をシーンに置くこと。", this);
                return;
            }

            var catalog = Shop.Instance.Catalog;
            if (catalog == null)
            {
                Debug.LogError($"[ショップ] {Shop.Instance.name} の Shop に ShopCatalog が未設定のため商品を並べられない。" +
                               "Shop コンポーネントの Catalog に Data/ShopCatalog を割り当てること。", Shop.Instance);
                return;
            }

            for (int i = 0; i < catalog.Genres.Count; i++)
            {
                int index = i; // ループ変数をそのまま渡すと全ボタンが最後のジャンルを指してしまう
                var button = Instantiate(_genreButtonPrefab, _genreListContent);
                button.Setup(ShopCatalog.GetDisplayName(catalog.Genres[i]), () => OnGenrePressed(index));
                _genreButtons.Add(button);
            }

            _isBuilt = true;
            if (_genreButtons.Count > 0) SelectGenre(0);
        }

        /// <summary>
        /// ジャンルを押したら、そのジャンルの商品へ選択を移す。
        /// 押したジャンルボタンは押せなくなる（選択中の印）ため、選択を残すとキー操作の行き先が分かりにくい。
        /// </summary>
        private void OnGenrePressed(int index)
        {
            SelectGenre(index);
            UINavigationHelper.Instance?.ForceSelectAsync(DefaultSelection.gameObject, this.GetCancellationTokenOnDestroy()).Forget();
        }

        private void SelectGenre(int index)
        {
            _selectedGenreIndex = index;

            for (int i = 0; i < _genreButtons.Count; i++) _genreButtons[i].SetSelected(i == index);

            BuildItemCards();
            RefreshCart();
        }

        private void BuildItemCards()
        {
            foreach (var card in _itemCards) Destroy(card.gameObject);
            _itemCards.Clear();

            var catalog = Shop.Instance != null ? Shop.Instance.Catalog : null;
            if (catalog == null || _selectedGenreIndex < 0) return;

            var items = catalog.Genres[_selectedGenreIndex].Items;
            foreach (var item in items)
            {
                if (item == null) continue;

                var card = Instantiate(_itemCardPrefab, _itemGridContent);
                card.Setup(item, Shop.Instance.GetItemPrice(item), _detailPanel, AddToCart);
                _itemCards.Add(card);
            }
        }

        private void AddToCart(ItemData item) => Shop.Instance?.TryAddToCart(item);

        /// <summary>
        /// カードの札と、説明パネルに添える持っている物の減り具合を決める。
        /// 「残りわずか」とだけ書くとショップの在庫と取り違えるため、必ず「持っている〇〇」と書き、
        /// 札は「替え時」にする（買い替えの勧め）。
        /// </summary>
        private static void SetCardState(ShopItemCard card, bool isInCart)
        {
            var item = card.Item;
            bool isOwned = Shop.Instance.IsOwned(item);
            bool canRebuy = Shop.CanRebuy(item);
            var registry = OwnedItemRegistry.Instance;
            bool shouldReplace = registry != null && registry.ShouldReplace(item);

            string note = null;
            if (isOwned && canRebuy && registry != null)
            {
                int percent = Mathf.CeilToInt(registry.GetWearRatio(item) * 100f);
                note = $"持っている{item.ItemName}：{item.WearLabel} {percent}%{(shouldReplace ? "（買い替え時）" : string.Empty)}。" +
                       "買うと新品に取り替えます";
            }

            card.SetState(isOwned, isInCart, canRebuy, shouldReplace, note);
        }

        /// <summary>カートの個数表示（カードの右上バッジとカートボタン）を更新する。</summary>
        private void RefreshCart()
        {
            if (Shop.Instance == null) return;

            var cart = Shop.Instance.Cart;
            foreach (var card in _itemCards)
            {
                // 購入で値上がりした商品の値札もここで追いつかせる
                card.SetPrice(Shop.Instance.GetItemPrice(card.Item));
                SetCardState(card, cart.GetCount(card.Item) > 0);
            }

            if (_cartCountText != null) _cartCountText.text = $"カート（{cart.TotalCount}）";
        }
    }
}
