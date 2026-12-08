using System.Collections.Generic;
using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// その日の販売価格を確定させて保持する。
    ///
    /// 価格計算（PriceCalculator）は仕様上ランダム値を含むため、呼ぶたびに違う値が返る。
    /// 値札に出した価格と実際に請求する価格がずれてしまうので、一度決めた価格を
    /// 日が変わるまで使い回す。
    ///
    /// サプリメント・薬は「購入回数 × 上昇値」で値上がりする仕様のため、
    /// 買った直後だけその商品の価格を引き直す（Invalidate）。
    /// </summary>
    public class ShopPriceBoard
    {
        private readonly Dictionary<ItemData, float> _prices = new Dictionary<ItemData, float>();

        /// <summary>この日の価格を返す。まだ決まっていなければここで決める。</summary>
        public float GetPrice(ItemData item, int purchaseCount)
        {
            if (item == null) return 0f;

            if (!_prices.TryGetValue(item, out float price))
            {
                price = Calculate(item, purchaseCount);
                _prices[item] = price;
            }
            return price;
        }

        /// <summary>指定商品の価格を引き直させる（購入で値上がりした場合に呼ぶ）。</summary>
        public void Invalidate(ItemData item)
        {
            if (item != null) _prices.Remove(item);
        }

        /// <summary>全商品の価格を引き直させる（日が変わったときに呼ぶ）。</summary>
        public void RefreshAll() => _prices.Clear();

        /// <summary>セーブ用。確定済みの価格の一覧。</summary>
        public IReadOnlyDictionary<ItemData, float> FixedPrices => _prices;

        /// <summary>セーブから読み込んだ価格を確定済みとして置く。</summary>
        public void SetPrice(ItemData item, float price)
        {
            if (item != null) _prices[item] = price;
        }

        /// <summary>
        /// 仕様書「＜ショップ＞」の計算式に従って価格を求める。
        /// 世話道具・餌・遊び道具はベース価格帯からの抽選、
        /// サプリメント・薬はベース価格 + 購入回数による上昇 - 値引き。
        /// </summary>
        private static float Calculate(ItemData item, int purchaseCount)
        {
            switch (item)
            {
                case SupplementData supplement:
                    return PriceCalculator.CalculateConsumablePrice(
                        supplement.BasePrice, purchaseCount, supplement.PriceIncreasePerPurchase,
                        supplement.DiscountMin, supplement.DiscountMax);

                case MedicineData medicine:
                    return PriceCalculator.CalculateConsumablePrice(
                        medicine.BasePrice, purchaseCount, medicine.PriceIncreasePerPurchase,
                        medicine.DiscountMin, medicine.DiscountMax);

                case ToyData toy:
                    return PriceCalculator.CalculateToolPrice(toy.BasePriceMin, toy.BasePriceMax);

                case CaringToolData tool:
                    return PriceCalculator.CalculateToolPrice(tool.BasePriceMin, tool.BasePriceMax);

                case FoodData food:
                    return PriceCalculator.CalculateToolPrice(food.BasePriceMin, food.BasePriceMax);

                default:
                    Debug.LogError($"[Shop] {item.ItemName} は価格設定を持たない ItemData 型のため、" +
                                   "価格を決められない。ShopPriceBoard.Calculate に分岐を追加すること。", item);
                    return 0f;
            }
        }
    }
}
