using UnityEngine;
using UnityEngine.AI;

namespace CaringFailures
{
    public class StillHumanWanderState : CaringTargetState
    {
        private const float LOOK_REFRESH_DURATION = 0.5f; // 毎フレーム延長する注視時間

        private readonly StillHumanBehaviour _behaviour;
        private Vector3 _targetDestination;
        private bool _isFollowingPlayer;

        public StillHumanWanderState(CaringTargetStateMachine sm, StillHumanBehaviour behaviour) : base(sm)
        {
            _behaviour = behaviour;
        }

        public override void Enter()
        {
                        // 仕様：ランダム方向に歩く or プレイヤーについてくる
            _isFollowingPlayer = Random.value > 0.5f;

            if (_isFollowingPlayer && _behaviour.TargetPlayer != null)
            {
                _targetDestination = _behaviour.TargetPlayer.transform.position;
                _behaviour.MoveTo(_targetDestination);
            }
            else
            {
                Vector3 randomDir = Random.insideUnitSphere * 10f;
                randomDir += _behaviour.transform.position;
                
                // 行き先はお世話部屋の中に限る。ゲームオーバーの追跡用に隣の部屋にも NavMesh があるため、
                // 全エリアから選ぶと、壁の向こうを目指して壁際で立ち止まる
                if (NavMesh.SamplePosition(randomDir, out var hit, 10f, _behaviour.CareRoomQueryFilter(_behaviour.CareRoomAreaMask)))
                {
                    _targetDestination = hit.position;
                    _behaviour.MoveTo(_targetDestination);
                }
            }
        }

        public override void Update()
        {
            if (_isFollowingPlayer && _behaviour.TargetPlayer != null)
            {
                // プレイヤーが部屋を出たら追従をやめてIdleへ
                if (!_behaviour.IsPlayerOnCareRoomNavMesh())
                {
                    StateMachine.ChangeState(_behaviour.DefaultState);
                    return;
                }
                _behaviour.MoveTo(_behaviour.TargetPlayer.transform.position);

                // 追いかけている相手を見ないと、ついてくる行動に見えない
                _behaviour.LookAtPlayer(LOOK_REFRESH_DURATION);
            }

            // 目的地に到達（プレイヤー追従時は一定距離以内）したらIdleへ
            if (!_behaviour.Agent.pathPending && _behaviour.Agent.remainingDistance <= _behaviour.Agent.stoppingDistance)
            {
                // ついてきた相手のそばに着いたら、しばらく見つめる。
                // 歩いている間の注視は毎フレーム短く延長しているだけなので、何もしないと着いた瞬間に視線が切れる
                if (_isFollowingPlayer) _behaviour.GlanceAtPlayer();

                StateMachine.ChangeState(_behaviour.DefaultState);
            }
        }

        public override void Exit()
        {
            _behaviour.StopMovement();
        }
    }
}
