using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CaringFailures
{
    /// <summary>
    /// PlayerInputSystem.inputactions のアクションコールバック受付スクリプト。
    /// PlayerInput コンポーネントの Behavior を "Send Messages" に設定して使う。
    /// </summary>
    public class PlayerInputReceiver : MonoBehaviour
    {
        [Header("Movement Input Values")]
        public Vector2 move;
        public Vector2 look;
        public bool jump;
        public bool sprint;

        [Header("Movement Settings")]
        public bool analogMovement;

        [Header("Mouse Cursor Settings")]
        public bool cursorLocked = true;
        public bool cursorInputForLook = true;

        /// <summary>
        /// インタラクト・使用・回収・ドロップ・スロット切り替えを受け付けるか。
        /// ジャンプスケア演出中のように、移動と視点操作だけを許したい場面で false にする。
        /// 入力の読み取りをここで止めるため、受け取る側で個別に判定する必要がない。
        /// </summary>
        [Header("Game Input Values")]
        public bool actionInputEnabled = true;

        public bool interact;
        public bool use;
        public bool pickUp;
        public bool slotPrevious;
        public bool slotNext;
        public bool drop;

        /// <summary>
        /// 世話対象の資料（紙）を出し入れするボタン。資料を見ている間も読む（しまうために必要）ため、
        /// 下の BlockActions では止めない。演出中（actionInputEnabled が false）は止める。
        /// </summary>
        public bool monsterSheet;

        [Header("Debug")]
        [Tooltip("ボタン入力の受信状況をConsoleに出力する。" +
                 "(通知) は Send Messages 経由、(同期) は InputAction から読み直した値")]
        public bool logButtonInputEvents = true;

        private InputAction _interactAction;
        private InputAction _useAction;
        private InputAction _pickUpAction;
        private InputAction _previousAction;
        private InputAction _nextAction;
        private InputAction _dropAction;
        private InputAction _monsterSheetAction;

        /// <summary>
        /// 行動入力だけを止めている理由（資料を見ている間など）。移動・視点は止めない。
        /// 演出用の actionInputEnabled とは別に持ち、互いの解除で相手の停止を外さないようにする。
        /// </summary>
        private readonly HashSet<object> _actionBlockers = new HashSet<object>();

        /// <summary>行動入力（インタラクト・使用・回収・ドロップ・スロット切り替え）を止める。同じ owner で UnblockActions と対で呼ぶ。</summary>
        public void BlockActions(object owner) => _actionBlockers.Add(owner);

        public void UnblockActions(object owner) => _actionBlockers.Remove(owner);

        /// <summary>
        /// 行動入力を受け付けるか。演出（actionInputEnabled）と資料などの停止（BlockActions）の両方を見る。
        /// 押した通知（Send Messages）はこのクラスの Update より先に届くことがあるため、
        /// 通知を受け取る口（InteractInput 等）でも必ずこれを見る。見ないと押した瞬間の1フレームだけ止まらずに通る。
        /// </summary>
        public bool AcceptsActions => actionInputEnabled && _actionBlockers.Count == 0;

#if ENABLE_INPUT_SYSTEM
        public void OnMove(InputValue value)    => MoveInput(value.Get<Vector2>());
        public void OnLook(InputValue value)    { if (cursorInputForLook) LookInput(value.Get<Vector2>()); }
        public void OnJump(InputValue value)    => JumpInput(value.isPressed);
        public void OnSprint(InputValue value)  => SprintInput(value.isPressed);
        public void OnInteract(InputValue value)    => InteractInput(value.isPressed);
        public void OnUse(InputValue value)         => UseInput(value.isPressed);
        public void OnPickUp(InputValue value)      => PickUpInput(value.isPressed);
        public void OnPrevious(InputValue value)    => SlotPreviousInput(value.isPressed);
        public void OnNext(InputValue value)        => SlotNextInput(value.isPressed);
        public void OnDrop(InputValue value)        => DropInput(value.isPressed);
#endif

        public void MoveInput(Vector2 v)        => move = v;
        public void LookInput(Vector2 v)        => look = v;
        public void JumpInput(bool b)           => jump = b;
        public void SprintInput(bool b)         => sprint = b;

        public void InteractInput(bool b)       { interact = b && AcceptsActions; }
        public void UseInput(bool b)            { use = b && AcceptsActions; }
        public void PickUpInput(bool b)         { pickUp = b && AcceptsActions; }
        public void SlotPreviousInput(bool b)   { slotPrevious = b && AcceptsActions; }
        public void SlotNextInput(bool b)       { slotNext = b && AcceptsActions; }
        public void DropInput(bool b)           { drop = b && AcceptsActions; }

        private void Start()
        {
            // PlayerInput の actions は、PlayerInput 自身の初期化が終わってから使うため Start で取得する
            var playerInput = GetComponent<PlayerInput>();
            if (playerInput == null || playerInput.actions == null)
            {
                Debug.LogError("[Input] PlayerInput が無いためボタン状態の同期ができない。", this);
                return;
            }

            _interactAction = playerInput.actions.FindAction("Interact");
            _useAction      = playerInput.actions.FindAction("Use");
            _pickUpAction   = playerInput.actions.FindAction("PickUp");
            _previousAction = playerInput.actions.FindAction("Previous");
            _nextAction     = playerInput.actions.FindAction("Next");
            _dropAction     = playerInput.actions.FindAction("Drop");
            _monsterSheetAction = playerInput.actions.FindAction("MonsterSheet");
        }

        /// <summary>
        /// ボタン状態を毎フレーム InputAction の実状態から読み直す。
        ///
        /// Send Messages による通知は、ボタンを離した際の false が届かないことがある。
        /// その場合フィールドが押されたまま固定され、押下の立ち上がりが二度と検出されず、
        /// 以降その入力が完全に効かなくなる（スロット切り替えが 0 と 1 で止まる不具合の原因）。
        /// 実状態から同期し直すことで、通知が欠けても必ず false に復帰する。
        /// </summary>
        private void Update()
        {
            if (!actionInputEnabled)
            {
                ClearActionInputs();
                monsterSheet = false;
                return;
            }

            monsterSheet = ReadButton(_monsterSheetAction, monsterSheet, nameof(monsterSheet));

            if (_actionBlockers.Count > 0)
            {
                ClearActionInputs();
                return;
            }

            interact     = ReadButton(_interactAction, interact, nameof(interact));
            use          = ReadButton(_useAction, use, nameof(use));
            pickUp       = ReadButton(_pickUpAction, pickUp, nameof(pickUp));
            slotPrevious = ReadButton(_previousAction, slotPrevious, nameof(slotPrevious));
            slotNext     = ReadButton(_nextAction, slotNext, nameof(slotNext));
            drop         = ReadButton(_dropAction, drop, nameof(drop));
        }

        /// <summary>
        /// 行動系の入力を押していない状態にする。
        /// フィールドを false のままにするので押下の立ち上がりが起きず、
        /// 受け取る側（PlayerInteraction・PlayerInventory）で個別に判定する必要がない。
        /// </summary>
        private void ClearActionInputs()
        {
            interact = false;
            use = false;
            pickUp = false;
            slotPrevious = false;
            slotNext = false;
            drop = false;
        }

        private bool ReadButton(InputAction action, bool current, string inputName)
        {
            if (action == null) return current;

            // 押している間は true。1フレーム未満の短い押下を取りこぼさないよう
            // 「このフレームで押された」も含める。
            bool value = action.IsPressed() || action.WasPressedThisFrame();
            return value;
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            Cursor.lockState = cursorLocked ? CursorLockMode.Locked : CursorLockMode.None;
        }
    }
}
