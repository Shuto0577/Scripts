using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.AI;

namespace CaringFailures
{
    /// <summary>
    /// 不満度Maxになった化け物が、プレイヤーを捕まえるまで追い続けるステート。
    ///
    /// 世話時間とパラメータはこのステートに入る前に止めてあり、化け物の Area Mask は全エリアになっている
    /// （BaseCaringTargetBehaviour.BeginGameOver で叫んだ後、StillHumanBehaviour.OnGameOverPursuitStarting）。
    /// NavMesh への問い合わせは必ず ChaseQueryFilter で行う。
    /// ステートはロックされ、捕まえるまで他の行動へは移らない。
    ///
    /// 【追い方】毎フレーム、次の順で決める。移動はすべて NavMeshAgent に任せ、NavMesh の外は歩かない。
    ///   1. NavMesh でプレイヤーの所までつながっている → 歩く（壁に穴が開いていれば、経路はその穴を通る）
    ///   2. 隔てる壁（PartitionWall）に塞がれている → 壁のうちプレイヤーに近い所の前まで歩き、殴って一撃で貫通させる
    ///   3. それ以外（棚の上など、NavMesh でつながらない所にいる）→ NavMesh の上で一番近い所まで寄る
    /// 隔てる壁は区画ごとの NavMeshObstacle（Carve）で常に塞がれていて、殴って穴を開けた区画だけが通れる。
    ///
    /// 捕まえたら StillHumanBehaviour.OnPlayerCaught で殺害演出へ渡し、このステートは止まったまま待つ。
    /// </summary>
    public class StillHumanGameOverChaseState : CaringTargetState
    {
        private const float LOOK_REFRESH_DURATION = 0.5f;   // 毎フレーム延長する注視時間（秒）
        private const float ARRIVE_RANGE = 0.4f;            // 目指す点に着いたとみなす距離（水平, m）
        private const float CATCH_MAX_HEIGHT_GAP = 1.5f;    // 捕まえられる高さの差（m）。棚の上などは捕まえない
        private const float CHASE_STOPPING_DISTANCE = 0.3f; // 追跡中の Agent の停止距離（m）

        /// <summary>
        /// 目指す点の近くの NavMesh を探す半径（m）。棚の上のプレイヤーでも下の床が見つかるよう、
        /// 捕まえられる高さの差（CATCH_MAX_HEIGHT_GAP）より広くする
        /// </summary>
        private const float NAV_SAMPLE_RADIUS = 2.0f;

        /// <summary>
        /// 殴るときに立つ位置の、NavMesh の縁からの余裕（m）。
        /// 壁の前の NavMesh は、区画の NavMeshObstacle から Agent の半径だけ削られている。
        /// 壁の中心から「Agent の半径＋これ」だけ離れた所に立てば、必ず NavMesh の上になる
        /// </summary>
        private const float WALL_STAND_MARGIN = 0.3f;

        /// <summary>
        /// 攻撃クリップで腕の当たり判定が出るコマのイベント。このコマで壁を貫通させる。
        /// 追跡中は AttackHitResolver を止めているため、イベントの受け取りではなく、クリップに置かれた時刻を読んで合わせる
        /// </summary>
        private const string SwingHitEventName = "BeginHitWindow";

        private const string AttackStateName = "攻撃（Punch / Stabbing / Sweep）";

        private readonly StillHumanBehaviour _behaviour;
        private readonly NavMeshPath _path = new NavMeshPath();
        private CancellationTokenSource _cts;
        private AttackHitResolver _attackHitResolver;
        private float _savedStoppingDistance;

        public StillHumanGameOverChaseState(CaringTargetStateMachine sm, StillHumanBehaviour behaviour) : base(sm)
        {
            _behaviour = behaviour;
        }

        public override void Enter()
        {
            // 普段の停止距離（1.5m）のままだと、目指す点のかなり手前で止まってしまう。
            // 捕まえる判定は距離で別に行うので、追跡中はぎりぎりまで寄らせる
            _savedStoppingDistance = _behaviour.Agent.stoppingDistance;
            _behaviour.Agent.stoppingDistance = CHASE_STOPPING_DISTANCE;

            // 壁を殴る間や、追いついた勢いで腕が当たっても、ダメージ・スタンを与えない。
            // ゲームオーバーは捕まえた後の演出で迎えさせる（体力0で即暗転させない）
            _attackHitResolver = _behaviour.GetComponent<AttackHitResolver>();
            if (_attackHitResolver != null) _attackHitResolver.enabled = false;

            _cts = CreateStateCancellation();
            ChaseAsync(_cts.Token).Forget();
        }

