namespace CaringFailures
{
    /// <summary>
    /// ジャンプスケア演出中の StillHuman のステート。
    ///
    /// 演出の中身（どのアニメーションを流すか・首を伸ばすか・天井に張り付くか）は、
    /// 演出ごとの JumpscarePerformance が持つ。演出はシーン上の位置や専用オブジェクト
    /// （ディスコボール等）を扱うため、シーンに置けないステートでは面倒を見きれない。
    ///
    /// ここは「演出が解除されるまで自分からは何もしない」ことだけを保証する。
    /// 自分で時間を測って基本ステートへ戻ると、まだ演出用の位置にいるうちに歩き出してしまう。
    /// </summary>
    public class JumpScareState : CaringTargetState
    {
        private readonly StillHumanBehaviour _behaviour;

        public JumpScareState(CaringTargetStateMachine sm, StillHumanBehaviour behaviour) : base(sm)
        {
            _behaviour = behaviour;
        }

        public override void Enter()
        {
            // 演出中に歩き出さないよう、経路と速度を確実に消す
            _behaviour.StopMovement();
        }
    }
}
