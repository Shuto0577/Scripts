using System;
using System.Collections.Generic;
using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// ショップに並べる商品を、ジャンルごとにまとめたアセット。
    ///
    /// 商品の並びはレベルデザインの都合で変わるため、コードではなくアセットで持つ。
    /// ここに登録していないアイテムはショップに並ばない（デフォルト支給品など）。
    /// </summary>
    [CreateAssetMenu(menuName = "CaringFailures/Shop/Catalog", fileName = "ShopCatalog")]
    public class ShopCatalog : ScriptableObject
    {
        [Serializable]
        public class GenreEntry
        {
            [Tooltip("このまとまりのジャンル")]
            public ShopGenre Genre;

            [Tooltip("ジャンル一覧に表示する名前。未入力ならジャンル名がそのまま使われる")]
            public string DisplayName;

            [Tooltip("このジャンルで販売するアイテム")]
            public List<ItemData> Items = new List<ItemData>();
        }

        [SerializeField] private List<GenreEntry> _genres = new List<GenreEntry>();

        public IReadOnlyList<GenreEntry> Genres => _genres;

        /// <summary>指定ジャンルの商品一覧。該当が無ければ空を返す。</summary>
        public IReadOnlyList<ItemData> GetItems(ShopGenre genre)
        {
            foreach (var entry in _genres)
            {
                if (entry.Genre == genre) return entry.Items;
            }
            return Array.Empty<ItemData>();
        }

        /// <summary>ジャンル一覧に出す表示名。</summary>
        public static string GetDisplayName(GenreEntry entry)
            => string.IsNullOrEmpty(entry.DisplayName) ? entry.Genre.ToString() : entry.DisplayName;
    }
}