        public override void Exit()
        {
            _cts?.Cancel();
            _cts?.Dispose();
            _cts = null;

            if (_attackHitResolver != null) _attackHitResolver.enabled = true;
            _behaviour.Agent.stoppingDistance = _savedStoppingDistance;
            _behaviour.WalkAnimationSpeedOverride = null;
            _behaviour.StopMovement();
        }

        private async UniTaskVoid ChaseAsync(CancellationToken ct)
        {
            PlayerStats player = _behaviour.TargetPlayer;
            if (player == null)
            {
                Debug.LogError($"[{_behaviour.name}] 追うプレイヤーが不明なため、ゲームオーバーの追跡ができない。", _behaviour);
                return;
            }

            while (!ct.IsCancellationRequested)
            {
                // デバッグの「捕獲演出だけ再生」で、追いつく前に捕まえた扱いになった場合
                if (_behaviour.HasCaughtPlayer)
                {
                    _behaviour.StopMovement();
                    _behaviour.WalkAnimationSpeedOverride = 0f;
                    return;
                }

                Vector3 playerPosition = player.transform.position;

                if (CanCatch(playerPosition))
                {
                    Catch();
                    return;
                }

                _behaviour.LookAtPlayer(LOOK_REFRESH_DURATION, lockTarget: true);

                if (await DecideAndMoveAsync(playerPosition, ct)) continue;

                await UniTask.Yield(PlayerLoopTiming.Update, ct);
            }
        }

        /// <summary>
        /// このフレームの動きを決めて実行する。壁を殴った（時間を使った）ときは true を返す。
        /// </summary>
        private async UniTask<bool> DecideAndMoveAsync(Vector3 playerPosition, CancellationToken ct)
        {
            // 1. NavMesh でつながっていれば歩く
            if (TryFindRoute(playerPosition, out Vector3 playerNavPoint))
            {
                _behaviour.MoveTo(playerNavPoint, _behaviour.GameOverChaseSpeed);
                return false;
            }

            // 2. 隔てる壁に塞がれていれば、プレイヤーに近い所の前まで歩いて殴る
            PartitionWall wall = PartitionWall.FindSeparating(_behaviour.transform.position, playerPosition);
            if (wall != null)
            {
                wall.GetBreakPoints(_behaviour.transform.position, playerPosition, _behaviour.Agent.radius + WALL_STAND_MARGIN,
                    out Vector3 standPoint, out Vector3 hitPoint);

                if (!TryFindRoute(standPoint, out Vector3 standNavPoint))
                {
                    Debug.LogError($"[{_behaviour.name}] 隔てる壁の前（殴る位置）まで NavMesh でつながっていない。" +
                                   "壁の下の床に NavMesh Modifier が付いているか、NavMesh を焼き直したかを確認すること。", wall);
                    return false;
                }

                if (HorizontalDistance(standNavPoint) <= ARRIVE_RANGE)
                {
                    await SmashWallAsync(wall, hitPoint, ct);
                    return true;
                }

                _behaviour.MoveTo(standNavPoint, _behaviour.GameOverChaseSpeed);
                return false;
            }

            // 3. NavMesh でつながらない所にいる。Agent は経路の途中の一番近い所まで歩く
            if (NavMesh.SamplePosition(playerPosition, out NavMeshHit hit, NAV_SAMPLE_RADIUS, _behaviour.ChaseQueryFilter))
                _behaviour.MoveTo(hit.position, _behaviour.GameOverChaseSpeed);
            return false;
        }

        /// <summary>今いる所から target の近くの NavMesh まで、経路が最後までつながっているか。</summary>
        private bool TryFindRoute(Vector3 target, out Vector3 navPoint)
        {
            navPoint = target;
            NavMeshQueryFilter filter = _behaviour.ChaseQueryFilter;

            if (!NavMesh.SamplePosition(target, out NavMeshHit hit, NAV_SAMPLE_RADIUS, filter)) return false;
            navPoint = hit.position;

            if (!NavMesh.CalculatePath(_behaviour.transform.position, navPoint, filter, _path)) return false;
            return _path.status == NavMeshPathStatus.PathComplete;
        }

