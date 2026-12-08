using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// プロテイン：通常餌の2倍の満腹度を回復させるが、攻撃力が1.5倍になる。
    /// 排泄をしたら効果が消える（StillHumanExcreteStateでAttackDamageMultiplierをリセット）。
    /// </summary>
    [CreateAssetMenu(menuName = "CaringFailures/Items/Food/Protein", fileName = "NewProteinFood")]
    public class ProteinFoodData : FoodData
    {
        [Tooltip("満腹度回復量の倍率（通常の2倍）")]
        [SerializeField] private float _fullnessMultiplier = 2f;

        [Tooltip("食べた後の攻撃力倍率")]
        [SerializeField] private float _attackDamageMultiplier = 1.5f;

        public override float GetFullnessGain(BaseCaringTargetBehaviour monster, float fillRatio)
        {
            return base.GetFullnessGain(monster, fillRatio) * _fullnessMultiplier;
        }

        public override void OnEaten(BaseCaringTargetBehaviour monster)
        {
            monster.AttackDamageMultiplier = _attackDamageMultiplier;
            Debug.Log($"[ProteinFoodData] 攻撃力が{_attackDamageMultiplier}倍になった（排泄で解除）。");
        }
    }
}
