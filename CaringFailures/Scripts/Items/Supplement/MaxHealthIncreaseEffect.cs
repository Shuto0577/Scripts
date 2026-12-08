using UnityEngine;

namespace CaringFailures
{
    /// <summary>最大体力上限を増加させるサプリメント効果。</summary>
    [CreateAssetMenu(menuName = "CaringFailures/Items/Supplement/MaxHealthIncrease", fileName = "MaxHealthIncrease")]
    public class MaxHealthIncreaseEffect : SupplementEffect
    {
        [Tooltip("増加させる最大体力量")]
        [SerializeField] private float _increaseAmount = 10f;

        public override void Apply(PlayerStats stats)
        {
            stats.IncreaseMaxHealth(_increaseAmount);
            Debug.Log($"[Supplement] 最大体力 +{_increaseAmount} → {stats.MaxHealth}");
        }
    }
}
