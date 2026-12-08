using UnityEngine;

namespace CaringFailures
{
    public static class PriceCalculator
    {
        /// <summary>
        /// 値札に出す価格の刻み。ランダム抽選のままだと「437円」のような半端な値札になるため、この単位に丸める。
        /// </summary>
        private const float PriceStep = 10f;

        /// <summary>
        /// 世話道具・餌・遊び道具の価格をランダムに計算します。
        /// </summary>
        public static float CalculateToolPrice(float baseMin, float baseMax)
        {
            return RoundToStep(Random.Range(baseMin, baseMax));
        }

        /// <summary>
        /// サプリメントや薬の価格を、購入回数やインフレ率に基づいて計算します。
        /// </summary>
        public static float CalculateConsumablePrice(float basePrice, int purchaseCount, float increaseRate, float discountMin, float discountMax)
        {
            float price = basePrice + (purchaseCount * increaseRate) - Random.Range(discountMin, discountMax);
            return Mathf.Max(0f, RoundToStep(price)); // 価格が0未満にならないようにする
        }

        private static float RoundToStep(float price) => Mathf.Round(price / PriceStep) * PriceStep;
    }
}
