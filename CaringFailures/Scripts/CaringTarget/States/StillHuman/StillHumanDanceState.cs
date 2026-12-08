using Cysharp.Threading.Tasks;
using System.Threading;
using UnityEngine;
using UnityEngine.AI;

namespace CaringFailures
{
    /// <summary>
    /// 喜びの舞ステート（ハイテンション時）。クリップを1回再生し終えたら基本ステートへ戻る。
    ///
    /// ・移動：クリップに焼き込んだ移動（ルートモーション）を AnimatorRootMotionToAgent が NavMeshAgent 経由で反映する。
    ///   足の接地とクリップの移動が一致しているため、体を別に動かすと足が滑る。動きはクリップだけに任せる。
    /// ・当たり判定：体全体を囲む HitDetector を舞の間ずっと有効にし、離れてから再び触れるたびに当てる。
    ///   威力と音は区間で切り替える（弱い区間＝小突きと同じ、暴れが大きい区間＝パンチと同じ）。
    ///   区間の始まりと終わりはクリップの AnimationEvent（StillHumanBehaviour.DanceStrongStart / DanceStrongEnd）で受け取る。
    /// ・途中でジャンプスケアに切られると移動と判定が中途半端になるため、割り込ませない。
    /// </summary>
    public class StillHumanDanceState : CaringTargetState
    {
        private readonly StillHumanBehaviour _behaviour;
        private readonly StillHumanDanceSettings _settings;
        private CancellationTokenSource _cts;

        /// <summary>今パンチと同じ威力の区間にいるか。区間が変わったときだけ切り替えるために覚えておく</summary>
        private bool _isStrong;

        public StillHumanDanceState(CaringTargetStateMachine stateMachine, StillHumanBehaviour behaviour, StillHumanDanceSettings settings)
            : base(stateMachine)
        {
            _behaviour = behaviour;
            _settings = settings;
        }

        public override bool AllowsJumpscareInterrupt => false;

        /// <summary>準備不足（コンポーネントの付け忘れ）のエラーを出したか。行動決定のたびに同じエラーを出さないため</summary>
        private bool _hasReportedMissingSetup;

        /// <summary>
        /// 今いる場所で舞えるか。
        /// ・舞に必要なコンポーネントが揃っているか。付け忘れは舞だけを止め、他の行動は続けさせる
        ///   （コンストラクタで例外を出すと世話対象の初期化が途中で止まり、何もしなくなるため、ここで判定する）
        /// ・舞の移動が NavMesh の端（壁・家具）に止められると、体だけ止まって足踏みが空回りし、足が床を滑る。
        ///   止められない広さがある場所でだけ舞う。
        /// </summary>
        public bool CanDanceHere()
        {
            if (!HasRequiredComponents()) return false;

            NavMeshQueryFilter filter = _behaviour.CareRoomQueryFilter(_behaviour.CareRoomAreaMask);
            if (!NavMesh.FindClosestEdge(_behaviour.transform.position, out NavMeshHit edge, filter)) return false;

            return edge.distance >= _settings.TravelRadius + _settings.ExtraClearance;
        }

        private bool HasRequiredComponents()
        {
            // 移動の反映は AnimatorRootMotionToAgent が常時行う（このステートからは切り替えない）
            bool hasRootMotion = _behaviour.GetComponent<AnimatorRootMotionToAgent>() != null;
            bool hasHitResolver = _behaviour.HitResolver != null;
            if (hasRootMotion && hasHitResolver) return true;

            if (!_hasReportedMissingSetup)
            {
                _hasReportedMissingSetup = true;
                if (!hasRootMotion)
                    Debug.LogError($"[{_behaviour.name}] AnimatorRootMotionToAgent が無いため、喜びの舞を選ばない" +
                                   "（舞っても移動が反映されず、体がその場に残って見た目だけ進む）。Animator と同じオブジェクトに追加すること。", _behaviour);
                if (!hasHitResolver)
                    Debug.LogError($"[{_behaviour.name}] AttackHitResolver が無いため、喜びの舞を選ばない（巻き込まれてもダメージが入らない）。", _behaviour);
            }
            return false;
        }

        public override void Enter()
        {
            _behaviour.StopMovement();

            // 注視は Head を制約するため、残っていると回転中も首だけプレイヤーへ向き続けてしまう
            _behaviour.LookAtRig?.StopLooking();

            _isStrong = false;
            _behaviour.HitResolver.BeginAttack(AttackKind.Nudge, StillHumanNudgeState.DamageMultiplier);
            _behaviour.HitResolver.BeginHitWindow(_settings.DanceHitSet);

            _behaviour.Visuals.SetTrigger(StillHumanAnimHashes.Action_Dance);

            _cts = CreateStateCancellation();
            DanceAsync(_cts.Token).Forget();
        }

        public override void Exit()
        {
            _cts?.Cancel();
            _cts?.Dispose();
            _cts = null;

            // 当たり判定と威力は行動の切り替え時に BaseCaringTargetBehaviour が戻す
        }

        private async UniTaskVoid DanceAsync(CancellationToken ct)
        {
            // 遷移が無くて入れなかった場合は、舞わずに行動へ戻る
            await _behaviour.Visuals.WaitBaseLayerStateAsync(StillHumanAnimHashes.State_Dance, "Dance", ct);
            StateMachine.ChangeState(_behaviour.DefaultState);
        }

        /// <summary>
        /// 当たったときの威力と音を、パンチと同じ（true）／小突きと同じ（false）に切り替える。
        /// クリップの AnimationEvent から StillHumanBehaviour 経由で呼ばれる。
        /// </summary>
        public void SetStrongSection(bool isStrong)
        {
            // 舞から抜けた直後のブレンド中にも古いクリップのイベントが届くため、舞の最中だけ受け付ける
            if (StateMachine.CurrentState != this) return;
            if (isStrong == _isStrong) return;

            _isStrong = isStrong;
            if (isStrong) _behaviour.HitResolver.ChangeAttack(AttackKind.Punch, 1f);
            else _behaviour.HitResolver.ChangeAttack(AttackKind.Nudge, StillHumanNudgeState.DamageMultiplier);
        }
    }
}
