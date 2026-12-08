using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using Random = UnityEngine.Random;

namespace CaringFailures
{
    /// <summary>
    /// 遊び相手（部屋の遊び道具・レーザーポインターの光の点）と、遊び時間のあいだ遊び続けるステート。
    ///
    /// 以前は「近づいて一度叩いたら終わり」だったため、反応が単発で生き物らしさが無かった。
    /// 遊び時間は相手のデータ（ToyData）から最小〜最大で抽選し、その時間が尽きるまで
    /// 一拍ごとに遊び方（叩く・見つめる・追いかける・座り込む）を抽選して繰り返す。
    /// どの遊び方をどの確率で選ぶかは相手（IPlayTarget）が決めるため、
    /// このステートは「遊び方をどう体で表現するか」だけを持つ。
    ///
    /// 叩いたときの道具側のリアクション（ボールが飛ぶ等）はここでは起こさない。
    /// 実際に腕が触れたときに AttackHitResolver が適用する。
    /// 見つめ続けることで出る効果（人形の哀・テレビの喜怒哀楽）は、
    /// 毎フレーム相手の OnPlayTick を呼んで相手自身に適用させる。
    /// </summary>
    public class StillHumanToyPlayState : CaringTargetState
    {
        private const float APPROACH_TIMEOUT = 8f;          // たどり着けない場合に諦めるまでの時間（秒）
        private const float STARE_DURATION_MIN = 2f;        // 見つめ続ける時間の下限（秒）
        private const float STARE_DURATION_MAX = 5f;        // 見つめ続ける時間の上限（秒）
        private const float CHASE_DURATION_MIN = 2f;        // 追いかけ回す時間の下限（秒）
        private const float CHASE_DURATION_MAX = 4f;        // 追いかけ回す時間の上限（秒）
        private const float SIT_WATCH_DURATION_MIN = 5f;    // 座ったまま眺める時間の下限（秒）
        private const float SIT_WATCH_DURATION_MAX = 10f;   // 座ったまま眺める時間の上限（秒）
        private const float ACTION_INTERVAL_MIN = 0.3f;     // 遊び方と遊び方の間に置く一拍の下限（秒）
        private const float ACTION_INTERVAL_MAX = 1.2f;     // 一拍の上限（秒）
        private const float LOOK_REFRESH_DURATION = 0.5f;   // 毎フレーム延長する注視時間（秒）
        private const float FACING_TOLERANCE_ANGLE = 15f;   // 体が相手を向いたとみなす角度（度）
        private const float TURN_TIMEOUT = 2f;              // 向き直りに掛けてよい時間（秒）

        private readonly StillHumanBehaviour _behaviour;
        private CancellationTokenSource _cts;

        private IPlayTarget _target;

        /// <summary>
        /// 遊び相手の実体。IPlayTarget のままでは、破棄された相手を参照していても
        /// null 判定に掛からない（Unity の null 判定はインターフェース越しには効かない）ため、
        /// 生存確認のためだけに MonoBehaviour としても保持する。
        /// </summary>
        private MonoBehaviour _targetObject;

        /// <summary>いま座り込んでいるか。中断されたときに立たせ直すために覚えておく</summary>
        private bool _isSitting;

        public StillHumanToyPlayState(CaringTargetStateMachine sm, StillHumanBehaviour behaviour) : base(sm)
        {
            _behaviour = behaviour;
        }

        /// <summary>遊ぶ相手を指定します。ステートへ遷移する直前に呼ぶこと。</summary>
        public void SetPlayTarget(IPlayTarget target)
        {
            _target = target;
            _targetObject = target as MonoBehaviour;
        }

        public override void Enter()
        {
            _cts = CreateStateCancellation();
            RunPlaySessionAsync(_cts.Token).Forget();
        }

        public override void Exit()
        {
            _cts?.Cancel();
            _cts?.Dispose();
            _cts = null;

            // 座っている途中で中断されると、座ったまま歩き出す・攻撃するといった絵になる
            SetSitting(false);

            _behaviour.StopMovement();
        }

        /// <summary>
        /// 遊び時間が尽きるまで、遊び方を抽選しては実行し続けます。
        /// 相手が壊れた・消えた場合と、近づけずに諦めた場合は途中で切り上げます。
        /// </summary>
        private async UniTaskVoid RunPlaySessionAsync(CancellationToken ct)
        {
            if (!IsTargetPlayable())
            {
                StateMachine.ChangeState(_behaviour.DefaultState);
                return;
            }

            float remaining = _target.PickPlayDuration();
            Debug.Log($"[StillHumanToyPlay] {TargetName} で {remaining:F1} 秒遊ぶ。", _targetObject);

            while (remaining > 0f)
            {
                if (ct.IsCancellationRequested) return;
                if (!IsTargetPlayable() || !GameStateMachine.IsCaringPhaseActive) break;

                float startTime = Time.time;

                bool canContinue = await RunActionAsync(_target.PickPlayAction(), ct);
                if (ct.IsCancellationRequested) return;

                remaining -= Time.time - startTime;
                if (!canContinue) break;

                // 遊び方の切れ目に一拍置く。間を置かずに動き続けると機械的に見える
                float interval = Random.Range(ACTION_INTERVAL_MIN, ACTION_INTERVAL_MAX);
                await UniTask.Delay(TimeSpan.FromSeconds(interval), cancellationToken: ct);
                remaining -= interval;
            }

            if (!ct.IsCancellationRequested) StateMachine.ChangeState(_behaviour.DefaultState);
        }

