using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// 絶対に痩せるサプリメント：
    /// 効果が無い（50%）か、体力最大値が50増加（25%）するか、スタミナ最大値が25増加（25%）する。
    /// </summary>
    [CreateAssetMenu(menuName = "CaringFailures/Items/Supplement/RandomWeightLoss")]
    public class RandomWeightLossSupplement : SupplementEffect
    {
        public override void Apply(PlayerStats stats)
        {
            if (stats == null) return;

            float rand = Random.value;
            if (rand < 0.5f)
            {
                // 50% で効果なし
                Debug.Log("[Supplement] 絶対に痩せるサプリ: 効果なし");
            }
            else if (rand < 0.75f)
            {
                // 25% で体力最大値が50増加
                stats.IncreaseMaxHealth(50f);
                Debug.Log("[Supplement] 絶対に痩せるサプリ: 体力最大値が50増加");
            }
            else
            {
                // 25% でスタミナ最大値が25増加
                stats.IncreaseMaxStamina(25f);
                Debug.Log("[Supplement] 絶対に痩せるサプリ: スタミナ最大値が25増加");
            }
        }
    }
}