        /// <summary>
        /// 手が届くか。水平距離だけで見ると、壁越しや棚の上のプレイヤーまで捕まえてしまうため、
        /// 高さの差と、間に（穴の開いていない）隔てる壁が無いことも確かめる。
        /// </summary>
        private bool CanCatch(Vector3 playerPosition)
        {
            if (Mathf.Abs(playerPosition.y - _behaviour.transform.position.y) > CATCH_MAX_HEIGHT_GAP) return false;
            if (HorizontalDistance(playerPosition) > _behaviour.GameOverCatchRange) return false;

            return !PartitionWall.AnyBlocks(ChestPosition, playerPosition + Vector3.up);
        }

        // ---------------- 壁を壊す ----------------

        /// <summary>
        /// 壁を殴り、腕が届くコマ（攻撃クリップの BeginHitWindow）で貫通させ、振り終えるまで待つ。
        /// 振りの途中で追跡へ戻ると、振り終わりの姿勢のまま歩き出して足が滑る。
        /// </summary>
        private async UniTask SmashWallAsync(PartitionWall wall, Vector3 hitPoint, CancellationToken ct)
        {
            _behaviour.StopMovement();

            _behaviour.FaceTarget(hitPoint, instant: true);
            _behaviour.LookAt(wall.transform, LOOK_REFRESH_DURATION, lockTarget: true);
            int attackState = _behaviour.PlayAttackAnimation();

            // StillHumanBehaviour が StillHumanVisuals を必須にしている
            var visuals = (StillHumanVisuals)_behaviour.Visuals;
            float hitTime = -1f;
            bool hasBroken = false;

            bool hasPlayed = await visuals.WaitBaseLayerStateAsync(attackState, AttackStateName, ct, normalizedTime =>
            {
                _behaviour.LookAt(wall.transform, LOOK_REFRESH_DURATION, lockTarget: true);
                if (hasBroken) return;

                if (hitTime < 0f && !visuals.TryGetPlayingEventTime(attackState, SwingHitEventName, out hitTime))
                {
                    hitTime = -1f;
                    return;
                }

                if (normalizedTime < hitTime) return;

                BreakWall(wall, hitPoint);
                hasBroken = true;
            });

            // 追跡が止まらないよう、腕が届くコマが分からなくても穴は開ける
            if (!hasBroken)
            {
                // 攻撃のステートに入れなかったときは、そのエラーを WaitBaseLayerStateAsync が出している
                if (hasPlayed && hitTime < 0f)
                {
                    Debug.LogError($"[{_behaviour.name}] 攻撃クリップに {SwingHitEventName} イベントが無いため、" +
                                   "壁を割る瞬間が分からない。振り終えてから壁を割った。", _behaviour);
                }

                BreakWall(wall, hitPoint);
            }
        }

        /// <summary>殴った所を一撃で貫通させる</summary>
        private void BreakWall(PartitionWall wall, Vector3 hitPoint)
        {
            Vector3 direction = hitPoint - _behaviour.transform.position;
            direction.y = 0f;
            if (!wall.BreakAt(hitPoint, direction.sqrMagnitude > 0.0001f ? direction.normalized : _behaviour.transform.forward))
            {
                Debug.LogError($"[{_behaviour.name}] 隔てる壁を殴ったが穴が開かなかった。壁の設定（Quick Destruction のベイク）を確認すること。", wall);
            }
        }

        private void Catch()
        {
            _behaviour.StopMovement();
            _behaviour.WalkAnimationSpeedOverride = 0f;
            _behaviour.FacePlayer();
            _behaviour.OnPlayerCaught();
        }

        private float HorizontalDistance(Vector3 point)
        {
            Vector3 offset = point - _behaviour.transform.position;
            offset.y = 0f;
            return offset.magnitude;
        }

        /// <summary>壁越しかどうかを調べる線の始点。足元だと床の段差に当たるため、胸の高さから引く</summary>
        private Vector3 ChestPosition => _behaviour.transform.position + Vector3.up;
    }
}
