using System;
using System.Linq;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// 暴走危機時の八つ当たりステート。近くの壊せる物へ近づいて殴る。
    ///
    /// ダメージは腕の当たり判定（AttackHitResolver）が与える。
    /// 範囲攻撃で一括して壊すと、当たってもいない離れた物まで壊れてしまうため。
    /// ゴミの生成は破壊されたオブジェクト側が行う。
    /// </summary>
    public class StillHumanSmashState : CaringTargetState
    {
        private const float SEARCH_RADIUS = 8f;       // 八つ当たりする相手を探す範囲
        private const float APPROACH_TIMEOUT = 8f;    // 近づけない場合に諦めるまでの時間（秒）
        private const float LOOK_REFRESH_DURATION = 0.5f; // 毎フレーム延長する注視時間（秒）

        private readonly StillHumanBehaviour _behaviour;
        private CancellationTokenSource _cts;

        private Transform _smashTarget;

        /// <summary>殴る相手の指定。次にこのステートへ入るときだけ使い、使ったら忘れる</summary>
        private Transform _preferredTarget;

        public StillHumanSmashState(CaringTargetStateMachine sm, StillHumanBehaviour behaviour) : base(sm)
        {
            _behaviour = behaviour;
        }

        /// <summary>攻撃と同じモーションで殴るため、攻撃と同じく振りの途中では切らせない</summary>
        public override bool AllowsJumpscareInterrupt => false;

        /// <summary>
        /// 殴る相手を指定します。ステートへ遷移する直前に呼ぶこと。
        /// 指定しない場合は最寄りの壊せる物を自分で探します。
        /// </summary>
        public void SetPreferredTarget(Transform target) => _preferredTarget = target;

        public override void Enter()
        {
            _smashTarget = _preferredTarget != null ? _preferredTarget : FindNearestBreakable();
            _preferredTarget = null;

            _cts = CreateStateCancellation();
            ApproachAndSmashAsync(_cts.Token).Forget();
        }

        public override void Exit()
        {
            _cts?.Cancel();
            _cts?.Dispose();
            _cts = null;

            _behaviour.StopMovement();
        }

        private async UniTaskVoid ApproachAndSmashAsync(CancellationToken ct)
        {
            if (_smashTarget == null)
            {
                // 壊せる物が無いので、その場で地団太を踏む（床を叩いた破片がゴミとして散らばる）
                Debug.Log("[StillHumanSmash] 八つ当たりしたが、周りに壊せるものはなかったので地団太を踏んだ。");
                _behaviour.StopMovement();
                _behaviour.PlayStomp();

                await _behaviour.Visuals.WaitBaseLayerStateAsync(StillHumanAnimHashes.State_Stomp, "Stomp", ct);
                if (!ct.IsCancellationRequested) StateMachine.ChangeState(_behaviour.DefaultState);
                return;
            }

            float elapsed = 0f;

            // 腕が届く距離まで近づく
            while (true)
            {
                if (ct.IsCancellationRequested) return;

                // 近づいている途中で他の誰かに壊された
                if (_smashTarget == null)
                {
                    StateMachine.ChangeState(_behaviour.DefaultState);
                    return;
                }

                if (_behaviour.HasReached(_smashTarget.position, _behaviour.AttackRange)) break;

                _behaviour.MoveIntoReach(_smashTarget.position);
                _behaviour.LookAt(_smashTarget, LOOK_REFRESH_DURATION, lockTarget: true);

                elapsed += Time.deltaTime;
                if (elapsed > APPROACH_TIMEOUT)
                {
                    StateMachine.ChangeState(_behaviour.DefaultState);
                    return;
                }

                await UniTask.Yield(PlayerLoopTiming.Update, ct);
            }

            if (ct.IsCancellationRequested) return;

            _behaviour.StopMovement();
            _behaviour.FaceTarget(_smashTarget.position, instant: true);
            _behaviour.LookAt(_smashTarget, LOOK_REFRESH_DURATION, lockTarget: true);
            int attackState = _behaviour.PlayAttackAnimation();

            // 殴って壊すと相手が消えるため、残っている間だけ見つめ続ける
            await _behaviour.Visuals.WaitBaseLayerStateAsync(attackState, "攻撃（Punch / Stabbing / Sweep）", ct, _ =>
            {
                if (_smashTarget != null) _behaviour.LookAt(_smashTarget, LOOK_REFRESH_DURATION, lockTarget: true);
            });
            if (!ct.IsCancellationRequested) StateMachine.ChangeState(_behaviour.DefaultState);
        }

        /// <summary>
        /// 最寄りの壊せる物を探します。
        /// コライダーが子オブジェクトにある作りが多いため、親まで遡って判定します。
        /// 壊れた物の破片も親を遡ると元の物に行き着くため、壊れた物は除きます。
        /// 探す範囲は壁を越えるため、お世話部屋の外の物と、腕の届かない物も除きます
        /// （選ぶと届かない所で空振りし続ける）。経路を引くのは重いので、近い順に確かめて最初の1つで止めます。
        /// </summary>
        private Transform FindNearestBreakable()
        {
            Collider[] hits = Physics.OverlapSphere(_behaviour.transform.position, SEARCH_RADIUS);

            return hits
                .Select(hit => hit.GetComponentInParent<IBreakable>())
                .Where(breakable => breakable != null && !breakable.IsBroken)
                .Select(breakable => breakable as MonoBehaviour)
                .Where(breakable => breakable != null)
                .Distinct()
                .OrderBy(breakable => Vector3.Distance(_behaviour.transform.position, breakable.transform.position))
                .Select(breakable => breakable.transform)
                .FirstOrDefault(target => CareRoomArea.Contains(target.position) && _behaviour.CanReach(target.position));
        }
    }
}
