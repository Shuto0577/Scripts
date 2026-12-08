using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// ステロイド：受けるダメージを5%だけ軽減する。重複可能（購入するたびに加算される）。
    /// </summary>
    [CreateAssetMenu(menuName = "CaringFailures/Items/Supplement/DamageReduction")]
    public class DamageReductionEffect : SupplementEffect
    {
        [SerializeField] private float _reductionRate = 0.05f;

        public override void Apply(PlayerStats stats) => stats.DamageReductionRate += _reductionRate;
    }
}
