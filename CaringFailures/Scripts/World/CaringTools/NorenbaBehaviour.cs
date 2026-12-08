using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace CaringFailures
{
    /// <summary>
    /// ノレンバ：部屋に置いてスイッチを入れるとゴミ（食い散らかしのゴミ・破壊の破片）を自動で吸い込む（ほぼルンバ）。
    /// 世話対象が追いかけたり、じっと見つめたり、殴ったりする可能性があり、殴られると楽が上がる。
    /// アイテム案.md では世話道具系に分類される。
    ///
    /// 世話対象からの反応は IPlayTarget として遊ぶステート（StillHumanToyPlayState）に任せる。
    /// 首だけ向ける方式では、待機・歩行の都合ですぐ視線が外れ「見てすぐやめる」動きになっていたため、
    /// 遊び道具と同じく「反応している時間」を持たせ、その間は追う・見つめる・殴るを続けさせる。
    ///
    /// 移動は NavMeshAgent が行うため、Rigidbody は動かない設定（ItemPhysicsSetup の Static）にすること。
    /// 動く Rigidbody と併用すると、物理と Agent が位置を奪い合って床に沈んだり跳ねたりする。
    /// </summary>
    [RequireComponent(typeof(NavMeshAgent))]
    public class NorenbaBehaviour : BaseCaringToolBehaviour, IPlayTarget
    {
        [Header("掃除")]
        [Tooltip("ゴミを探す範囲の半径（m）")]
        [SerializeField] private float _searchRadius = 15f;

        [Tooltip("ゴミを探し直す間隔（秒）。毎フレーム探すと重い")]
        [SerializeField] private float _searchInterval = 1f;

        [Tooltip("吸い込み範囲の半分の幅（m）。足元のこの範囲（箱形）に当たり判定が少しでも入ったゴミは、" +
                 "狙っていない物も大きい物もすべて吸う。NavMesh は化け物の体の大きさの分だけ壁や家具から離れているため、" +
                 "小さいと壁際・角のゴミに届かない")]
        [SerializeField] private float _collectRadius = 0.7f;

        [Tooltip("吸い込み範囲の高さ（m）。床にあるゴミだけを吸う（家具の上のゴミは吸わない）。" +
                 "床からこれより高い所にあるゴミは、届かないので狙わない")]
        [SerializeField] private float _collectHeight = 0.4f;

        [Tooltip("1つのゴミを追いかけ続ける時間の上限（秒）。過ぎても吸えなければ諦めて別のゴミを探す")]
        [SerializeField] private float _giveUpSeconds = 8f;

        [Tooltip("諦めたゴミを狙い直さない時間（秒）")]
        [SerializeField] private float _ignoreSeconds = 30f;

        [Header("巡回（ゴミが無い間）")]
        [Tooltip("次の行き先までの距離の最大（m）。置かれた部屋（NavMesh のエリア）からは出ない")]
        [SerializeField] private float _wanderRadius = 4f;

        [Tooltip("行き先がこの距離（m）まで近づいたら次の行き先を出す。着く前に出すので減速せず走り続ける")]
        [SerializeField] private float _wanderLookAhead = 1f;

        [Tooltip("次の行き先を、今向いている方向から左右何度までの中で選ぶか。小さいほど振り返らずなめらかに進む")]
        [SerializeField, Range(10f, 180f)] private float _wanderTurnAngle = 70f;

        [Header("よける（プレイヤー・化け物・壊れていない物）")]
        [SerializeField] private NorenbaObstacleSensor _obstacleSensor = new NorenbaObstacleSensor();

        [Tooltip("回り込む地点へ向かう時間の上限（秒）。着く前でも、これを過ぎたら元の動き（巡回・ゴミ追い）に戻る")]
        [SerializeField, Min(0.1f)] private float _avoidSeconds = 1.5f;

        [Tooltip("回り込むとき、相手の端からどれだけ離れて通るか（m）")]
        [SerializeField, Min(0.05f)] private float _avoidClearance = 0.4f;

        [Header("世話対象の反応")]
        [Tooltip("世話対象に殴られたときの楽の上昇量")]
        [SerializeField] private float _funIncreaseOnHit = 10f;

        [Tooltip("世話対象が反応し始めてから、反応し続ける時間の最小値（秒）")]
        [SerializeField] private float _reactionDurationMin = 6f;

        [Tooltip("反応し続ける時間の最大値（秒）")]
        [SerializeField] private float _reactionDurationMax = 12f;

        [Tooltip("反応の仕方の配分。重みの比で抽選する")]
        [SerializeField] private ToyPlayActionWeight[] _reactionActions =
        {
            new ToyPlayActionWeight(ToyPlayAction.Chase, 0.4f),
            new ToyPlayActionWeight(ToyPlayAction.StareInPlace, 0.35f),
            new ToyPlayActionWeight(ToyPlayAction.Strike, 0.25f),
        };

        private static readonly Collider[] SearchBuffer = new Collider[128];
        private static readonly Collider[] SuctionBuffer = new Collider[32];

        /// <summary>届くかを道筋の計算で確かめるゴミの数の上限。近い順に確かめる。全部計算すると重いため</summary>
        private const int MaxReachabilityChecks = 6;

        /// <summary>動いているゴミを追うとき、行き先を出し直すずれ（m）。毎フレーム出し直すと道筋の計算が追いつかない</summary>
        private const float RepathDistance = 0.3f;

        /// <summary>巡回先を探す試行回数。壁際などで NavMesh 上の点が見つからないことがあるため数回試す</summary>
        private const int WanderPickAttempts = 5;

        private NavMeshAgent _agent;
        private NavMeshPath _path;
        private IVacuumable _targetTrash;
        private Component _targetTrashObject;
        private float _nextSearchTime;
        private float _chaseStartTime;
        private Vector3 _lastDestination;
        private readonly Dictionary<Component, float> _ignoredUntil = new Dictionary<Component, float>();
        private readonly List<(Component collider, IVacuumable trash, float distance)> _candidates =
            new List<(Component, IVacuumable, float)>();

        /// <summary>置かれた所の NavMesh のエリア。巡回もゴミ探しもこのエリアの中だけで行う（別の部屋へ出ていかない）</summary>
        private int _homeAreaMask = NavMesh.AllAreas;
        private bool _isWandering;
        private Rigidbody _body;

        /// <summary>この時刻までは、よけるための行き先へ向かい、巡回・ゴミ追いを止める</summary>
        private float _avoidUntil;

        protected override void Awake()
        {
            base.Awake();
            _agent = GetComponent<NavMeshAgent>();
            _path = new NavMeshPath();
            _body = GetComponent<Rigidbody>();
            IgnoreDebrisContacts();
        }

        /// <summary>
        /// 破片とぶつからないようにする。ぶつかると、大きい破片は吸い込み範囲に入る前に押し出されてしまう。
        /// 吸い込み範囲の判定（重なりの問い合わせ）は、ぶつかる・ぶつからないの設定に関係なく破片を見つける。
        /// </summary>
        private void IgnoreDebrisContacts()
        {
            int debrisLayer = LayerMask.NameToLayer(DebrisPiece.DebrisLayerName);
            if (debrisLayer < 0)
            {

                Debug.LogError($"[NorenbaBehaviour] レイヤー「{DebrisPiece.DebrisLayerName}」が無いため、破片を押し出してしまう。", this);
                return;
            }

            var body = GetComponent<Rigidbody>();
            if (body != null) body.excludeLayers = body.excludeLayers.value | (1 << debrisLayer);
        }

        /// <summary>
        /// 拾われて手に持たれている間は、このコンポーネントごと無効化される（HeldItemMount）。
        /// Agent まで止めないと、持ち上げたはずの本体が NavMesh 上へ引き戻される。
        /// </summary>
        protected override void OnEnable()
        {
            base.OnEnable();
            _agent.enabled = true;
            ClearTarget();
            _isWandering = false;

            // 置き直した場所の部屋を新しい持ち場にする
            _homeAreaMask = NavMesh.SamplePosition(transform.position, out NavMeshHit hit, 1f, NavMesh.AllAreas)
                ? hit.mask
                : NavMesh.AllAreas;
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            if (_agent != null) _agent.enabled = false;
        }

        private void Update()
        {
            if (!_agent.isOnNavMesh) return;

            // スイッチが切れている・壊れている間は掃除しない。追いかけていたゴミへの移動もやめる
            if (!IsRunning)
            {
                if (_agent.hasPath) _agent.ResetPath();
                ClearTarget();
                _isWandering = false;
                return;
            }

            SuckUpNearbyTrash();
            if (UpdateAvoidance()) return;
            DropTargetIfHopeless();

            if (_targetTrashObject == null && Time.time >= _nextSearchTime)
            {
                _nextSearchTime = Time.time + _searchInterval;
                FindNearestReachableTrash();
            }

            if (_targetTrashObject == null)
            {
                Wander();
                return;
            }

            ChaseTarget();
        }

        /// <summary>
        /// 狙っているゴミが無くなった（吸われた・ゴミ袋で回収された）か、追いかけても吸えないまま時間が過ぎたら狙いを外す。
        /// 時間切れのゴミはしばらく狙い直さない。外さないと、届かないゴミの前でいつまでも止まり続ける。
        /// </summary>
        private void DropTargetIfHopeless()
        {
            if (_targetTrashObject == null) return;

            if (!_targetTrashObject.gameObject.activeInHierarchy)
            {
                ClearTarget();
                return;
            }

            if (Time.time - _chaseStartTime < _giveUpSeconds) return;

            Debug.Log($"[NorenbaBehaviour] {_giveUpSeconds:0}秒追っても吸えなかったため、{_targetTrashObject.name} を" +
                      $"{_ignoreSeconds:0}秒あきらめる。", _targetTrashObject);
            _ignoredUntil[_targetTrashObject] = Time.time + _ignoreSeconds;
            ClearTarget();
            if (_agent.hasPath) _agent.ResetPath();
        }

        /// <summary>狙ったゴミへ向かう。吸い込むのは SuckUpNearbyTrash（範囲に入ったら吸う）が受け持つ。</summary>
        private void ChaseTarget()
        {
            // ゴミの上では止まりたいので減速を有効にする（巡回中は切っている）
            _agent.autoBraking = true;

            Vector3 trashPosition = _targetTrash.Position;
            if ((trashPosition - _lastDestination).sqrMagnitude > RepathDistance * RepathDistance)
            {
                _agent.SetDestination(trashPosition);
                _lastDestination = trashPosition;
            }
        }

        /// <summary>
        /// 足元の吸い込み範囲（箱形）に当たり判定が入ったゴミを、狙っているかどうかに関係なくすべて吸う。
        /// ゴミの中心で判定すると、大きい破片は端が触れていても中心が遠くて吸えず、
        /// 狙った1個しか吸わないと、通り道にあるゴミを素通りする（ルンバらしくない）。
        /// </summary>
        private void SuckUpNearbyTrash()
        {
            var halfExtents = new Vector3(_collectRadius, _collectHeight * 0.5f, _collectRadius);

            Vector3 center = transform.position + Vector3.up * (_collectHeight * 0.5f);
            int count = Physics.OverlapBoxNonAlloc(center, halfExtents, SuctionBuffer, transform.rotation,
                ~0, QueryTriggerInteraction.Collide);

            for (int i = 0; i < count; i++)
            {
                // 親は辿らない。破片は壊れた元オブジェクトの子なので、親の役割まで拾ってしまう（DebrisPiece 参照）
                if (!SuctionBuffer[i].TryGetComponent(out IVacuumable trash)) continue;

                // 1つのゴミが当たり判定を複数持つことがあるため、吸い終わった（無効になった）物は飛ばす
                var trashObject = trash as Component;
                if (trashObject == null || !trashObject.gameObject.activeInHierarchy) continue;

                trash.CollectByVacuum();
            }
        }

        private void ClearTarget()
        {
            _targetTrash = null;
            _targetTrashObject = null;
        }

        /// <summary>
        /// ゴミが無い間は持ち場の部屋を走り回る（ルンバのように止まらない）。
        /// 着いてから次を出すと、そのたびに減速・停止・振り向きが入ってガクガクするため、
        /// 行き先の手前で次の行き先を出し、減速も切っておく。行き先は今向いている方向を優先して選ぶ。
        /// </summary>
        private void Wander()
        {
            _agent.autoBraking = false;
            if (_agent.pathPending) return;

            bool nearDestination = !_agent.hasPath || _agent.remainingDistance <= _wanderLookAhead;
            if (_isWandering && !nearDestination) return;

            if (!TryPickWanderPoint(out Vector3 point)) return;

            _agent.SetDestination(point);
            _lastDestination = point;
            _isWandering = true;
        }

        /// <summary>
        /// 前方にプレイヤー・化け物・壊れていない物が来たら、相手の横を回り込む地点へ向かう。
        /// 着いたら（または時間切れで）元の動きに戻り、そのまま先へ進む。よけている間は true を返し、巡回・ゴミ追いを止める。
        /// 反対側へ引き返すよけ方は不自然なため、進む向きは変えずに横へずれるだけにしている。
        /// </summary>
        private bool UpdateAvoidance()
        {
            if (Time.time < _avoidUntil)
            {
                bool arrived = !_agent.pathPending && (!_agent.hasPath || _agent.remainingDistance <= 0.2f);
                if (!arrived) return true;
                _avoidUntil = 0f;
            }

            if (!_obstacleSensor.TryFindObstacleAhead(transform, _body, out var obstacle)) return false;

            _agent.autoBraking = false;
            _isWandering = false;
            // よけ終わったら、狙っていたゴミへの行き先を出し直させる
            _lastDestination = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
            _avoidUntil = Time.time + _avoidSeconds;

            if (TryPickSidestepPoint(obstacle, out Vector3 sidestep))
            {
                _agent.SetDestination(sidestep);
            }
            else
            {
                // 両横とも塞がっている（壁と相手に挟まれた）ときは、その場で止まって相手が動くのを待つ
                _agent.ResetPath();
            }
            return true;
        }

        /// <summary>
        /// 相手の横を通る地点を選ぶ。相手が進む向きの右寄りにいれば左側、左寄りにいれば右側を先に試し、
        /// 行けなければ反対の横を試す。地点は、進む向きに沿っては相手の真横、横へは相手の幅＋余裕だけずらした所。
        /// </summary>
        private bool TryPickSidestepPoint(NorenbaObstacleSensor.Obstacle obstacle, out Vector3 point)
        {

            Vector3 forward = transform.forward;
            forward.y = 0f;
            if (forward.sqrMagnitude < 0.0001f) forward = Vector3.forward;
            forward.Normalize();

            Vector3 right = Vector3.Cross(Vector3.up, forward);

            Vector3 toCenter = obstacle.Center - transform.position;
            toCenter.y = 0f;
            float along = Mathf.Max(0f, Vector3.Dot(toCenter, forward));
            float lateral = Vector3.Dot(toCenter, right);
            float preferredSide = lateral > 0f ? -1f : 1f;
            float sideOffset = obstacle.HalfWidth + _avoidClearance;

            for (int attempt = 0; attempt < 2; attempt++)
            {
                float side = attempt == 0 ? preferredSide : -preferredSide;

                Vector3 candidate = transform.position + forward * along + right * (lateral + side * sideOffset);
                if (!NavMesh.SamplePosition(candidate, out NavMeshHit hit, 0.5f, _homeAreaMask)) continue;
                if (!HasCompletePath(hit.position)) continue;

                point = hit.position;
                return true;
            }

            point = default;
            return false;
        }

        /// <summary>
        /// 次の行き先を選ぶ。前方（左右 _wanderTurnAngle 度以内）を先に試し、壁際で前に行き先が無ければ全方向から選ぶ。
        /// 近すぎるとすぐ次を出すことになるため、半径の半分より遠い所を選ぶ。
        /// </summary>

        /// <summary>指定した向き（左右 spreadDegrees 度のばらつき）の、距離 minDistance〜maxDistance にある行ける点を探す</summary>
        private bool TryPickPointToward(Vector3 direction, float spreadDegrees, float minDistance, float maxDistance,
            out Vector3 point)
        {
            for (int i = 0; i < WanderPickAttempts; i++)
            {

                Vector3 rotated = Quaternion.Euler(0f, Random.Range(-spreadDegrees, spreadDegrees), 0f) * direction;

                Vector3 candidate = transform.position + rotated * Random.Range(minDistance, maxDistance);
                if (!NavMesh.SamplePosition(candidate, out NavMeshHit hit, 1f, _homeAreaMask)) continue;
                if (!HasCompletePath(hit.position)) continue;

                point = hit.position;
                return true;
            }

            point = default;
            return false;
        }

        private bool TryPickWanderPoint(out Vector3 point)
        {

            Vector3 forward = transform.forward;
            forward.y = 0f;
            if (forward.sqrMagnitude < 0.0001f) forward = Vector3.forward;
            forward.Normalize();

            float minDistance = _wanderRadius * 0.5f;
            return TryPickPointToward(forward, _wanderTurnAngle, minDistance, _wanderRadius, out point) ||
                   TryPickPointToward(forward, 180f, minDistance, _wanderRadius, out point);
        }

        /// <summary>
        /// 近い順に、届くゴミを探す。届かないゴミ（家具の上・持ち場の部屋の外・道が無い所）は狙わない。
        /// 届くかは道筋の計算で確かめるため、近い物から数個だけ調べる。
        /// </summary>
        private void FindNearestReachableTrash()
        {
            int count = Physics.OverlapSphereNonAlloc(transform.position, _searchRadius, SearchBuffer,
                ~0, QueryTriggerInteraction.Collide);

            _candidates.Clear();
            for (int i = 0; i < count; i++)
            {
                // 親は辿らない。破片は壊れた元オブジェクトの子なので、親の役割まで拾ってしまう（DebrisPiece 参照）
                if (!SearchBuffer[i].TryGetComponent(out IVacuumable trash)) continue;

                // 1つのゴミが当たり判定を複数持つことがあるため、当たり判定ではなくゴミ自体で見分ける
                var trashObject = trash as Component;
                if (trashObject == null || IsIgnored(trashObject) || ContainsCandidate(trashObject)) continue;

                _candidates.Add((trashObject, trash, (trash.Position - transform.position).sqrMagnitude));
            }

            _candidates.Sort((a, b) => a.distance.CompareTo(b.distance));

            for (int i = 0; i < _candidates.Count && i < MaxReachabilityChecks; i++)
            {
                if (!IsReachable(_candidates[i].trash.Position)) continue;

                _targetTrash = _candidates[i].trash;
                _targetTrashObject = _candidates[i].collider;
                _chaseStartTime = Time.time;

                Debug.Log($"[NorenbaBehaviour] ゴミ {_targetTrashObject.name} を狙う" +
                          $"（距離 {Mathf.Sqrt(_candidates[i].distance):0.0}m）。", _targetTrashObject);
                // 次の ChaseTarget で必ず行き先を出すため、届かない位置にしておく
                _lastDestination = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
                _isWandering = false;
                return;
            }
        }

        private bool ContainsCandidate(Component trashObject)
        {
            foreach (var candidate in _candidates)
            {
                if (candidate.collider == trashObject) return true;
            }
            return false;
        }

        private bool IsIgnored(Component trashObject)
        {
            if (!_ignoredUntil.TryGetValue(trashObject, out float until)) return false;
            if (Time.time < until) return true;

            _ignoredUntil.Remove(trashObject);
            return false;
        }

        /// <summary>
        /// ゴミの真下（吸い込める高さの差以内）に持ち場の NavMesh があり、そこまでの道筋が途切れずにつながっているか。
        /// </summary>
        private bool IsReachable(Vector3 trashPosition)
        {
            // 吸い込める範囲（水平 _collectRadius・高さ _collectHeight）を包む球で、いちばん近い NavMesh 上の点を探す。
            // 高さだけで探すと、壁際・家具の脇（NavMesh が化け物の体の分だけ離れている所）のゴミがすべて届かない扱いになる
            float searchRadius = Mathf.Sqrt(_collectRadius * _collectRadius + _collectHeight * _collectHeight);
            if (!NavMesh.SamplePosition(trashPosition, out NavMeshHit hit, searchRadius, _homeAreaMask)) return false;

            Vector3 offset = hit.position - trashPosition;
            if (Mathf.Abs(offset.y) > _collectHeight) return false;
            offset.y = 0f;
            if (offset.sqrMagnitude > _collectRadius * _collectRadius) return false;

            return HasCompletePath(hit.position);
        }

        private bool HasCompletePath(Vector3 destination) =>
            NavMesh.CalculatePath(transform.position, destination, _homeAreaMask, _path) &&
            _path.status == NavMeshPathStatus.PathComplete;

        public override bool CanTargetReact => true;

        public override void OnHitByMonster(BaseCaringTargetBehaviour attacker)
        {
            base.OnHitByMonster(attacker);

            // 性格やメランコリーによる補正は ApplyPlayEffect が掛ける
            attacker?.ApplyPlayEffect(ParameterType.Fun, _funIncreaseOnHit);
        }

        // --- IPlayTarget（世話対象の反応） ---

        public Transform PlayFocus => transform;

        /// <summary>掃除は置いた部屋で続けるが、化け物が反応するのはお世話部屋の中にいる間だけ</summary>
        public bool CanPlay => isActiveAndEnabled && !IsBroken && IsInCareRoom;

        /// <summary>反応するかどうかは世話対象側の確率（Caring Tool Reaction Probability）で決めるため、こちらでは絞らない</summary>
        public float AutonomousPlayProbability => 1f;

        public float PickPlayDuration() => Random.Range(_reactionDurationMin, _reactionDurationMax);

        public ToyPlayAction PickPlayAction() => ToyPlayActionWeight.Pick(_reactionActions);

        public void OnPlayTick(BaseCaringTargetBehaviour target, ToyPlayAction action, float deltaTime)
        {
            // 見つめる・追いかけるだけでは効果は無い。殴られたときの効果は OnHitByMonster が出す
        }

        private void OnValidate()
        {
            _searchRadius = Mathf.Max(0.5f, _searchRadius);
            _searchInterval = Mathf.Max(0.1f, _searchInterval);
            _collectRadius = Mathf.Max(0.05f, _collectRadius);
            _collectHeight = Mathf.Max(0.05f, _collectHeight);
            _giveUpSeconds = Mathf.Max(1f, _giveUpSeconds);
            _ignoreSeconds = Mathf.Max(0f, _ignoreSeconds);
            _wanderRadius = Mathf.Max(0.5f, _wanderRadius);
            _wanderLookAhead = Mathf.Max(0.1f, _wanderLookAhead);
            _reactionDurationMin = Mathf.Max(0f, _reactionDurationMin);
            _reactionDurationMax = Mathf.Max(_reactionDurationMin, _reactionDurationMax);
        }
    }
}
