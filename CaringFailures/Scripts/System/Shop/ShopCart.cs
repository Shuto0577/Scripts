using System;
using System.Collections.Generic;

namespace CaringFailures
{
    /// <summary>
    /// 買い物かごの中身。購入は「カート画面の購入ボタンで一括」なので、
    /// 商品を選んだ時点ではここに溜めるだけで所持金は動かない。
    ///
    /// 表示順が入れ替わると見づらいため、Dictionary ではなく追加順のリストで持つ。
    /// </summary>
    public class ShopCart
    {
        public class Entry
        {
            public Entry(ItemData item) { Item = item; Count = 1; }
            public ItemData Item { get; }
            public int Count { get; set; }
        }

        private readonly List<Entry> _entries = new List<Entry>();

        /// <summary>中身が変わったとき。UIはこれを購読して表示を更新する。</summary>
        public event Action OnChanged;

        public IReadOnlyList<Entry> Entries => _entries;

        /// <summary>カートに入っている商品の総個数。</summary>
        public int TotalCount
        {
            get
            {
                int total = 0;
                foreach (var entry in _entries) total += entry.Count;
                return total;
            }
        }

        public bool IsEmpty => _entries.Count == 0;

        public int GetCount(ItemData item)
        {
            var entry = Find(item);
            return entry != null ? entry.Count : 0;
        }

        public void Add(ItemData item)
        {
            if (item == null) return;

            var entry = Find(item);
            if (entry != null) entry.Count++;
            else _entries.Add(new Entry(item));

            OnChanged?.Invoke();
        }

        /// <summary>1個だけ減らす。0個になったら一覧から消す。</summary>
        public void Remove(ItemData item)
        {
            var entry = Find(item);
            if (entry == null) return;

            entry.Count--;
            if (entry.Count <= 0) _entries.Remove(entry);

            OnChanged?.Invoke();
        }

        public void Clear()
        {
            if (_entries.Count == 0) return;
            _entries.Clear();
            OnChanged?.Invoke();
        }

        private Entry Find(ItemData item)
        {
            foreach (var entry in _entries)
            {
                if (entry.Item == item) return entry;
            }
            return null;
        }
    }
}
