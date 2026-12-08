using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CaringFailures
{
    /// <summary>
    /// 画面（ポーズ・日給集計・救急箱など）を操作している間、プレイヤーの移動・視点・行動の入力を止め、カーソルを解放する。
    ///
    /// 時間を止めても、視点はマウスの移動量で回るため止まらない。行動入力も受け付けてしまう。
    /// フォーカスが戻った瞬間にカーソルが再ロックされ、画面を操作できなくなることもある。これらをまとめて止める。
    ///
    /// 複数の画面が重なっても正しく戻せるよう、止めている理由（呼び出し元）を数え、全部が解除されたときだけ戻す。
    /// シーンを移るとプレイヤーは作り直されるので、移る直前に状態を捨てる（戻す処理はしない）。
    /// </summary>
    public static class PlayerControlLock
    {
        private static readonly HashSet<object> _owners = new HashSet<object>();

        private static PlayerInput _playerInput;
        private static PlayerInputReceiver _receiver;
        private static bool _receiverCursorLocked;
        private static bool _receiverLookEnabled;
        private static CursorLockMode _cursorLockMode;
        private static bool _cursorVisible;

        public static bool IsLocked => _owners.Count > 0;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState() => ClearForSceneChange();

        /// <summary>プレイヤー操作を止める。必ず同じ owner で Release と対で呼ぶ（シーン移動で消える画面は除く）。</summary>
        public static void Acquire(object owner)
        {
            if (!_owners.Add(owner) || _owners.Count > 1) return;

            _playerInput = Object.FindAnyObjectByType<PlayerInput>();
            if (_playerInput != null) _playerInput.DeactivateInput();

            _receiver = Object.FindAnyObjectByType<PlayerInputReceiver>();
            if (_receiver != null)
            {
                _receiverCursorLocked = _receiver.cursorLocked;
                _receiverLookEnabled = _receiver.cursorInputForLook;
                _receiver.cursorLocked = false;
                _receiver.cursorInputForLook = false;
                _receiver.MoveInput(Vector2.zero);
                _receiver.LookInput(Vector2.zero);
            }

            _cursorLockMode = Cursor.lockState;
            _cursorVisible = Cursor.visible;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        /// <summary>Acquire で止めた操作を戻す。他にも止めている画面があれば、全部が解除されるまで戻さない。</summary>
        public static void Release(object owner)
        {
            if (!_owners.Remove(owner) || _owners.Count > 0) return;

            if (_playerInput != null) _playerInput.ActivateInput();
            if (_receiver != null)
            {
                _receiver.cursorLocked = _receiverCursorLocked;
                _receiver.cursorInputForLook = _receiverLookEnabled;
            }

            Cursor.lockState = _cursorLockMode;
            Cursor.visible = _cursorVisible;

            _playerInput = null;
            _receiver = null;
        }

        /// <summary>シーンを移る直前に SceneFlow から呼ぶ。次のシーンのプレイヤーへ状態を持ち込まない。</summary>
        public static void ClearForSceneChange()
        {
            _owners.Clear();
            _playerInput = null;
            _receiver = null;
        }
    }
}
