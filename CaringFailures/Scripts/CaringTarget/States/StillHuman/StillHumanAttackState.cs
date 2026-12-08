using Cysharp.Threading.Tasks;
using System.Threading;

namespace CaringFailures
{
    /// <summary>
    /// 正面攻撃ステート。パンチ・突き刺し・薙ぎ払いのいずれかをランダムに再生し、再生し終えたら基本ステートへ戻る。
    /// いずれも正面に当たり判定が出るため、実行中はプレイヤーへ向き直り続ける。
    /// ダメージ判定はアニメーションイベント → AttackHitResolver.EnableDetector/DisableDetector で処理する。
    /// </summary>
    public class StillHumanAttackState : CaringTargetTimedActionState
    {
        /// <summary>抽選で選ばれた攻撃のステート。再生し終えるまで待つために覚えておく</summary>
        private int _attackState;

        public StillHumanAttackState(CaringTargetStateMachine sm, StillHumanBehaviour behaviour)
            : base(sm, behaviour, facePlayerWhileActive: true)
        {
        }

        /// <summary>腕を振っている途中でジャンプスケアに切られると、振りが途切れて見えるため待たせる</summary>
        public override bool AllowsJumpscareInterrupt => false;

        protected override void OnActionStart()
        {
            _attackState = ((StillHumanBehaviour)Behaviour).PlayAttackAnimation();
        }

        protected override async UniTask WaitForActionEndAsync(CancellationToken ct)
        {
            await Behaviour.Visuals.WaitBaseLayerStateAsync(_attackState, "攻撃（Punch / Stabbing / Sweep）", ct);
        }
    }
}
