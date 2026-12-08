using Cysharp.Threading.Tasks;
using System.Threading;

namespace CaringFailures
{
    /// <summary>
    /// 居眠り中に触られて、怒って起きる。
    /// その場で立ち止まって怒り覚醒（WakeUp_angry）を再生し、再生し終えたら基本ステートへ戻る。
    ///
    /// 待機ステートへすぐ戻すと、起きる動きの途中で次の行動が決まって歩き出し（足が止まったまま滑る）、
    /// 攻撃などのトリガーにも叫びを奪われるため、再生し終えるまでこのステートに留める。
    /// 叫ぶ区間で首をプレイヤーへ向けるのはクリップの AnimationEvent（StillHumanNeckAimRig）が行う。
    /// </summary>
    public class StillHumanAngryWakeUpState : CaringTargetState
    {
        private readonly StillHumanBehaviour _behaviour;
        private CancellationTokenSource _cts;

        public StillHumanAngryWakeUpState(CaringTargetStateMachine stateMachine, StillHumanBehaviour behaviour)
            : base(stateMachine)
        {
            _behaviour = behaviour;
        }

        public override void Enter()
        {
            _behaviour.StopMovement();

            // 注視は Head を制約するため、残っていると叫びの頭の動き（キーフレーム）を上書きしてしまう
            _behaviour.LookAtRig?.StopLooking();

            _behaviour.Visuals.SetTrigger(StillHumanAnimHashes.Action_AngryWakeUp);

            _cts = CreateStateCancellation();
            WaitForWakeUpAsync(_cts.Token).Forget();
        }

        public override void Exit()
        {
            _cts?.Cancel();
            _cts?.Dispose();
            _cts = null;

            // 叫びの途中で別の行動へ切り替わると、首を戻すイベントが来ないまま向きっぱなしになる
            _behaviour.NeckAimRig?.NeckAimEnd();
        }

        private async UniTaskVoid WaitForWakeUpAsync(CancellationToken ct)
        {
            // 遷移が無くて入れなかった場合も、起きたまま固まらないよう行動へ戻る
            await _behaviour.Visuals.WaitBaseLayerStateAsync(StillHumanAnimHashes.State_AngryWakeUp, "WakeUp_angry", ct);
            StateMachine.ChangeState(_behaviour.DefaultState);
        }
    }
}
