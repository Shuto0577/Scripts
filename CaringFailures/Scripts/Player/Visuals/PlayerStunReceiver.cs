using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// 化け物の攻撃でスタンした際の処理。
    /// KnockbackReceiverと同様、「受けた際の反応」のみを責務とする。
    ///
    /// スタン中は移動を奪って体を脱力させ（PlayerLocomotion.BeginLimp。視点操作は奪わない）、
    /// 吹き飛び・転倒・転がりを重力と衝突に任せる。Animator の IsStun で脱力の Stun アニメーションを再生する。
    /// 時間が来たら転がりが落ち着くのを待って起き上がらせ、操作を戻す。
    /// 一人称のままでは自分の体が転がる様子が見えないため、三人称カメラがあるシーンでは
    /// スタンの間だけ三人称へ切り替える。
    ///
    /// 吹き飛ばしは脱力させてから与えること（AttackHitResolver の順番）。
    /// 先に与えると、立った状態の移動処理に速度を上書きされる。
    /// </summary>
    [RequireComponent(typeof(PlayerVisuals))]
    [RequireComponent(typeof(PlayerLocomotion))]
    public class PlayerStunReceiver : MonoBehaviour
    {
        [Tooltip("スタン中は三人称カメラで自分の体を見せる。三人称カメラが無いシーンでは一人称のまま")]
        [SerializeField] private bool _showStunInThirdPerson = true;

        public bool IsStunned { get; private set; }

        private PlayerVisuals _visuals;
        private PlayerLocomotion _playerController;
        private PlayerCameraController _cameraController;

        /// <summary>スタンが解ける時刻（Time.time）。重ねて食らうと延びる</summary>
        private float _stunEndTime;

        private void Awake()
        {
            _visuals = GetComponent<PlayerVisuals>();
            _playerController = GetComponent<PlayerLocomotion>();
            _cameraController = GetComponent<PlayerCameraController>();
        }

        /// <summary>
        /// 指定時間スタンさせる。スタン中に重ねて食らった場合は、残り時間が長い方を採る。
        /// </summary>
        public void Stun(float duration)
        {
            if (duration <= 0f) return;

            _stunEndTime = Mathf.Max(_stunEndTime, Time.time + duration);
            if (IsStunned) return;

            EnterStun();
            _recoverCts?.Dispose();
            _recoverCts = CancellationTokenSource.CreateLinkedTokenSource(destroyCancellationToken);
            WaitAndRecoverAsync(_recoverCts.Token).Forget();
        }

        /// <summary>
        /// スタンを途中で打ち切る。起き上がりの演出は行わず、物理の設定だけ立った状態へ戻す。
        /// 化け物に捕まった後のように、スタンからの回復で操作が戻っては困る場面で使う。
        /// 移動・視点を戻すかどうかは呼び出し側が決める（ここでは戻さない）。
        /// </summary>
        public void CancelStun()
        {
            if (!IsStunned) return;

            _recoverCts?.Cancel();
            _recoverCts?.Dispose();
            _recoverCts = null;

            _playerController.ExitLimpImmediately();
            IsStunned = false;
            _visuals.SetBool(PlayerAnimHashes.IsStun, false);
            if (_cameraController != null) _cameraController.EndForcedThirdPerson();
        }

        /// <summary>
        /// 致命傷（体力0）で倒れさせる。通常のスタンと同じく脱力させるが、起き上がらず、三人称にもしない。
        /// 一人称カメラは目の位置と回転にそのまま付いていくため、吹き飛んで転がる体の視点がそのまま画面になる。
        /// 視点操作も奪う（転がった視点のまま見せるため）。吹き飛ばしはこの後に与えること。
        /// </summary>
        public void KnockDown()
        {
            // 起き上がりの待ちを捨てる。倒れたまま終わる
            _recoverCts?.Cancel();
            _recoverCts?.Dispose();
            _recoverCts = null;

            IsStunned = true;
            _playerController.CanMove = false;
            _playerController.CanLook = false;
            _playerController.BeginLimp();
            _visuals.SetBool(PlayerAnimHashes.IsStun, true);

            // 直前の攻撃のスタンで三人称になっていても、一人称へ戻す
            if (_cameraController != null) _cameraController.ReturnToFirstPerson();
        }

        private CancellationTokenSource _recoverCts;

        /// <summary>true の間はスタンから回復しない（時間が来ても倒れたまま）</summary>
        private bool _isRecoveryLocked;

        /// <summary>
        /// スタンからの回復を禁じる。気を失う演出のように、倒れたまま操作が戻ってはいけない場面で使う。
        /// 必ず UnlockRecovery と対にすること（呼び忘れるとスタンが解けないまま残る）。
        /// </summary>
        public void LockRecovery() => _isRecoveryLocked = true;

        /// <summary>LockRecovery を解く。スタン時間がすでに過ぎていれば、すぐ起き上がる。</summary>
        public void UnlockRecovery() => _isRecoveryLocked = false;

        private async UniTaskVoid WaitAndRecoverAsync(CancellationToken ct)
        {
            // 重ねて食らうと終了時刻が延びるため、時刻に追いつくまで待ち直す
            while (Time.time < _stunEndTime)
            {
                await UniTask.Delay(TimeSpan.FromSeconds(_stunEndTime - Time.time), cancellationToken: ct);
            }

            await UniTask.WaitUntil(() => !_isRecoveryLocked, cancellationToken: ct);

            // 起き上がりの間も操作は戻さない。立ちきってから戻す
            await _playerController.EndLimpAsync(ct);
            ExitStun();
        }

        private void EnterStun()
        {
            IsStunned = true;
            _playerController.CanMove = false;
            _playerController.CanLook = true;  // スタン中は視点移動をロックしない。
            _playerController.BeginLimp();
            _visuals.SetBool(PlayerAnimHashes.IsStun, true);

            // 設定画面で「被弾時の三人称視点」をオフにしていれば一人称のまま
            if (_showStunInThirdPerson && PresentationSettings.DamageThirdPerson && _cameraController != null)
                _cameraController.BeginForcedThirdPerson();
        }

        private void ExitStun()
        {
            if (!IsStunned) return;

            IsStunned = false;
            _playerController.CanMove = true;
            _playerController.CanLook = true;  // 念のため
            _visuals.SetBool(PlayerAnimHashes.IsStun, false);

            if (_cameraController != null) _cameraController.EndForcedThirdPerson();
        }
    }
}
