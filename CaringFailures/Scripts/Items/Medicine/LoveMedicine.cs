using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// L.O.V.E.：喜をMaxにさせ、不満度を100減少させる。
    /// Max値は CaringTargetParameters.SetParameterToMax 経由で取得するため、
    /// 将来Max値が変動する設計になっても数値のズレは発生しない。
    /// </summary>
    [CreateAssetMenu(menuName = "CaringFailures/Items/Medicine/Love", fileName = "NewLove")]
    public class LoveMedicine : MedicineEffect
    {
        [Tooltip("減少させる不満度の量")]
        [SerializeField] private float _dissatisfactionDecrease = 100f;

        public override void Apply(BaseCaringTargetBehaviour target)
        {
            target.Parameters.SetParameterToMax(ParameterType.Joy, ParameterChangeCause.Medicine);
            target.Parameters.AddParameter(ParameterType.Dissatisfaction, -_dissatisfactionDecrease, ParameterChangeCause.Medicine);
        }
    }
}
