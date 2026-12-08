using UnityEngine;

namespace CaringFailures
{
    /// <summary>体力を即時回復するサプリメント効果。</summary>
    [CreateAssetMenu(menuName = "CaringFailures/Items/Supplement/HealthRecovery", fileName = "HealthRecovery")]
    public class HealthRecoveryEffect : SupplementEffect
    {
        [Tooltip("回復する体力量")]
        [SerializeField] private float _recoveryAmount = 30f;

        public override void Apply(PlayerStats stats)
        {
            stats.RecoverHealth(_recoveryAmount);
            Debug.Log($"[Supplement] 体力 +{_recoveryAmount} → {stats.CurrentHealth}");
        }
    }
}
