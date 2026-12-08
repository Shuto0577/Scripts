using Cysharp.Threading.Tasks;
using System;
using System.Threading;
using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// プレイヤーを掴んで一定時間移動を封じるステート。かまちょ時と暴走危機時の両方で使う。
    ///
    /// 離れた位置からいきなり拘束すると理屈が通らないため、まず腕が届く距離まで近づき、
    /// 届いてから初めて掴む。追いつけないまま時間切れになった場合は諦めて基本ステートへ戻る。
    ///
    /// 掴みアニメーションだけでは相手の立ち位置に手が合わないため、
    /// 腕は CaringTargetGrabRig（TwoBoneIKConstraint）でプレイヤーへ固定する。
    /// 中断された場合も必ず移動と腕を戻すため、解除は Exit で行う。
    /// </summary>
    public class StillHumanGrabState : CaringTargetState
    {
        private const float GRAB_DURATION = 10.0f;    // プレイヤーを掴んで拘束する時間（秒）
        private const float APPROACH_TIMEOUT = 10.0f; // 追いつけない場合に諦めるまでの時間（秒）
        private const float LOOK_REFRESH_DURATION = 0.5f; // 毎フレーム延長する注視時間

        private readonly StillHumanBehaviour _behaviour;
        private CancellationTokenSource _cts;

        /// <summary>実際に掴んでいる最中か（近づいている間は false）</summary>
        private bool _isHolding;

        public StillHumanGrabState(CaringTargetStateMachine sm, StillHumanBehaviour behaviour) : base(sm)
        {
            _behaviour = behaviour;
        }

        /// <summary>掴んでいる最中に切ると、プレイヤーが掴まれた位置から演出の位置へ飛ばされるため待たせる</summary>
        public override bool AllowsJumpscareInterrupt => false;

        public override void Enter()
        {
            _isHolding = false;

            _cts = CreateStateCancellation();
            ApproachAndGrabAsync(_cts.Token).Forget();
        }

        public override void Update()
        {
            // 掴んでいる間は相手を向き続ける（近づいている間は進行方向を向かせる）
            if (!_isHolding) return;

            _behaviour.FacePlayer();
            _behaviour.LookAtPlayer(LOOK_REFRESH_DURATION, lockTarget: true);

            // 掴み続ける意思を毎フレーム伝える。伝えるのをやめた時点で腕は自動的に戻る
            if (_behaviour.TargetPlayer != null)
                _behaviour.GrabRig?.HoldGrab(_behaviour.TargetPlayer.transform);
        }

        public override void Exit()
        {
            _cts?.Cancel();
            _cts?.Dispose();
            _cts = null;

            ReleasePlayer();
        }

        private async UniTaskVoid ApproachAndGrabAsync(CancellationToken ct)
        {
            var player = _behaviour.TargetPlayer;
            if (player == null)
            {
                StateMachine.ChangeState(_behaviour.DefaultState);
                return;
            }

            float elapsed = 0f;

            // 腕が届く距離まで近づく
            while (!_behaviour.IsPlayerInRange())
            {
                if (ct.IsCancellationRequested) return;

                // お世話部屋の外まで追いかけない
                if (!_behaviour.IsPlayerOnCareRoomNavMesh())
                {
                    StateMachine.ChangeState(_behaviour.DefaultState);
                    return;
                }

                _behaviour.MoveTo(player.transform.position);

                // 掴みに向かっている間もプレイヤーを見つめ続ける。近づいている間だけ視線が
                // 抜けると、掴む直前だけ急に見た不自然な動きになる。
                _behaviour.LookAtPlayer(LOOK_REFRESH_DURATION);

                elapsed += Time.deltaTime;
                if (elapsed > APPROACH_TIMEOUT)
                {
                    StateMachine.ChangeState(_behaviour.DefaultState);
                    return;
                }

                await UniTask.Yield(PlayerLoopTiming.Update, ct);
            }

            if (ct.IsCancellationRequested) return;

            HoldPlayer();

            await UniTask.Delay(TimeSpan.FromSeconds(GRAB_DURATION), cancellationToken: ct);
            if (ct.IsCancellationRequested) return;

            StateMachine.ChangeState(_behaviour.DefaultState);
        }

        private void HoldPlayer()
        {
            _isHolding = true;
            _behaviour.StopMovement();
            _behaviour.Visuals.SetTrigger(StillHumanAnimHashes.Action_Grab);

            if (_behaviour.TargetPlayerController != null)
                _behaviour.TargetPlayerController.BlockMove(this);

            if (_behaviour.GrabRig == null)
            {
                Debug.LogError($"[{_behaviour.name}] CaringTargetGrabRig が見つからないため、掴んでも腕がプレイヤーへ向かない。", _behaviour);
                return;
            }

            _behaviour.GrabRig.HoldGrab(_behaviour.TargetPlayer.transform);
        }

        private void ReleasePlayer()
        {
            _isHolding = false;

            // 掴みで止めた分だけを戻す。気絶演出などが止めている移動まで戻さないため
            if (_behaviour.TargetPlayerController != null)
                _behaviour.TargetPlayerController.UnblockMove(this);

            _behaviour.GrabRig?.EndGrab();
            _behaviour.StopMovement();
        }
    }
}
