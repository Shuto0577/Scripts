using UnityEngine;
using UnityEngine.Serialization;

namespace CaringFailures
{
    /// <summary>
    /// プレイヤーの体の動きの音（足音・ジャンプ・着地・スタン中に壁へぶつかる音）。プレイヤーのルートに付ける。
    /// 足音・ジャンプ・着地は、足元の床の材質（FootstepSurface）で音を変える。
    ///
    /// 足音はアニメーションイベントではなく、歩いた距離で鳴らす。
    /// プレイヤーの歩きは Blend Tree で複数のクリップを混ぜており、イベントが重なったり抜けたりするため。
    /// 一人称視点では足と音のずれは見えないので、距離で鳴らす方が確実で、走ると間隔が詰まるのも自然に出る。
    /// </summary>
    [RequireComponent(typeof(PlayerLocomotion))]
    public class PlayerMovementSounds : MonoBehaviour
    {
        /// <summary>
        /// 1フレームでこれ（m）より大きく動いたら、歩いたのではなく瞬間移動（ジャンプスケアの立ち位置への移動など）とみなす。
        /// </summary>
        private const float TeleportThreshold = 1f;

        /// <summary>足元の床を探すとき、足元からどれだけ上から下へ調べるか（m）。段差の上り際でも床を拾えるよう少し上から始める</summary>
        private const float GroundProbeStartHeight = 0.5f;

        /// <summary>足元の床を探す長さ（m）</summary>
        private const float GroundProbeDistance = 1f;

        /// <summary>同じジャンプで跳ぶ処理が2回走っても、音は1回にするための間隔（秒）</summary>
        private const float JumpSoundInterval = 0.2f;

        [Header("足音（床の材質ごと。材質は床に付けた FootstepSurface で決まり、何も無ければ普通の床）")]
        [Tooltip("普通の床の足音")]
        [FormerlySerializedAs("_footstep")]
        [SerializeField] private SoundCue _floorFootstep;

        [Tooltip("金属の床の足音")]
        [SerializeField] private SoundCue _metalFootstep;

        [Tooltip("歩いているとき、何mごとに足音を鳴らすか")]
        [SerializeField, Min(0.1f)] private float _walkStride = 0.7f;

        [Tooltip("走っているとき、何mごとに足音を鳴らすか")]
        [SerializeField, Min(0.1f)] private float _sprintStride = 1.1f;

        [Header("ジャンプ・着地（足音と同じく床の材質ごと）")]
        [Tooltip("普通の床から跳んだときの音")]
        [FormerlySerializedAs("_jump")]
        [SerializeField] private SoundCue _floorJump;

        [Tooltip("金属の床から跳んだときの音")]
        [SerializeField] private SoundCue _metalJump;

        [Tooltip("普通の床に着地したときの音")]
        [FormerlySerializedAs("_land")]
        [SerializeField] private SoundCue _floorLand;

        [Tooltip("金属の床に着地したときの音")]
        [SerializeField] private SoundCue _metalLand;

        [Tooltip("この速さ（m/s）以上で落ちてきたときだけ着地音を鳴らす。小さな段差を降りるたびに鳴らないようにする")]
        [SerializeField, Min(0f)] private float _minLandingFallSpeed = 2f;

        [Header("スタン中に壁へぶつかる音")]
        [SerializeField] private SoundCue _stunWallImpact;

        [Tooltip("この速さ（m/s）以上でぶつかったときだけ鳴らす")]
        [SerializeField, Min(0f)] private float _minImpactSpeed = 1.5f;

        [Tooltip("この速さ（m/s）でぶつかると最大の音量になる")]
        [SerializeField, Min(0.1f)] private float _fullVolumeImpactSpeed = 6f;

        [Tooltip("続けて鳴らさない間隔（秒）。転がりながら何度も触れて連打にならないようにする")]
        [SerializeField, Min(0f)] private float _impactCooldown = 0.25f;

        /// <summary>弱くぶつかったときの音量の下限。小さすぎると鳴っていないのと同じになるため</summary>
        private const float MinImpactVolume = 0.3f;

        private PlayerLocomotion _locomotion;
        private Rigidbody _body;
        private Vector3 _lastPosition;
        private float _distanceSinceStep;
        private float _lastJumpSoundTime = float.NegativeInfinity;
        private float _lastImpactTime = float.NegativeInfinity;

