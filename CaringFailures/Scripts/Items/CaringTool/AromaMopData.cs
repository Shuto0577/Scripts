using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// アロマモップ：部屋の汚れを落とすたびに、怒が5減少する。
    /// </summary>
    [CreateAssetMenu(menuName = "CaringFailures/Items/CaringTool/AromaMop", fileName = "NewAromaMop")]
    public class AromaMopData : CaringToolData
    {
        [Tooltip("汚れを落とすたびに減少する怒の量")]
        [SerializeField] private float _angerDecrease = 5f;

        public override void OnCleaned(BaseCaringTargetBehaviour monster, float cleanedAmount)
        {
            if (monster != null)
                monster.Parameters.AddParameter(ParameterType.Anger, -_angerDecrease, ParameterChangeCause.CaringTool);
        }
    }
}
