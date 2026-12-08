using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// プレイヤーが攻撃を受けた際の吹き飛ばし処理。
    ///
    /// 脱力中（スタン中）は、吹き飛ぶ初速と倒れ込む回転を一度だけ与え、その後は重力と衝突に任せる。
    /// 速度を書き込み続けると、転がる・跳ねる・壁で止まるといった物理らしい動きが消えるため。
    ///
    /// 脱力していないとき（スタンしない設定の攻撃など）は、PlayerLocomotion.Move が毎ステップ
    /// 水平速度を入力から上書きするため、一度押すだけでは打ち消されてしまう。
    /// その場合だけ、減衰させながら毎ステップ自分で速度を書き込む。
    /// [DefaultExecutionOrder] で PlayerLocomotion より後に走らせ、吹き飛ばし中はこちらを優先する。
    /// </summary>
    [DefaultExecutionOrder(1)]
    [RequireComponent(typeof(Rigidbody))]
    [RequireComponent(typeof(PlayerLocomotion))]
    public class KnockbackReceiver : MonoBehaviour
    {
        [Tooltip("吹き飛ばされた瞬間に体が浮く速さ（m/s）。0なら床を滑るだけになる")]
        [SerializeField] private float _liftSpeed = 2f;

        [Tooltip("脱力中に吹き飛ばされたとき、吹き飛ぶ向きへ倒れ込む回転の速さ（rad/s）")]
        [SerializeField] private float _tumbleSpin = 6f;

        [Tooltip("脱力していないときの吹き飛ばしの減衰（m/s を毎秒これだけ減らす）。大きいほど短く止まる")]
        [SerializeField] private float _decaySpeed = 10f;

        private Rigidbody _rigidbody;
        private PlayerLocomotion _locomotion;
        private Vector3 _knockbackVelocity;

        private bool IsSliding => _knockbackVelocity.sqrMagnitude > 0f;

        private void Awake()
        {
            _rigidbody = GetComponent<Rigidbody>();
            _locomotion = GetComponent<PlayerLocomotion>();
        }

        /// <summary>
        /// 吹き飛ばしを与える。スタンさせる場合は、先に脱力させてから呼ぶこと。
        /// </summary>
        /// <param name="direction">吹き飛ばす向き。高さ成分は無視する</param>
        /// <param name="speed">吹き飛ぶ初速（m/s）。質量に関係なくこの速さになる</param>
        public void ApplyKnockback(Vector3 direction, float speed)
        {
            direction.y = 0f;
            if (direction.sqrMagnitude < 0.0001f) direction = -transform.forward;
            direction.Normalize();

            Vector3 horizontal = direction * Mathf.Max(0f, speed);

            if (_locomotion.IsLimp)
            {
                _knockbackVelocity = Vector3.zero;
                _rigidbody.AddForce(horizontal + Vector3.up * _liftSpeed, ForceMode.VelocityChange);

                // 吹き飛ぶ向きへ倒れ込むように回す（進行方向に対して横向きの軸まわり）
                Vector3 tumbleAxis = Vector3.Cross(Vector3.up, direction);
                _rigidbody.AddTorque(tumbleAxis * _tumbleSpin, ForceMode.VelocityChange);
                return;
            }

            _knockbackVelocity = horizontal;
            Vector3 velocity = _rigidbody.linearVelocity;
            velocity.y = Mathf.Max(velocity.y, _liftSpeed);
            _rigidbody.linearVelocity = velocity;
        }

        private void FixedUpdate()
        {
            if (!IsSliding) return;

            // 途中で脱力した場合は物理に任せる
            if (_locomotion.IsLimp)
            {
                _knockbackVelocity = Vector3.zero;
                return;
            }

            _knockbackVelocity = Vector3.MoveTowards(_knockbackVelocity, Vector3.zero, _decaySpeed * Time.fixedDeltaTime);

            // 減衰しきったステップでは水平速度0を書き込んで止める（摩擦ゼロなので書かないと滑り続ける）
            float verticalSpeed = _rigidbody.linearVelocity.y;
            _rigidbody.linearVelocity = new Vector3(_knockbackVelocity.x, verticalSpeed, _knockbackVelocity.z);
        }

        private void OnValidate()
        {
            _liftSpeed = Mathf.Max(0f, _liftSpeed);
            _tumbleSpin = Mathf.Max(0f, _tumbleSpin);
            _decaySpeed = Mathf.Max(0.1f, _decaySpeed);
        }
    }
}
