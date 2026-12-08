using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// マカ：楽をMaxにし、ルンルンが付与される。
    /// Max値は CaringTargetParameters.SetParameterToMax 経由で取得するため、
    /// 将来Max値が変動する設計になっても数値のズレは発生しない。
    /// </summary>
    [CreateAssetMenu(menuName = "CaringFailures/Items/Medicine/Maca", fileName = "NewMaca")]
    public class MacaMedicine : MedicineEffect
    {
        public override void Apply(BaseCaringTargetBehaviour target)
        {
            target.Parameters.SetParameterToMax(ParameterType.Fun, ParameterChangeCause.Medicine);
        }
    }
}
