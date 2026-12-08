using Cysharp.Threading.Tasks;
using System.Threading;

namespace CaringFailures
{
    /// <summary>
    /// 「アニメーションを再生し、行動が終わったら基本ステートへ戻る」形の行動ステートの共通実装。
    /// 攻撃・小突き・排泄・居眠りなど、世話対象の単発行動はほぼこの形になるため、
    /// 待機とキャンセルの処理をここへまとめ、各行動は差分だけを書く。
    ///
    /// 行動の終わりは派生クラスが WaitForActionEndAsync で決める。
    /// アニメーションを再生し終えたら終わる行動は、再生したステートを待つ（クリップの長さをコードに直書きしないため）。
    ///
    /// 派生クラスは OnActionStart / WaitForActionEndAsync を実装し、OnActionComplete / OnActionEnd を必要な分だけ実装する。
    /// </summary>
    public abstract class CaringTargetTimedActionState : CaringTargetState
    {
        /// <summary>
        /// 毎フレーム延長する注視時間。行動が終われば延長が止まり、自然に視線が外れる。
        /// </summary>
        private const float LookRefreshDuration = 0.5f;

        protected readonly BaseCaringTargetBehaviour Behaviour;

        private readonly bool _facePlayerWhileActive;
        private CancellationTokenSource _cts;

        /// <param name="facePlayerWhileActive">
        /// 実行中プレイヤーへ向き直り続けるか。正面に当たり判定が出る攻撃や、
        /// 相手を掴む行動で true にする。
        /// </param>
        protected CaringTargetTimedActionState(CaringTargetStateMachine stateMachine, BaseCaringTargetBehaviour behaviour,
            bool facePlayerWhileActive = false) : base(stateMachine)
        {
            Behaviour = behaviour;
            _facePlayerWhileActive = facePlayerWhileActive;
        }

        public override void Enter()
        {
            Behaviour.StopMovement();
            OnActionStart();

            _cts = CreateStateCancellation();
            RunActionAsync(_cts.Token).Forget();
        }

        public override void Update()
        {
            if (!_facePlayerWhileActive) return;

            // 相手に向き直る行動は、視線も相手へ向けないと行動と食い違って見える
            Behaviour.FacePlayer();
            Behaviour.LookAtPlayer(LookRefreshDuration, lockTarget: true);
        }

        public override void Exit()
        {
            _cts?.Cancel();
            _cts?.Dispose();
            _cts = null;

            OnActionEnd();
        }

        /// <summary>ステートに入った瞬間の処理。アニメーションのトリガーなど。</summary>
        protected abstract void OnActionStart();

        /// <summary>
        /// 行動の終わりを待つ。アニメーションで終わる行動は再生したステートを、
        /// 遊びの都合で長さを決める行動（居眠り）はその秒数を待つ。
        /// 書き忘れると行動が即座に終わってしまうため、既定の実装は持たせない。
        /// </summary>
        protected abstract UniTask WaitForActionEndAsync(CancellationToken ct);

        /// <summary>行動が終わった瞬間の処理。居眠りからの自然覚醒など。</summary>
        protected virtual void OnActionComplete() { }

        /// <summary>中断・完了を問わず、ステートを抜けるときの後始末。掴みの解除など。</summary>
        protected virtual void OnActionEnd() { }

        private async UniTaskVoid RunActionAsync(CancellationToken ct)
        {
            await WaitForActionEndAsync(ct);
            if (ct.IsCancellationRequested) return;

            OnActionComplete();
            StateMachine.ChangeState(Behaviour.DefaultState);
        }
    }
}
