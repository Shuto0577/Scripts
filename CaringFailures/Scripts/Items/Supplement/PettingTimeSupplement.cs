using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// pet^2 サプリメント：撫での良い効果を得られる時間が10%増加する。重複可能。
    /// </summary>
    [CreateAssetMenu(menuName = "CaringFailures/Items/Supplement/PettingTimeIncrease")]
    public class PettingTimeSupplement : SupplementEffect
    {
        [Tooltip("撫で効果時間乗数の増加量（0.1 = 10%増加）")]
        [SerializeField] private float _multiplierIncrease = 0.1f;

        public override void Apply(PlayerStats stats)
        {
            if (stats == null) return;
            stats.PettingTimeMultiplier += _multiplierIncrease;
            Debug.Log($"[Supplement] 撫で効果時間乗数が {stats.PettingTimeMultiplier} に増加");
        }
    }
}
