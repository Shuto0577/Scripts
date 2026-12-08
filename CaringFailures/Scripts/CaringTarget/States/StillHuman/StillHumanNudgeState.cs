using Cysharp.Threading.Tasks;
using System.Threading;

namespace CaringFailures
{
    /// <summary>
    /// 左腕で小突くステート。かまちょ時と暴走危機時の両方で使う。再生し終えたら基本ステートへ戻る。
    /// 仕様上「小ダメージ」であるため、攻撃の威力倍率を下げてから当たり判定を有効にする。
    /// ダメージ判定はアニメーションイベントから AttackHitResolver 経由で行われる。
    /// 判定と威力の後始末は、行動が切り替わったときに BaseCaringTargetBehaviour が行う。
    ///
    /// 「プレイヤーを見つめながら小突く」の注視部分は CaringTargetLookAtRig が常時担当する。
    /// </summary>
    public class StillHumanNudgeState : CaringTargetTimedActionState
    {
        /// <summary>通常攻撃に対する小突きの威力。喜びの舞の弱い区間も同じ威力にする</summary>
        public const float DamageMultiplier = 0.2f;

        public StillHumanNudgeState(CaringTargetStateMachine sm, StillHumanBehaviour behaviour)
            : base(sm, behaviour, facePlayerWhileActive: true)
        {
        }

        /// <summary>腕を振っている途中でジャンプスケアに切られると、振りが途切れて見えるため待たせる</summary>
        public override bool AllowsJumpscareInterrupt => false;

        protected override void OnActionStart()
        {
            if (Behaviour.HitResolver != null)
                Behaviour.HitResolver.BeginAttack(AttackKind.Nudge, DamageMultiplier);

            Behaviour.Visuals.SetTrigger(StillHumanAnimHashes.Action_Nudge);
        }

        protected override async UniTask WaitForActionEndAsync(CancellationToken ct)
        {
            await Behaviour.Visuals.WaitBaseLayerStateAsync(StillHumanAnimHashes.State_Nudge, "Nudge", ct);
        }
    }
}
