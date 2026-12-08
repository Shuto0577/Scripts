using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// 演出中、プレイヤーを指定した円の内側から出られないようにする。
    ///
    /// 取り巻きの隙間を塞ぐためにコライダーを並べると、数と配置に結果が左右される。
    /// ここでは位置を直接押し戻すので、取り巻きが何体でも必ず内側に留まる。
    ///
    /// 押し戻しは FixedUpdate で行う。Update で Rigidbody の位置を書くと、
    /// 補間（Interpolate）が前後のフレームを繋いでしまい、縁で震えて見える。
    /// </summary>
    public class JumpscarePlayerConfiner : MonoBehaviour
    {
        [Tooltip("閉じ込める対象のプレイヤーの Rigidbody。未設定ならシーンから探す")]
        [SerializeField] private Rigidbody _playerRigidbody;

        private Vector3 _center;
        private float _radius;
        private bool _isActive;

        private void Awake()
        {
            if (_playerRigidbody != null) return;

            var locomotion = FindAnyObjectByType<PlayerLocomotion>();
            if (locomotion != null) _playerRigidbody = locomotion.GetComponent<Rigidbody>();

            if (_playerRigidbody == null)
            {
                Debug.LogError($"[{name}] プレイヤーの Rigidbody が見つからないため、行動範囲を制限できない。", this);
            }
        }

        /// <summary>指定した円の内側へプレイヤーを閉じ込めます。</summary>
        /// <param name="center">円の中心。高さは無視されます</param>
        /// <param name="radius">円の半径（メートル）</param>
        public void Begin(Vector3 center, float radius)
        {
            if (_playerRigidbody == null) return;

            _center = center;
            _radius = Mathf.Max(0.1f, radius);
            _isActive = true;
        }

        /// <summary>制限を解除します。</summary>
        public void End() => _isActive = false;

        private void FixedUpdate()
        {
            if (!_isActive) return;

            Vector3 position = _playerRigidbody.position;

            // 高さは制限しない。段差や落下まで巻き込むと、別の原因で動けなくなる
            Vector3 offset = position - _center;
            offset.y = 0f;

            if (offset.sqrMagnitude <= _radius * _radius) return;

            Vector3 outward = offset.normalized;

            Vector3 clamped = _center + outward * _radius;
            clamped.y = position.y;
            _playerRigidbody.position = clamped;

            // 外向きの速度を残すと、縁に押し付けたまま滑り続けて引っかかって見える
            Vector3 velocity = _playerRigidbody.linearVelocity;
            float outwardSpeed = Vector3.Dot(velocity, outward);
            if (outwardSpeed > 0f) _playerRigidbody.linearVelocity = velocity - outward * outwardSpeed;
        }
    }
}
