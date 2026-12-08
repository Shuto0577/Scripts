using Cysharp.Threading.Tasks;
using System.Threading;

namespace CaringFailures
{
    /// <summary>
    /// 排泄ステート。排泄のアニメーションを再生し終えるまでその場に留まる。
    /// 排泄物の生成は、出るコマに置いたアニメーションイベント（StillHumanBehaviour.ExcrementDrop）が行う。
    /// 再生の途中で歩き出すと、排泄の動きのまま床を滑り、出るコマより前に次の行動へ切られることもあるため、最後まで待つ。
    /// </summary>
    public class StillHumanExcreteState : CaringTargetTimedActionState
    {
        public StillHumanExcreteState(CaringTargetStateMachine sm, StillHumanBehaviour behaviour)
            : base(sm, behaviour)
        {
        }

        protected override void OnActionStart()
        {
            Behaviour.Visuals.SetTrigger(CommonAnimHashes.Action_Excrete);
        }

        protected override async UniTask WaitForActionEndAsync(CancellationToken ct)
        {
            await Behaviour.Visuals.WaitBaseLayerStateAsync(CommonAnimHashes.State_Excrete, "Excrete", ct);
        }
    }
}
