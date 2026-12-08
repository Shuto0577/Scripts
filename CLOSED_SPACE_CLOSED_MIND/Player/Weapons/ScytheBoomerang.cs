using System;
using UnityEngine;
using UnityEngine.Assertions;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 投げた鎌(ブーメラン)の飛行。まっすぐ最大距離まで飛び、手元(戻り先 Transform)へ追尾して戻る。
    /// 行きで障害物に当たった場合はその場で折り返す。
    ///
    /// ダメージは同じ GameObject の <see cref="PlayerMeleeHitbox"/> に任せる。
    /// 行きと帰りの開始時にそれぞれ EnableHitbox して当たり済みリストを空にするため、
    /// 同じ敵には行きで1回・帰りで1回ヒットする。
    /// </summary>
    [RequireComponent(typeof(PlayerMeleeHitbox))]
    public class ScytheBoomerang : MonoBehaviour
    {
        private enum Phase
        {
            Idle,
            Outbound,
            Returning,
        }

        [Header("飛行")]
        [Tooltip("投げてから折り返すまでの最大距離(m)")]
        [SerializeField]
        private float _maxDistance = 10f;

        [Tooltip("投げた瞬間の速度(m/秒)。折り返し地点に近づくほど減速する")]
        [SerializeField]
        private float _outboundSpeed = 20f;

        [Tooltip(
            "折り返し地点での速度(行きの速度に対する割合 0〜1)。小さいほど折り返しで溜めが出る"
        )]
        [SerializeField]
        [Range(0.05f, 1f)]
        private float _apexSpeedRatio = 0.25f;

        [Tooltip("帰りの最高速度(m/秒)")]
        [SerializeField]
        private float _returnSpeed = 12f;

        [Tooltip(
            "折り返してから帰りの最高速度に達するまでの時間(秒)。折り返し地点の速度から徐々に加速する"
        )]
        [SerializeField]
        private float _returnAccelerationTime = 0.6f;

        [Tooltip("戻り先にこの距離(m)まで近づいたら受け取ったとみなす")]
        [SerializeField]
        private float _catchDistance = 0.5f;

        [Header("障害物")]
        [Tooltip("行きでこのレイヤーに当たったら折り返す(Ground / Obstacle 等)")]
        [SerializeField]
        private LayerMask _obstacleLayer;

        [Tooltip("障害物判定の太さ(半径 m)")]
        [SerializeField]
        private float _obstacleProbeRadius = 0.3f;

        [Header("見た目の回転")]
        [Tooltip(
            "回転させるオブジェクト(モデルの親など。ルートでもよい)。行き・帰りとも回し続ける"
        )]
        [SerializeField]
        private Transform _spinRoot;

        [Tooltip("回転軸(_spinRoot のローカル)")]
        [SerializeField]
        private Vector3 _spinAxis = Vector3.up;

        [Tooltip("回転速度(度/秒)")]
        [SerializeField]
        private float _spinSpeed = 1080f;

        [Header("軌跡")]
        [Tooltip(
            "飛行中の軌跡(子のパーティクルごと再生する)。投げた瞬間に再生し、受け取りで消す。"
                + "刃先(回転軸から最も遠い点)に置いた ThrowTrail を割り当てる"
        )]
        [SerializeField]
        private ParticleSystem _trail;

        [Header("音(敵に当たった音は同じ GameObject の PlayerMeleeHitbox に割り当てる)")]
        [Tooltip("飛んでいる間鳴り続ける音。ループする素材を使う")]
        [SerializeField]
        private SoundCue _flightLoopSound;

        [Tooltip("行きで障害物に当たって折り返した時の音")]
        [SerializeField]
        private SoundCue _obstacleHitSound;

        [Tooltip("手元に戻って受け止めた時の音。武器切替等で強制的に回収した場合は鳴らさない")]
        [SerializeField]
        private SoundCue _catchSound;

        private PlayerMeleeHitbox _hitbox;
        private LoopingSound _flightLoop;
        private MeshRenderer[] _modelRenderers;
        private Phase _phase = Phase.Idle;
        private Vector3 _direction;
        private float _traveled;
        private float _returnElapsed;
        private Transform _returnTarget;

        private float ApexSpeed => _outboundSpeed * _apexSpeedRatio;

        /// <summary>手元に戻って受け取られたときに通知。</summary>
        public event Action Caught;

        public bool IsFlying => _phase != Phase.Idle;

        private void Awake()
        {
            _hitbox = GetComponent<PlayerMeleeHitbox>();
            _flightLoop = new LoopingSound(gameObject);
            _modelRenderers = GetComponentsInChildren<MeshRenderer>(true);
            Assert.IsNotNull(_spinRoot, $"{name}: 回転させるモデル(_spinRoot)が未設定です");
            Assert.IsNotNull(_trail, $"{name}: 軌跡(_trail)が未設定です");

            SetModelVisible(false);
            _trail.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        /// <summary>
        /// 投げたプレイヤーを設定する(ダメージ計算に使う)。
        /// この投擲体はプレイヤーの階層の外に置かれるため、攻撃判定は親から持ち主を辿れない。
        /// </summary>
        public void SetOwner(PlayerStatus owner) => _hitbox.SetOwner(owner);

        /// <param name="safePoint">
        /// 障害物の手前側にあることが確実な点(プレイヤーの軸上など)。ここから <paramref name="origin"/> までに
        /// 障害物があれば、その手前から飛び始めてすぐ折り返す。
        /// </param>
        /// <param name="origin">投げ始めの位置。</param>
        /// <param name="direction">行きの進行方向(正規化済み)。</param>
        /// <param name="returnTarget">戻り先。移動する手元を毎フレーム追う。</param>
        public void Launch(
            Vector3 safePoint,
            Vector3 origin,
            Vector3 direction,
            Transform returnTarget
        )
        {
            // SphereCast は始点で重なっている障害物を検出しないため、手元が壁にめり込んだ位置から
            // 飛ばすと壁をすり抜ける。壁の手前側から手元までの間を先に調べておく
            bool isOriginBlocked = TryFindObstacleBetween(
                safePoint,
                origin,
                out Vector3 blockedPoint
            );
            Vector3 startPosition = isOriginBlocked ? blockedPoint : origin;

            // 前回の残像が古い位置から繋がらないようクリアしてから新しい位置へ移す
            _trail.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            transform.SetPositionAndRotation(startPosition, Quaternion.LookRotation(direction));
            _direction = direction;
            _returnTarget = returnTarget;
            _traveled = 0f;
            _phase = Phase.Outbound;

            SetModelVisible(true);
            _trail.Play(true);
            _hitbox.EnableHitbox();
            _flightLoop.Play(_flightLoopSound, this);

            if (isOriginBlocked)
                BounceOffObstacle();
        }

        /// <summary>
        /// <paramref name="from"/> から <paramref name="to"/> までに障害物があれば、ぶつかる直前の位置を返す。
        /// </summary>
        private bool TryFindObstacleBetween(Vector3 from, Vector3 to, out Vector3 blockedPoint)
        {
            Vector3 offset = to - from;
            float distance = offset.magnitude;
            blockedPoint = to;
            if (distance <= Mathf.Epsilon)
                return false;

            Vector3 direction = offset / distance;
            if (
                !Physics.SphereCast(
                    from,
                    _obstacleProbeRadius,
                    direction,
                    out RaycastHit hit,
                    distance,
                    _obstacleLayer,
                    QueryTriggerInteraction.Ignore
                )
            )
                return false;

            blockedPoint = from + direction * hit.distance;
            return true;
        }

        /// <summary>飛行中なら即座に受け取り扱いにする(武器切替・破棄時の後始末用)。</summary>
        public void ForceCatch()
        {
            if (IsFlying)
                Catch(clearTrailImmediately: true);
        }

        private void Update()
        {
            if (!IsFlying)
                return;

            switch (_phase)
            {
                case Phase.Outbound:
                    UpdateOutbound();
                    break;
                case Phase.Returning:
                    UpdateReturning();
                    break;
            }

            if (IsFlying)
                _spinRoot.Rotate(_spinAxis, _spinSpeed * Time.deltaTime, Space.Self);
        }

        private void UpdateOutbound()
        {
            // 折り返し地点に近づくほど減速する(ブーメランらしい「溜め」)
            float progress = Mathf.Clamp01(_traveled / _maxDistance);
            float speed = Mathf.Lerp(_outboundSpeed, ApexSpeed, progress);
            float step = speed * Time.deltaTime;

            bool hitObstacle = Physics.SphereCast(
                transform.position,
                _obstacleProbeRadius,
                _direction,
                out _,
                step,
                _obstacleLayer,
                QueryTriggerInteraction.Ignore
            );
            if (hitObstacle)
            {
                BounceOffObstacle();
                return;
            }

            transform.position += _direction * step;
            _traveled += step;

            if (_traveled >= _maxDistance)
                BeginReturn();
        }

        private void UpdateReturning()
        {
            // 折り返し地点の速度から、帰りの最高速度まで徐々に加速する
            _returnElapsed += Time.deltaTime;
            float t =
                _returnAccelerationTime > 0f
                    ? Mathf.Clamp01(_returnElapsed / _returnAccelerationTime)
                    : 1f;
            float speed = Mathf.Lerp(ApexSpeed, _returnSpeed, t);

            // 向き(回転)は書き換えない。書き換えると見た目の回転(_spinRoot)が打ち消される
            Vector3 target = _returnTarget.position;
            transform.position = Vector3.MoveTowards(
                transform.position,
                target,
                speed * Time.deltaTime
            );

            if (Vector3.Distance(transform.position, target) <= _catchDistance)
            {
                GameAudio.PlaySe(_catchSound, target, this);
                Catch();
            }
        }

        private void BounceOffObstacle()
        {
            GameAudio.PlaySe(_obstacleHitSound, transform.position, this);
            BeginReturn();
        }

        private void BeginReturn()
        {
            _phase = Phase.Returning;
            _returnElapsed = 0f;
            // 当たり済みリストを空にし、行きで当たった敵にも帰りでもう1回当たるようにする
            _hitbox.EnableHitbox();
        }

        private void Catch(bool clearTrailImmediately = false)
        {
            _phase = Phase.Idle;
            _hitbox.DisableHitbox();
            // GameObject ごと非アクティブにすると残っている軌跡まで一瞬で消えるため、
            // 鎌のメッシュだけを隠して放出を止め、残った軌跡は寿命で自然に消えさせる
            SetModelVisible(false);
            _trail.Stop(
                true,
                clearTrailImmediately
                    ? ParticleSystemStopBehavior.StopEmittingAndClear
                    : ParticleSystemStopBehavior.StopEmitting
            );
            _flightLoop.StopImmediately();
            Caught?.Invoke();
        }

        private void SetModelVisible(bool visible)
        {
            foreach (MeshRenderer renderer in _modelRenderers)
                renderer.enabled = visible;
        }
    }
}
