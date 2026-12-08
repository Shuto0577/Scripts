using Cysharp.Threading.Tasks;
using System;
using System.Threading;

namespace CaringFailures
{
    /// <summary>
    /// 居眠りステート。一定時間後に自然覚醒し、寝不足も同時に解除する。
    ///
    /// プレイヤーによって強制的に起こされた場合は StillHumanInteractable 側で
    /// 居眠りが解除され、怒り覚醒（StillHumanAngryWakeUpState）へ遷移させられるため、
    /// このステートの待機はキャンセルされ自然覚醒は発生しない。
    /// </summary>
    public class StillHumanNappingState : CaringTargetTimedActionState
    {
        private const float NAPPING_DURATION = 15f; // 居眠りの継続時間（秒）。眠りのアニメーションはループするため、長さは遊びの都合で決める

        public StillHumanNappingState(CaringTargetStateMachine sm, StillHumanBehaviour behaviour)
            : base(sm, behaviour)
        {
        }

        protected override void OnActionStart()
        {
            // デバッグパネル等でステートだけ直接切り替えられた場合も、寝ている間の見た目（IsSleep）と
            // 触ると起きる判定が効くよう、居眠りを付ける（付いていれば何も起きない）
            Behaviour.StatusController.AddStatus(StatusType.Napping);
            Behaviour.Visuals.SetTrigger(StillHumanAnimHashes.Action_FallAsleep);
        }

        protected override UniTask WaitForActionEndAsync(CancellationToken ct)
        {
            return UniTask.Delay(TimeSpan.FromSeconds(NAPPING_DURATION), cancellationToken: ct);
        }

        protected override void OnActionComplete()
        {
            Behaviour.StatusController.RemoveStatus(StatusType.Napping);
            Behaviour.StatusController.RemoveStatus(StatusType.SleepDeprived);
        }
    }
}
