using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// ヘルシーフード：食べてもステータス「デブ」になる値を超えない。
    /// 種族データ（CaringTargetSpeciesData）のデブ付与閾値を動的に参照するため、
    /// 世話対象の種類が変わっても閾値がずれない。
    /// </summary>
    [CreateAssetMenu(menuName = "CaringFailures/Items/Food/HealthyFood", fileName = "NewHealthyFood")]
    public class HealthyFoodData : FoodData
    {
        [Tooltip("デブ閾値ちょうどにしないための余裕（閾値からこの分だけ手前で止める）")]
        [SerializeField] private float _thresholdMargin = 0.01f;

        public override float GetFullnessGain(BaseCaringTargetBehaviour monster, float fillRatio)
        {
            float gain = base.GetFullnessGain(monster, fillRatio);

            var species = monster.Parameters.SpeciesData;
            if (species == null) return gain;

            float current = monster.Parameters.GetParameter(ParameterType.Fullness);
            float maxAllowed = species.FatThreshold - _thresholdMargin;

            if (current + gain > maxAllowed)
            {
                gain = Mathf.Max(0f, maxAllowed - current);
            }

            return gain;
        }
    }
}
