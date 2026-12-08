using Cysharp.Threading.Tasks;
using System;
using System.Threading;
using UnityEngine;

namespace CaringFailures
{
    public class StillHumanIdleState : CaringTargetState
    {
        private readonly StillHumanBehaviour _behaviour;
        private CancellationTokenSource _cts;

        public StillHumanIdleState(CaringTargetStateMachine sm, StillHumanBehaviour behaviour) : base(sm)
        {
            _behaviour = behaviour;
        }

        public override void Enter()
        {
            // 待機中は絶対に位置を動かさない（歩くステート以外で移動しないための徹底）
            _behaviour.StopMovement();

            _cts = CreateStateCancellation();
            WaitAndDetermineNextState(_cts.Token).Forget();
        }

        public override void Update()
        {
            // 待機中に見つめたい相手が首の届かない位置にいれば、その場で体ごと振り向く
            _behaviour.TurnBodyTowardLookTarget();
        }

        public override void Exit()
        {
            _cts?.Cancel();
            _cts?.Dispose();
            _cts = null;
        }

        private async UniTaskVoid WaitAndDetermineNextState(CancellationToken ct)
        {
            float waitTime = UnityEngine.Random.Range(2f, 5f);
            await UniTask.Delay(TimeSpan.FromSeconds(waitTime), cancellationToken: ct);
            if (ct.IsCancellationRequested) return;

            // 全身の仕草が待機時間より長いと、仕草の途中で歩き出して床を滑るため、終わるまで待つ
            await UniTask.WaitWhile(() => _behaviour.IsPlayingBodyGesture, cancellationToken: ct);
            if (ct.IsCancellationRequested) return;

            _behaviour.DetermineNextState();
        }
    }
}