        /// <summary>抽選された遊び方を実行します。まだ遊び続けられる場合は true を返します。</summary>
        private UniTask<bool> RunActionAsync(ToyPlayAction action, CancellationToken ct)
        {
            switch (action)
            {
                case ToyPlayAction.Strike: return StrikeAsync(ct);
                case ToyPlayAction.StareNear: return StareNearAsync(ct);
                case ToyPlayAction.StareInPlace: return StareInPlaceAsync(ct);
                case ToyPlayAction.Chase: return ChaseAsync(ct);
                case ToyPlayAction.SitAndWatch: return SitAndWatchAsync(ct);
            }

            Debug.LogError($"[StillHumanToyPlay] 未対応の遊び方 {action} が抽選されたため遊べない。");
            return UniTask.FromResult(false);
        }

        /// <summary>腕が届く距離まで近づいて叩きます。</summary>
        private async UniTask<bool> StrikeAsync(CancellationToken ct)
        {
            if (!await MoveWithinAsync(_behaviour.AttackRange, ct)) return false;

            _behaviour.StopMovement();
            await TurnToFaceTargetAsync(ct);
            if (ct.IsCancellationRequested || !IsTargetPlayable()) return false;

            Transform focus = TargetFocus;
            _behaviour.LookAt(focus, LOOK_REFRESH_DURATION, lockTarget: true);
            int attackState = _behaviour.PlayAttackAnimation();

            // 叩いた勢いで相手が壊れて消えることがあるため、残っている間だけ見つめ続ける
            await _behaviour.Visuals.WaitBaseLayerStateAsync(attackState, "攻撃（Punch / Stabbing / Sweep）", ct, _ =>
            {
                if (focus != null) _behaviour.LookAt(focus, LOOK_REFRESH_DURATION, lockTarget: true);
            });
            return true;
        }

        /// <summary>すぐそばまで寄って、まじまじと見つめます。</summary>
        private async UniTask<bool> StareNearAsync(CancellationToken ct)
        {
            if (!await MoveWithinAsync(_behaviour.AttackRange, ct)) return false;

            _behaviour.StopMovement();
            return await StareFromCurrentPositionAsync(ToyPlayAction.StareNear, ct);
        }

        /// <summary>その場から、体だけ向けて見つめます。</summary>
        private async UniTask<bool> StareInPlaceAsync(CancellationToken ct)
        {
            _behaviour.StopMovement();
            return await StareFromCurrentPositionAsync(ToyPlayAction.StareInPlace, ct);
        }

        /// <summary>
        /// いまいる位置から相手へ向き直り、一定時間見つめます。
        /// 体を向けてからでないと、真横や背後の相手は首の可動域の外にあって見つめられません。
        /// </summary>
        private async UniTask<bool> StareFromCurrentPositionAsync(ToyPlayAction action, CancellationToken ct)
        {
            await TurnToFaceTargetAsync(ct);
            if (ct.IsCancellationRequested) return false;

            float duration = Random.Range(STARE_DURATION_MIN, STARE_DURATION_MAX);
            await StareAsync(duration, action, turnBody: true, ct);
            return true;
        }

        /// <summary>叩かずに相手を追いかけ回します。動き続ける光の点への反応に使います。</summary>
        private async UniTask<bool> ChaseAsync(CancellationToken ct)
        {
            float duration = Random.Range(CHASE_DURATION_MIN, CHASE_DURATION_MAX);
            float elapsed = 0f;

            while (elapsed < duration)
            {
                if (ct.IsCancellationRequested) return false;
                if (!IsTargetPlayable()) return false;

                Transform focus = TargetFocus;
                _behaviour.MoveTo(focus.position);
                _behaviour.LookAt(focus, LOOK_REFRESH_DURATION, lockTarget: true);
                _target.OnPlayTick(_behaviour, ToyPlayAction.Chase, Time.deltaTime);

                elapsed += Time.deltaTime;
                await UniTask.Yield(PlayerLoopTiming.Update, ct);
            }

            _behaviour.StopMovement();
            return true;
        }

