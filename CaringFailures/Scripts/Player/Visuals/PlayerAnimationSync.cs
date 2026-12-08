using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// PlayerControllerの移動結果（Rigidbodyの水平速度）を毎フレーム読み取り、
    /// AnimatorのVelocityX/VelocityZ/SprintへBlendTree用の値を送信する。
    /// PlayerController自体は変更しない（横に添えるだけの独立コンポーネント）。
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    [RequireComponent(typeof(PlayerVisuals))]
    [RequireComponent(typeof(PlayerInputReceiver))]
    public class PlayerAnimationSync : MonoBehaviour
    {
        [SerializeField] private PlayerLocomotion _playerController;
        [SerializeField] private PlayerStunReceiver _stunReceiver;

        private Rigidbody _rigidbody;
        private PlayerVisuals _visuals;
        private PlayerInputReceiver _input;

        private void Awake()
        {
            _rigidbody = GetComponent<Rigidbody>();
            _visuals = GetComponent<PlayerVisuals>();
            _input = GetComponent<PlayerInputReceiver>();
            if (_playerController == null) _playerController = GetComponent<PlayerLocomotion>();
            if (_stunReceiver == null) _stunReceiver = GetComponent<PlayerStunReceiver>();
        }

        private void Update()
        {
            // スタン（ラグドール）中はAnyStateがStunを優先するため送信不要。
            // 将来の負荷軽減と意図の明確化のため明示的にスキップする。
            if (_stunReceiver != null && _stunReceiver.IsStunned) return;

            bool isSprinting = _input.sprint && _input.move != Vector2.zero;
            float maxSpeed = isSprinting ? _playerController.SprintSpeed : _playerController.MoveSpeed;

            // ワールド速度をプレイヤーのローカル空間に変換し、最大速度で-1~1に正規化する。
            // PlayerLocomotion.Move()側でSpeedChangeRateによる加減速が既に適用されているため、
            // ここで追加の補間（SmoothDamp等）は行わない。
            Vector3 localVelocity = transform.InverseTransformDirection(_rigidbody.linearVelocity);
            float x = Mathf.Clamp(localVelocity.x / Mathf.Max(0.01f, maxSpeed), -1f, 1f);
            float z = Mathf.Clamp(localVelocity.z / Mathf.Max(0.01f, maxSpeed), -1f, 1f);

            _visuals.SetFloat(PlayerAnimHashes.VelocityX, x);
            _visuals.SetFloat(PlayerAnimHashes.VelocityZ, z);
            _visuals.SetBool(PlayerAnimHashes.Sprint, isSprinting);
        }
    }
}
