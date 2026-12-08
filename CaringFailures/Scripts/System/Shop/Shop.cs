using System;
using System.Collections.Generic;
using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// 所持金と購入処理を担当する。シーンをまたいで存在する
    /// （買った物と所持金は世話シーンへ持ち越す必要があるため）。
    ///
    /// 価格の決定は ShopPriceBoard、買い物かごは ShopCart、
    /// 買った物の所持は OwnedItemRegistry が持つ。ここはそれらをつなぐ役だけを担う。
    /// </summary>
    public class Shop : MonoBehaviour
    {
        public static Shop Instance { get; private set; }

        [Header("商品")]
        [Tooltip("ショップに並べる商品一覧")]
        [SerializeField] private ShopCatalog _catalog;

        [Header("所持金")]
        [Tooltip("ゲーム開始時の所持金")]
        [SerializeField] private float _currentMoney = 300f;

        private readonly ShopPriceBoard _priceBoard = new ShopPriceBoard();

        /// <summary>インスペクタで設定した開始時の所持金。「はじめから」で所持金を戻すために覚えておく。</summary>
        private float _startingMoney;

        /// <summary>アイテムごとの購入回数。サプリメント・薬の値上がり計算に使う。</summary>
        private readonly Dictionary<ItemData, int> _purchaseCounts
            = new Dictionary<ItemData, int>();

        public ShopCatalog Catalog => _catalog;
        public ShopCart Cart { get; } = new ShopCart();
        public float CurrentMoney => _currentMoney;

        /// <summary>所持金が変わったとき（変更後の額）。</summary>
        public event Action<float> OnMoneyChanged;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            DontDestroyOnLoad(gameObject);
            _startingMoney = _currentMoney;
        }

        private void Start()
        {
            // 日が変わったら価格を引き直す。同じ日の間は値札と請求額を一致させる。
            if (DayCycle.Instance != null) DayCycle.Instance.OnDayAdvanced += OnDayAdvanced;
        }

        private void OnDestroy()
        {
            if (DayCycle.Instance != null) DayCycle.Instance.OnDayAdvanced -= OnDayAdvanced;
        }

        private void OnDayAdvanced(int day)
        {
            _priceBoard.RefreshAll();
            Cart.Clear();
        }

        /// <summary>この日の販売価格。値札とカートの合計はどちらもこれを使う。</summary>
        public float GetItemPrice(ItemData item)
        {
            // Dictionary は null キーで例外を投げるため、空きスロットなどは先に弾く
            if (item == null) return 0f;

            _purchaseCounts.TryGetValue(item, out int count);
            return _priceBoard.GetPrice(item, count);
        }

        /// <summary>カートの合計金額。</summary>
        public float GetCartTotal()
        {
            float total = 0f;
            foreach (var entry in Cart.Entries) total += GetItemPrice(entry.Item) * entry.Count;
            return total;
        }

        public bool CanAffordCart() => _currentMoney >= GetCartTotal();

        /// <summary>
        /// 持っている商品か。同じ物は1個までしか持てない。
        /// 世話シーンには商品ごとに実物を1つだけ置いて、買った物の表示を解除する作りのため、
        /// 2個目を買っても置き場所が無く、所持数と部屋の実物が食い違ってしまう。
        /// </summary>
        public bool IsOwned(ItemData item)
            => item != null && OwnedItemRegistry.Instance != null && OwnedItemRegistry.Instance.GetOwnedCount(item) > 0;

        /// <summary>
        /// 持っていても買い替えられるか。耐久度・残量がある物だけ（買うと新品に戻る）。
        /// 減っても買い替えられないと、壊れる・使い切るまで新しい物を用意できず、詰みにつながるため。
        /// </summary>
        public static bool CanRebuy(ItemData item) => item != null && item.WearsOut;

        /// <summary>
        /// カートに入れられるか。既にカートにある物は入れられない。
        /// 持っている物は、耐久度・残量がある物（買い替え）だけ入れられる。
        /// </summary>
        public bool CanAddToCart(ItemData item)
            => item != null && Cart.GetCount(item) == 0 && (!IsOwned(item) || CanRebuy(item));

        /// <summary>カートに入れる。入れられない（所持中・カートにある）場合は何もせず false。</summary>
        public bool TryAddToCart(ItemData item)
        {
            if (!CanAddToCart(item)) return false;
            Cart.Add(item);
            return true;
        }

        /// <summary>
        /// カートの中身をまとめて購入する。買った物は OwnedItemRegistry に登録され、
        /// 世話シーンに配置済みの実体が表示されるようになる。
        /// </summary>
        /// <returns>購入できた場合 true。所持金が足りなければ何も買わずに false。</returns>
        public bool PurchaseCart()
        {
            if (Cart.IsEmpty) return false;

            // カートの入れ方によらず、1個までの決まりをここで最終確認する
            foreach (var entry in Cart.Entries)
            {
                if (entry.Count > 1 || (IsOwned(entry.Item) && !CanRebuy(entry.Item)))
                {
                    Debug.LogError($"[Shop] {entry.Item.ItemName} は1個までしか持てないため購入を中止した" +
                                   $"（カート {entry.Count} 個・所持 {OwnedItemRegistry.Instance?.GetOwnedCount(entry.Item)} 個）。", this);
                    return false;
                }
            }

            float total = GetCartTotal();
            if (_currentMoney < total)
            {
                Debug.Log($"[Shop] 所持金が足りない（合計 {total:F0}G / 所持 {_currentMoney:F0}G）。");
                return false;
            }

            if (OwnedItemRegistry.Instance == null)
            {
                Debug.LogError("[Shop] OwnedItemRegistry が存在しないため購入を確定できない。" +
                               "シーンに OwnedItemRegistry を配置すること。", this);
                return false;
            }

            foreach (var entry in Cart.Entries)
            {
                // 持っている物は買い替え（新品にする）。所持数は増やさない（部屋に置いてある実物は1つなので）
                if (IsOwned(entry.Item)) OwnedItemRegistry.Instance.Renew(entry.Item);
                else OwnedItemRegistry.Instance.Add(entry.Item, entry.Count);

                _purchaseCounts.TryGetValue(entry.Item, out int count);
                _purchaseCounts[entry.Item] = count + entry.Count;

                // 購入回数で値上がりする商品（サプリメント・薬）は、次に並ぶときの価格を引き直す
                _priceBoard.Invalidate(entry.Item);
            }

            SetMoney(_currentMoney - total);
            Debug.Log($"[Shop] {Cart.TotalCount}点を {total:F0}G で購入した。残金: {_currentMoney:F0}G");

            Cart.Clear();
            return true;
        }

        public void AddMoney(float amount)
        {
            SetMoney(_currentMoney + amount);
            Debug.Log($"[Shop] {amount:F0}G 獲得した。所持金: {_currentMoney:F0}G");
        }

        /// <summary>「はじめから」で呼ぶ。所持金・購入回数・その日の価格を開始時の状態へ戻す。</summary>
        public void ResetForNewRun()
        {
            _purchaseCounts.Clear();
            _priceBoard.RefreshAll();
            Cart.Clear();
            SetMoney(_startingMoney);
        }

        /// <summary>セーブ用。購入回数の一覧。</summary>
        public IReadOnlyDictionary<ItemData, int> PurchaseCounts => _purchaseCounts;

        /// <summary>セーブ用。その日に確定済みの価格の一覧。</summary>
        public IReadOnlyDictionary<ItemData, float> FixedPrices => _priceBoard.FixedPrices;

        /// <summary>
        /// セーブの内容で所持金・購入回数・価格を置き換える。
        /// 価格も戻すのは、再開のたびに価格が引き直されて安い日を選べてしまうのを防ぐため。
        /// </summary>
        public void Restore(float money, IEnumerable<KeyValuePair<ItemData, int>> purchaseCounts,
            IEnumerable<KeyValuePair<ItemData, float>> fixedPrices)
        {
            _purchaseCounts.Clear();
            foreach (var pair in purchaseCounts) _purchaseCounts[pair.Key] = pair.Value;

            _priceBoard.RefreshAll();
            foreach (var pair in fixedPrices) _priceBoard.SetPrice(pair.Key, pair.Value);

            Cart.Clear();
            SetMoney(money);
        }

        private void SetMoney(float value)
        {
            _currentMoney = Mathf.Max(0f, value);
            OnMoneyChanged?.Invoke(_currentMoney);
        }
    }
}
