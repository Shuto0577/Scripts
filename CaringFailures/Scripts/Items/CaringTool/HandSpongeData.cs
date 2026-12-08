using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// 手袋スポンジ：これを使って汚れを落とすと哀が5減少する。
    /// </summary>
    [CreateAssetMenu(menuName = "CaringFailures/Items/CaringTool/HandSponge", fileName = "NewHandSponge")]
    public class HandSpongeData : CaringToolData
    {
        [Tooltip("汚れを落とすたびに減少する哀の量")]
        [SerializeField] private float _sorrowDecrease = 5f;

        /// <summary>手にはめて洗うため、洗っている間は撫でているのと同じ扱いになる</summary>
        public override bool CountsAsStroke => true;

        public override void OnCleaned(BaseCaringTargetBehaviour monster, float cleanedAmount)
        {
            if (monster != null)
                monster.Parameters.AddParameter(ParameterType.Sorrow, -_sorrowDecrease, ParameterChangeCause.CaringTool);
        }
    }
}
