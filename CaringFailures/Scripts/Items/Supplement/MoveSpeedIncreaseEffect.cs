using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// カフェイン：走る速度が10%上昇し、スタミナが5%早く消費する。重複して使える。
    /// 重複時は乗算で積み上げる（例：2回使用で x1.1 x1.1）。歩く速さは変わらない。
    /// </summary>
    [CreateAssetMenu(menuName = "CaringFailures/Items/Supplement/MoveSpeedIncrease")]
    public class MoveSpeedIncreaseEffect : SupplementEffect
    {
        [SerializeField] private float _speedMultiplier = 1.1f;
        [SerializeField] private float _staminaDrainMultiplier = 1.05f;

        public override void Apply(PlayerStats stats)
        {
            var controller = stats.GetComponent<PlayerLocomotion>();
            if (controller != null)
                controller.SprintSpeedMultiplier *= _speedMultiplier;

            stats.StaminaDrainMultiplier *= _staminaDrainMultiplier;
            Debug.Log($"[Supplement] カフェイン: ダッシュの速さx{_speedMultiplier}, スタミナ消費x{_staminaDrainMultiplier}");
        }
    }
}
