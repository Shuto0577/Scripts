using Cysharp.Threading.Tasks;
using System.Threading;
using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// 不満度Maxになった瞬間の叫び。世話対象の種類によらず共通。
    ///
    /// その場で立ち止まり、首だけをプレイヤーへ向けて叫ぶ（Base Layer の GameOver_Start）。
    /// 体は回さない（叫びながら向き直りすぎると不自然なため）。
    /// 叫びのアニメーションを再生し終えたら、BaseCaringTargetBehaviour.StartGameOverPursuit で追跡へ移る。
    ///
    /// 叫びの間はアニメーションを演出用にロックする。ロックしないと、状態異常の表情（AnyState 遷移）や
    /// 撫でる等の反応に叫びを奪われる。ステートも呼び出し側でロックされ、他の行動は割り込めない。
    /// </summary>
    public class CaringTargetGameOverStartState : CaringTargetState
    {
        /// <summary>毎フレーム延長する注視時間（秒）</summary>
        private const float LookRefreshDuration = 0.5f;

        private readonly BaseCaringTargetBehaviour _behaviour;
        private CancellationTokenSource _cts;

        public CaringTargetGameOverStartState(CaringTargetStateMachine stateMachine, BaseCaringTargetBehaviour behaviour)
            : base(stateMachine)
        {
            _behaviour = behaviour;
        }

        public override void Enter()
        {
            _behaviour.StopMovement();
            _behaviour.Visuals.LockForPerformance();
            _behaviour.Visuals.SetPerformanceTrigger(CommonAnimHashes.GameOver_MaxDissatisfaction);

            _cts = CreateStateCancellation();
            ScreamThenPursueAsync(_cts.Token).Forget();
        }

        public override void Update()
        {
            _behaviour.LookAtPlayer(LookRefreshDuration, lockTarget: true);
        }

        public override void Exit()
        {
            _cts?.Cancel();
            _cts?.Dispose();
            _cts = null;
        }

        private async UniTaskVoid ScreamThenPursueAsync(CancellationToken ct)
        {
            CaringTargetVisuals visuals = _behaviour.Visuals;
            int screamState = CommonAnimHashes.State_GameOverStart;

            // 遷移が無くて入れなかった場合は、叫ばずに追跡へ移る
            await visuals.WaitBaseLayerStateAsync(screamState, "GameOver_Start", ct);

            // 叫びから抜ける遷移が無いと、叫び終わりの姿勢のまま歩き出してしまうため、通常の待機（歩き）へ戻す
            if (visuals.IsBaseLayerPlaying(screamState, out _)) visuals.PlayPerformanceBaseIdle();

            _behaviour.StartGameOverPursuit();
        }
    }
}
