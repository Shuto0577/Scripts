using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CaringFailures
{
    /// <summary>
    /// アイテムの所持数を、シーンをまたいで保持する。
    ///
    /// 世話シーンには購入対象のアイテムをあらかじめ全て配置しておき、
    /// ここに登録された分だけを OwnedItemVisibility が表示する（持っていない物は非表示）。
    /// 購入のたびに実体を生成しないのは、配置位置をレベルデザイン側で決めたいため。
    ///
    /// 餌袋・薬・サプリメントは使い切りなので、使った時点で所持数が減る
    /// （PlayerInventory.ConsumeSelected から通知される）。
    /// 減らさないと、使い切った物が翌日の世話部屋にまた並んでしまう。
    ///
    /// 「何個持っているか」と「そのシーンで何個表示したか」は別物なので、表示枠の消化数
    /// （_claimedCounts）はシーンを読み込むたびにリセットする。
    /// </summary>
    public class OwnedItemRegistry : MonoBehaviour
    {
        public static OwnedItemRegistry Instance { get; private set; }

        [Serializable]
        private class StockEntry
        {
            [Tooltip("支給するアイテム")]
            public ItemData Item;

            [Tooltip("支給する個数")]
            public int Count = 1;
        }

        [Header("初期支給品")]
        [Tooltip("ゲーム開始時に支給するアイテム。使い切りの支給品（家畜用飼料など）はここに登録する。" +
                 "モップ・スポンジ・ゴミ袋のように無くならない道具は、シーン側で " +
                 "OwnedItemVisibility の「常に表示」を使うほうが簡単")]
        [SerializeField] private List<StockEntry> _initialStock = new List<StockEntry>();

        private readonly Dictionary<ItemData, int> _ownedCounts = new Dictionary<ItemData, int>();
        private readonly Dictionary<ItemData, int> _claimedCounts = new Dictionary<ItemData, int>();

        /// <summary>
        /// 使うと減っていく物（耐久度・残量がある物）の残りの割合（0～1）。新品（満タン）の物は持たない。
        /// 実物はシーンを読み込むたびに作り直されるため、ここに預けて翌日へ引き継ぐ。
        /// </summary>
        private readonly Dictionary<ItemData, float> _wearRatios = new Dictionary<ItemData, float>();

        /// <summary>残りがこの割合を切ったら、買い替えを勧める。</summary>
        public const float ReplaceSuggestRatio = 0.25f;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            DontDestroyOnLoad(gameObject);

            GrantInitialStock();

            // sceneLoaded はシーン内オブジェクトの Awake の後、Start の前に呼ばれる。
            // OwnedItemVisibility が Start で表示枠を取りに来るので、その前に必ずリセットされる。
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private void OnDestroy()
        {
            if (Instance == this) SceneManager.sceneLoaded -= OnSceneLoaded;
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode) => _claimedCounts.Clear();

        /// <summary>
        /// 初期支給品を所持品に加える。
        /// このコンポーネントは DontDestroyOnLoad で1つしか残らないため、ここは起動時に一度だけ通る。
        /// </summary>
        private void GrantInitialStock()
        {
            foreach (var entry in _initialStock)
            {
                if (entry == null || entry.Item == null) continue;
                Add(entry.Item, entry.Count);
            }
        }

        /// <summary>「はじめから」で呼ぶ。所持品を初期支給品だけに戻す。</summary>
        public void ResetForNewRun()
        {
            _ownedCounts.Clear();
            _claimedCounts.Clear();
            _wearRatios.Clear();
            GrantInitialStock();
        }

        /// <summary>セーブ用。所持数の一覧。</summary>
        public IReadOnlyDictionary<ItemData, int> OwnedCounts => _ownedCounts;

        /// <summary>初期支給品。セーブのアイテムIDから ItemData を引く対象に含めるために公開する。</summary>
        public IEnumerable<ItemData> InitialStockItems
        {
            get
            {
                foreach (var entry in _initialStock)
                {
                    if (entry != null && entry.Item != null) yield return entry.Item;
                }
            }
        }

        /// <summary>セーブ用。新品でない物の残りの割合の一覧。</summary>
        public IReadOnlyDictionary<ItemData, float> WearRatios => _wearRatios;

        /// <summary>セーブの内容で所持品と減り具合を置き換える。</summary>
        public void Restore(IEnumerable<KeyValuePair<ItemData, int>> ownedCounts,
            IEnumerable<KeyValuePair<ItemData, float>> wearRatios)
        {
            _ownedCounts.Clear();
            _claimedCounts.Clear();
            _wearRatios.Clear();
            foreach (var pair in ownedCounts) Add(pair.Key, pair.Value);
            foreach (var pair in wearRatios) SetWearRatio(pair.Key, pair.Value);
        }

        /// <summary>残りの割合（0～1）。記録が無ければ新品として 1。</summary>
        public float GetWearRatio(ItemData item)
            => item != null && _wearRatios.TryGetValue(item, out float ratio) ? ratio : 1f;

        /// <summary>残りの割合を記録する。実物の耐久度・残量が減るたびに OwnedItemVisibility から呼ばれる。</summary>
        public void SetWearRatio(ItemData item, float ratio)
        {
            if (item == null || !item.WearsOut) return;
            _wearRatios[item] = Mathf.Clamp01(ratio);
        }

        /// <summary>持っていて、残りが少なく買い替えた方がよいか。</summary>
        public bool ShouldReplace(ItemData item)
            => GetOwnedCount(item) > 0 && item.WearsOut && GetWearRatio(item) < ReplaceSuggestRatio;

        /// <summary>
        /// 買い替え。持っている物を新品にする（所持数は増やさない。部屋に置いてある実物は1つなので）。
        /// 持っていなければ普通に1個加える。
        /// </summary>
        public void Renew(ItemData item)
        {
            if (item == null) return;
            if (GetOwnedCount(item) <= 0) Add(item);
            _wearRatios.Remove(item);
        }

        /// <summary>
        /// 餌（FoodData）を1つも持っていないか。世話ができず詰みに直結するため、買い足しの警告に使う。
        /// 種類ごとではなく「餌全体」で見る（通常餌が尽きてもプロテインが残っていれば世話は続けられる）。
        /// </summary>
        public bool IsOutOfFood()
        {
            foreach (var pair in _ownedCounts)
            {
                if (pair.Key is FoodData && pair.Value > 0) return false;
            }
            return true;
        }

        /// <summary>購入したアイテムを所持品として登録する。</summary>
        public void Add(ItemData item, int count = 1)
        {
            if (item == null || count <= 0) return;

            _ownedCounts.TryGetValue(item, out int current);
            _ownedCounts[item] = current + count;
        }

        /// <summary>
        /// 使い切ったアイテムを所持数から減らす。
        /// 0個未満にはしない（拾っていない物を使った扱いにしないため）。
        /// </summary>
        public void Consume(ItemData item, int count = 1)
        {
            if (item == null || count <= 0) return;

            _ownedCounts.TryGetValue(item, out int current);
            if (current <= 0)
            {
                Debug.LogWarning($"[所持品] {item.ItemName} を減らそうとしたが、所持数がすでに0個だった。" +
                                 "壊れた道具が翌日また並ぶ原因になる。");
                return;
            }

            _ownedCounts[item] = Mathf.Max(0, current - count);

            // 壊れた・使い切った物の減り具合は残さない。次に買った物は新品で始まる
            if (_ownedCounts[item] == 0) _wearRatios.Remove(item);

            Debug.Log($"[所持品] {item.ItemName} を使い切った。残り {_ownedCounts[item]} 個。");
        }

        public int GetOwnedCount(ItemData item)
        {
            if (item == null) return 0;
            _ownedCounts.TryGetValue(item, out int count);
            return count;
        }

        /// <summary>
        /// 表示枠を1つ確保する。所持数のうちまだ表示していない分が残っていれば true。
        /// 同じアイテムを2個持っていれば、シーンに置かれた2個目までが表示される。
        /// </summary>
        public bool TryClaim(ItemData item)
        {
            if (item == null) return false;

            _claimedCounts.TryGetValue(item, out int claimed);
            if (claimed >= GetOwnedCount(item)) return false;

            _claimedCounts[item] = claimed + 1;
            return true;
        }
    }
}
