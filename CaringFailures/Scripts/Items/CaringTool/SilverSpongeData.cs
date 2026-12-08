using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// 銀のスポンジ：これで汚れを落とすと不満度以外のランダムなパラメータが
    /// 10~50の値でランダムに上昇か減少する。
    /// </summary>
    [CreateAssetMenu(menuName = "CaringFailures/Items/CaringTool/SilverSponge", fileName = "NewSilverSponge")]
    public class SilverSpongeData : CaringToolData
    {
        private static readonly ParameterType[] RandomTargets =
        {
            ParameterType.Joy,
            ParameterType.Anger,
            ParameterType.Sorrow,
            ParameterType.Fun,
            ParameterType.Cleanliness,
            ParameterType.Fullness,
        };

        public override void OnCleaned(BaseCaringTargetBehaviour monster, float cleanedAmount)
        {
            if (monster == null) return;

            ParameterType target = RandomTargets[Random.Range(0, RandomTargets.Length)];
            float amount = Random.Range(10f, 50f);
            if (Random.value < 0.5f) amount = -amount;

            monster.Parameters.AddParameter(target, amount, ParameterChangeCause.CaringTool);
        }
    }
}
