using UnityEngine;

namespace CaringFailures
{
    public class StillHumanEruptionState : CaringTargetState
    {
        private const float LOOK_REFRESH_DURATION = 0.5f; // 毎フレーム延長する注視時間

        private readonly StillHumanBehaviour _behaviour;

        public StillHumanEruptionState(CaringTargetStateMachine sm, StillHumanBehaviour behaviour) : base(sm)
        {
            _behaviour = behaviour;
        }

        public override void Enter()
        {
            // 追跡中は相手を見据える
            _behaviour.LookAtPlayer(LOOK_REFRESH_DURATION, lockTarget: true);
        }

        public override void Update()
        {
            if (_behaviour.TargetPlayer == null) return;

            // プレイヤーがお世話部屋の外に出たら追跡を解除する
            if (!_behaviour.IsPlayerOnCareRoomNavMesh())
            {
                StateMachine.ChangeState(_behaviour.DefaultState);
                return;
            }

            _behaviour.MoveTo(_behaviour.TargetPlayer.transform.position);
            _behaviour.LookAtPlayer(LOOK_REFRESH_DURATION);

            if (_behaviour.IsPlayerInRange())
            {
                StateMachine.ChangeState(_behaviour.PunchState);
            }
        }

        public override void Exit()
        {
            _behaviour.StopMovement();
        }
    }
}
