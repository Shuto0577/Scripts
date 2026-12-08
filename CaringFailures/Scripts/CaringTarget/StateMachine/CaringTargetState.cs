using System.Threading;

namespace CaringFailures
{
    public abstract class CaringTargetState
    {
        protected CaringTargetStateMachine StateMachine;

        public CaringTargetState(CaringTargetStateMachine stateMachine)
        {
            StateMachine = stateMachine;
        }

        public virtual void Enter() {}
        public virtual void Update() {}
        public virtual void Exit() {}

        /// <summary>
        /// この行動の途中にジャンプスケア演出を割り込ませてよいか。
        /// false の行動中は、演出の開始をこの行動が終わるまで待たせる（JumpscareScheduler が待つ）。
        /// 攻撃・掴み・喜びの舞のように、途中で切ると見た目や当たり判定が中途半端になる行動で false にする。
        /// </summary>
        public virtual bool AllowsJumpscareInterrupt => true;

        /// <summary>
        /// ステートの非同期処理（待機など）を止めるためのトークン元を作る。
        ///
        /// Exit で取り消すだけでは足りない。シーンを移ると世話対象ごと破棄され、そのとき Exit は呼ばれないため、
        /// 待機が明けた後に破棄済みの本体へ触って MissingReferenceException になる。
        /// 世話対象が破棄されたときにも取り消されるよう、ステートマシンの破棄と連動させる。
        /// </summary>
        protected CancellationTokenSource CreateStateCancellation()
            => CancellationTokenSource.CreateLinkedTokenSource(StateMachine.destroyCancellationToken);
    }
}
