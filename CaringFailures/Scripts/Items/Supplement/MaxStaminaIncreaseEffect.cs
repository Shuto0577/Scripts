using UnityEngine;

namespace CaringFailures
{
    /// <summary>最大スタミナ上限を増加させるサプリメント効果。</summary>
    [CreateAssetMenu(menuName = "CaringFailures/Items/Supplement/MaxStaminaIncrease", fileName = "MaxStaminaIncrease")]
    public class MaxStaminaIncreaseEffect : SupplementEffect
    {
        [Tooltip("増加させる最大スタミナ量")]
        [SerializeField] private float _increaseAmount = 10f;

        public override void Apply(PlayerStats stats)
        {
            stats.IncreaseMaxStamina(_increaseAmount);
            Debug.Log($"[Supplement] 最大スタミナ +{_increaseAmount} → {stats.MaxStamina}");
        }
    }
}
