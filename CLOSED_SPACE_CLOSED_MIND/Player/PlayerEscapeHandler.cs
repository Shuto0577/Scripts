using System.Collections;
using UnityEngine;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 掴みから脱出したときの反応(脱出モーションと、それに合わせた後退)を担当する。
    /// 掴んでいた敵が <see cref="TriggerEscape"/> を呼ぶ。
    /// 敵にはじき返された時も同じモーションと後退を使う(<see cref="TriggerRepelled"/>)。
    ///
    /// 脱出クリップ(Armature_Escape_InPlace)は水平移動を切ってあるため、後退はここで CharacterController を動かして行う。
    /// 足の運びと移動がずれないよう、距離と時間は元クリップのルート移動に合わせてある。
    /// 後退中は移動と武器の持ち替えを制限する(はじき返された時は武器の行動も)。重力は PlayerController が制限中もかけ続けるので、ここでは水平移動だけを扱う。
    /// </summary>
    [RequireComponent(typeof(PlayerController))]
    [RequireComponent(typeof(CharacterController))]
    [RequireComponent(typeof(PlayerFlinchHandler))]
    [RequireComponent(typeof(PlayerHitInvincibility))]
    public class PlayerEscapeHandler : MonoBehaviour
    {
        [Tooltip(
            "脱出モーション中に後退する距離（m）。元クリップのルート移動量(約1.7m)に合わせている"
        )]
        [SerializeField]
        private float _retreatDistance = 1.7f;

        [Tooltip(
            "後退にかける時間（秒）。元クリップでルートが動いている区間(先頭から約1.0秒。クリップ全長は約1.13秒)に合わせている"
        )]
        [SerializeField]
        private float _retreatDuration = 1.0f;

        [Tooltip(
            "はじき返された時、後退の後に脱出モーションの終わりを待つ上限（秒）。遷移の設定漏れなどでモーションが終わらない時の保険"
        )]
        [SerializeField]
        private float _repelMotionEndTimeout = 1.0f;

        private PlayerController _playerController;
        private CharacterController _characterController;
        private PlayerFlinchHandler _flinchHandler;
        private PlayerHitInvincibility _invincible;
        private Animator _animator;
        private Coroutine _retreatCoroutine;

        // はじき返されて、怯み中の扱いにしているか。掴みからの脱出では立てない(掴み中の扱いは掴んだ敵が持つ)
        private bool _isRepelled;

        private void Awake()
        {
            _playerController = GetComponent<PlayerController>();
            // PlayerController は [RequireComponent(typeof(CharacterController))]
            _characterController = GetComponent<CharacterController>();
            _flinchHandler = GetComponent<PlayerFlinchHandler>();
            _invincible = GetComponent<PlayerHitInvincibility>();
            _animator = PlayerModel.Of(this).Animator;
        }

        private void OnDisable() => Cancel();

        /// <summary>
        /// 脱出モーションを再生し、awayDirection(掴んでいた敵から離れる向き)へ後退させる。
        /// CharacterController を有効に戻してから呼ぶこと(掴み中に無効化している敵があるため)。
        /// </summary>
        public void TriggerEscape(Vector3 awayDirection)
        {
            awayDirection.y = 0f;
            awayDirection.Normalize();

            _animator.SetTrigger(PlayerAnimatorParams.Escaped);
            StartRetreat(
                awayDirection,
                PlayerLock.Move | PlayerLock.ChangeWeapon,
                isRepelled: false
            );
        }

        /// <summary>
        /// 敵にはじき返された。掴みから脱出した時と同じモーションを、どの状態からでも再生し、
        /// 敵の方を向いたまま awayDirection(敵から離れる向き)へ後退させる。
        /// 敵がパリィされて崩れるのと同じく、プレイヤー側の隙として見せるため、モーションが終わるまで
        /// 移動・攻撃・ガード・パリィを一切受け付けない。被弾しないよう怯み中の扱いにもする。
        /// 掴みからの脱出は、掴み中の扱いを掴んだ敵が終わるまで持つので、この扱いはしない。
        /// </summary>
        public void TriggerRepelled(Vector3 awayDirection)
        {
            awayDirection.y = 0f;
            awayDirection.Normalize();

            // 後ろへ下がるモーションなので、敵の方へ向き直してから再生する
            if (awayDirection != Vector3.zero)
                transform.rotation = Quaternion.LookRotation(-awayDirection);

            // 怯みが続いていると、怯みの終わりに「移動へ戻る」を送って脱出モーションを打ち切ってしまう
            _flinchHandler.Cancel();

            // 攻撃の制限が掛かった時点で、コンボ中・ガード中・パリィ中・エイム中の武器も中立状態へ戻る。
            // 武器の後始末が Animator の Trigger を消すので、モーションの指示より先に制限を掛ける
            StartRetreat(awayDirection, PlayerLock.All, isRepelled: true);

            // 直前の行動の「移動へ戻る」指示が残っていると、脱出モーションに入った直後に抜けてしまう
            _animator.ResetTrigger(PlayerAnimatorParams.ReturnToLocomotion);
            _animator.SetTrigger(PlayerAnimatorParams.Repelled);
        }

        /// <summary>
        /// 脱出モーションだけを再生し、その場から動かさない。高台の端など、後ろへ下がると落ちてしまう拘束で使う。
        /// モーション中の操作制限は後退する時と同じ時間かける。
        /// </summary>
        public void TriggerEscapeInPlace() => TriggerEscape(Vector3.zero);

        /// <summary>後退を途中で打ち切り、自分の行動制限を外す。</summary>
        public void Cancel()
        {
            if (_retreatCoroutine == null)
                return;

            StopCoroutine(_retreatCoroutine);
            EndRetreat();
        }

        /// <param name="isRepelled">はじき返された時は true。モーションの終わりまで待ち、その間は怯み中の扱いにする</param>
        private void StartRetreat(Vector3 direction, PlayerLock locks, bool isRepelled)
        {
            Cancel();
            _playerController.Conditions.Set(this, locks);
            if (isRepelled)
            {
                _playerController.Conditions.SetFlinching(this, true);
                _isRepelled = true;
            }
            _retreatCoroutine = StartCoroutine(RetreatCoroutine(direction, isRepelled));
        }

        private void EndRetreat()
        {
            _retreatCoroutine = null;
            _playerController.Conditions.Release(this);
            if (_isRepelled)
            {
                _playerController.Conditions.SetFlinching(this, false);
                _isRepelled = false;
                _invincible.StartGrace();
            }
        }

        private IEnumerator RetreatCoroutine(Vector3 direction, bool holdUntilMotionEnds)
        {
            // 元クリップのルートはほぼ等速で動いているので、等速で後退させる
            float speed = _retreatDistance / _retreatDuration;
            float elapsed = 0f;
            while (elapsed < _retreatDuration)
            {
                float step = Mathf.Min(Time.deltaTime, _retreatDuration - elapsed);
                _characterController.Move(direction * (speed * step));
                elapsed += step;
                yield return null;
            }

            if (holdUntilMotionEnds)
                yield return WaitForEscapedMotionEnd();

            EndRetreat();
        }

        /// <summary>
        /// 脱出モーション(Escaped ステート)を抜けるまで待つ。後退はクリップの途中で終わるので、
        /// その後の立て直しの間も動けないようにするために使う。
        /// </summary>
        private IEnumerator WaitForEscapedMotionEnd()
        {
            float waited = 0f;
            while (waited < _repelMotionEndTimeout)
            {
                if (!_animator.IsPlayingOrEntering(0, PlayerAnimatorStates.Escaped))
                    yield break;

                waited += Time.deltaTime;
                yield return null;
            }

            Debug.LogWarning(
                "[PlayerEscapeHandler] はじき返された後、脱出モーション「Escaped」が上限の時間内に終わりませんでした。Animator の遷移を確認してください。"
            );
        }
    }
}