        private void Awake()
        {
            _locomotion = GetComponent<PlayerLocomotion>();
            // PlayerLocomotion が Rigidbody を必須にしているため必ずある
            _body = GetComponent<Rigidbody>();
        }

        private void OnEnable()
        {
            _lastPosition = transform.position;
            _locomotion.Jumped += OnJumped;
            _locomotion.Landed += OnLanded;
        }

        private void OnDisable()
        {
            _locomotion.Jumped -= OnJumped;
            _locomotion.Landed -= OnLanded;
        }

        private void Update()
        {
            Vector3 position = transform.position;
            Vector3 delta = position - _lastPosition;
            _lastPosition = position;
            delta.y = 0f;

            float distance = delta.magnitude;
            if (distance > TeleportThreshold || !IsWalking())
            {
                _distanceSinceStep = 0f;
                return;
            }

            _distanceSinceStep += distance;
            if (_distanceSinceStep < CurrentStride()) return;

            _distanceSinceStep = 0f;
            SoundCue footstep = GroundSurface() == FootstepSurfaceType.Metal ? _metalFootstep : _floorFootstep;
            WorldSoundPlayer.Play(footstep, position, this);
        }

        private FootstepSurfaceType GroundSurface()
        {
            Vector3 origin = transform.position + Vector3.up * GroundProbeStartHeight;
            if (!Physics.Raycast(origin, Vector3.down, out RaycastHit hit, GroundProbeDistance,
                    _locomotion.GroundLayers, QueryTriggerInteraction.Ignore))
                return FootstepSurfaceType.Floor;

            return FootstepSurface.Of(hit.collider);
        }

        /// <summary>自分の足で歩いている間だけ足音を鳴らす（吹き飛ばされている・掴まれている間は鳴らさない）。</summary>
        private bool IsWalking()
            => _locomotion.Grounded && _locomotion.CanMoveNow && !_locomotion.IsLimp && !_locomotion.IsHeld;

        /// <summary>歩きと走りの間の速さなら、歩幅も間で決める。</summary>
        private float CurrentStride()
        {
            Vector3 velocity = _body.linearVelocity;
            velocity.y = 0f;
            float t = Mathf.InverseLerp(_locomotion.MoveSpeed, _locomotion.SprintSpeed, velocity.magnitude);
            return Mathf.Lerp(_walkStride, _sprintStride, t);
        }

        private void OnJumped()
        {
            if (Time.time - _lastJumpSoundTime < JumpSoundInterval) return;

            _lastJumpSoundTime = Time.time;
            SoundCue cue = GroundSurface() == FootstepSurfaceType.Metal ? _metalJump : _floorJump;
            WorldSoundPlayer.Play(cue, transform.position, this);
        }

        private void OnLanded(float fallSpeed)
        {
            _distanceSinceStep = 0f;
            if (fallSpeed < _minLandingFallSpeed) return;

            SoundCue cue = GroundSurface() == FootstepSurfaceType.Metal ? _metalLand : _floorLand;
            WorldSoundPlayer.Play(cue, transform.position, this);
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (!_locomotion.IsLimp) return;
            if (Time.time - _lastImpactTime < _impactCooldown) return;

            float speed = collision.relativeVelocity.magnitude;
            if (speed < _minImpactSpeed) return;
            if (!IsWallContact(collision)) return;

            _lastImpactTime = Time.time;
            float volume = Mathf.InverseLerp(_minImpactSpeed, _fullVolumeImpactSpeed, speed);
            WorldSoundPlayer.Play(_stunWallImpact, collision.GetContact(0).point, this, Mathf.Max(MinImpactVolume, volume));
        }

        /// <summary>
        /// 壁（ほぼ垂直な面）に当たったか。倒れて床に着いただけで鳴らさないため、
        /// 接触面の向きが横向きのものだけを壁とみなす。
        /// </summary>
        private static bool IsWallContact(Collision collision)
        {
            // 法線の上向き成分がこれ未満なら壁。0.5 は面の傾きがおよそ60度より急なもの
            const float MaxWallNormalUp = 0.5f;

            for (int i = 0; i < collision.contactCount; i++)
            {
                if (Mathf.Abs(collision.GetContact(i).normal.y) < MaxWallNormalUp) return true;
            }
            return false;
        }
    }
}
