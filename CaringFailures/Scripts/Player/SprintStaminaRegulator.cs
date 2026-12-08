using UnityEngine;

namespace CaringFailures
{
    [RequireComponent(typeof(PlayerStats))]
    [RequireComponent(typeof(PlayerInputReceiver))]
    public class SprintStaminaRegulator : MonoBehaviour
    {
        [SerializeField] private float _staminaDrainRate = 10f;
        [SerializeField] private float _staminaRecoveryRate = 5f;

        private PlayerStats _stats;
        private PlayerInputReceiver _input;

        private void Awake()
        {
            _stats = GetComponent<PlayerStats>();
            _input = GetComponent<PlayerInputReceiver>();
        }

        private void Update()
        {
            // move が zero のまま sprint を押しても立ち止まっている状態なのでスタミナは減らない
            bool isActuallySprinting = _input.sprint && _input.move != Vector2.zero;

            if (isActuallySprinting)
            {
                if (_stats.CurrentStamina > 0f)
                {
                    _stats.UseStamina(_staminaDrainRate * _stats.StaminaDrainMultiplier * Time.deltaTime);
                }
                else
                {
                    // スタミナ切れ。PlayerLocomotion 側でスプリント速度を参照する前にフラグを落とす
                    _input.SprintInput(false);
                }
            }
            else
            {
                _stats.RecoverStamina(_staminaRecoveryRate * Time.deltaTime);
            }
        }
    }
}