        /// <summary>相手の前まで行って座り込み、しばらく眺めてから立ち上がります。</summary>
        private async UniTask<bool> SitAndWatchAsync(CancellationToken ct)
        {
            if (!await MoveWithinAsync(_behaviour.AttackRange, ct)) return false;

            _behaviour.StopMovement();
            await TurnToFaceTargetAsync(ct);
            if (ct.IsCancellationRequested) return false;

            SetSitting(true);
            await _behaviour.Visuals.WaitBaseLayerStateAsync(StillHumanAnimHashes.State_SitDown, "SitDown", ct);

            // 座っている間に体を回すと、座ったまま床を滑るように見える。首だけで追う
            float duration = Random.Range(SIT_WATCH_DURATION_MIN, SIT_WATCH_DURATION_MAX);
            await StareAsync(duration, ToyPlayAction.SitAndWatch, turnBody: false, ct);
            if (ct.IsCancellationRequested) return false;

            SetSitting(false);
            await _behaviour.Visuals.WaitBaseLayerStateAsync(StillHumanAnimHashes.State_StandUp, "Stand Up", ct);
            return true;
        }

        /// <summary>
        /// 座り込みの状態を切り替えます。
        /// 座っていないのに解除まで書き込むと、座るアニメーションを使わない遊び方のときまで
        /// 毎回 Animator へ触れることになるため、状態が変わるときだけ書き込みます。
        /// </summary>
        private void SetSitting(bool isSitting)
        {
            if (_isSitting == isSitting) return;

            _isSitting = isSitting;
            _behaviour.Visuals.SetBool(StillHumanAnimHashes.IsSitting, isSitting);
        }

        /// <summary>
        /// 相手を見つめ続けます。見つめている間、相手側の継続効果（OnPlayTick）を毎フレーム呼びます。
        /// </summary>
        /// <param name="turnBody">
        /// 見つめながら体も相手へ向け続けるか。光の点のように動く相手は、
        /// 体ごと追わないと首の可動域から外れて顔だけ横を向いたまま止まってしまう。
        /// 座っている間だけ false にする。
        /// </param>
        private async UniTask StareAsync(float duration, ToyPlayAction action, bool turnBody, CancellationToken ct)
        {
            float elapsed = 0f;

            while (elapsed < duration)
            {
                if (ct.IsCancellationRequested) return;
                if (!IsTargetPlayable()) return;

                Transform focus = TargetFocus;
                if (turnBody) _behaviour.FaceTarget(focus.position);

                _behaviour.LookAt(focus, LOOK_REFRESH_DURATION, lockTarget: true);
                _target.OnPlayTick(_behaviour, action, Time.deltaTime);

                elapsed += Time.deltaTime;
                await UniTask.Yield(PlayerLoopTiming.Update, ct);
            }
        }

        /// <summary>
        /// 相手まで指定距離以内に近づきます。到着したら true、諦めたら false を返します。
        /// 到着判定を毎フレーム行うのは、相手を押しのけながら歩き続けないようにするためです。
        /// </summary>
        private async UniTask<bool> MoveWithinAsync(float distance, CancellationToken ct)
        {
            float elapsed = 0f;

            while (true)
            {
                if (ct.IsCancellationRequested) return false;
                if (!IsTargetPlayable()) return false;

                Transform focus = TargetFocus;
                if (_behaviour.HasReached(focus.position, distance)) return true;

                _behaviour.MoveIntoReach(focus.position);
                _behaviour.LookAt(focus, LOOK_REFRESH_DURATION, lockTarget: true);

                elapsed += Time.deltaTime;
                if (elapsed > APPROACH_TIMEOUT)
                {
                    Debug.Log($"[StillHumanToyPlay] {TargetName} までたどり着けないため遊ぶのをやめる。", _targetObject);
                    return false;
                }

                await UniTask.Yield(PlayerLoopTiming.Update, ct);
            }
        }

        /// <summary>
        /// 相手の方へ体を向け終わるまで待ちます。
        /// NavMeshAgent は停止中に向きを変えないため、FaceTarget を毎フレーム呼んで回します。
        /// </summary>
        private async UniTask TurnToFaceTargetAsync(CancellationToken ct)
        {
            float elapsed = 0f;

            while (elapsed < TURN_TIMEOUT)
            {
                if (ct.IsCancellationRequested) return;
                if (!IsTargetPlayable()) return;

                Vector3 position = TargetFocus.position;
                if (HorizontalAngleTo(position) <= FACING_TOLERANCE_ANGLE) return;

                _behaviour.FaceTarget(position);

                elapsed += Time.deltaTime;
                await UniTask.Yield(PlayerLoopTiming.Update, ct);
            }
        }

        /// <summary>体の正面から見た、指定位置までの水平角度（度）。</summary>
        private float HorizontalAngleTo(Vector3 position)
        {
            Vector3 direction = position - _behaviour.transform.position;
            direction.y = 0f;
            if (direction.sqrMagnitude < 0.0001f) return 0f;

            return Vector3.Angle(_behaviour.transform.forward, direction);
        }

        private Transform TargetFocus => _target.PlayFocus;

        /// <summary>まだ遊び相手として成立しているか（破棄・破壊・消灯・回収されていないか）。</summary>
        private bool IsTargetPlayable()
            => _target != null && _targetObject != null && _target.CanPlay && _target.PlayFocus != null;

        private string TargetName => _targetObject != null ? _targetObject.name : "遊び相手";
    }
}
