using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.Assertions;
using UnityEngine.InputSystem;

namespace CaringFailures
{
    /// <summary>
    /// 自室のPCデバイス。インタラクトすると画面へカメラを寄せ、
    /// ショップ／次のシフト決定のUIを操作できる状態にする。
    ///
    /// 画面のUIはPCのモニターに貼り付いたワールドスペースCanvasで、
    /// 寄り用の CinemachineCamera の優先度を上げることでズームを表現する
    /// （PlayerCameraController と同じく、実カメラは1つのまま Brain にブレンドさせる）。
    ///
    /// 操作中はプレイヤーの移動・視点を止め、カーソルを解放する。
    /// 解放しないと一人称視点のためカーソルが画面中央に固定され、ボタンを押せない。
    /// </summary>
    public class ComputerTerminal : MonoBehaviour, IInteractable
    {
        [Header("画面")]
        [Tooltip("モニターに貼り付けたワールドスペースCanvas")]
        [SerializeField] private Canvas _screenCanvas;

        [Tooltip("画面のタブ切り替えを管理するUI")]
        [SerializeField] private ComputerScreenUI _screenUI;

        [Header("カメラ")]
        [Tooltip("画面へ寄るためのCinemachineCamera。モニター正面に置く")]
        [SerializeField] private CinemachineCamera _screenCamera;

        [Tooltip("操作中の優先度。PlayerCameraController の一人称／三人称より高くすること")]
        [SerializeField] private int _activePriority = 30;

        [Tooltip("操作していないときの優先度")]
        [SerializeField] private int _inactivePriority = 0;

        [Header("入力")]
        [Tooltip("操作を終えるキー")]
        [SerializeField] private Key _closeKey = Key.Escape;

        [Header("音")]
        [Tooltip("PCを開いたとき（起動音など）")]
        [SerializeField] private SoundCue _openSe;

        [Tooltip("PCを閉じたとき")]
        [SerializeField] private SoundCue _closeSe;

        public bool IsOpen { get; private set; }

        private void Awake()
        {
            Assert.IsNotNull(_screenCanvas, "[PC] 画面のCanvasが未設定。");
            Assert.IsNotNull(_screenUI, "[PC] ComputerScreenUI が未設定。");
            Assert.IsNotNull(_screenCamera, "[PC] 画面へ寄るカメラが未設定。");
        }

        private void Start()
        {
            _screenCamera.Priority = _inactivePriority;
            _screenUI.SetVisible(false);
        }

        private void OnDestroy() => GamePause.RemoveBlocker(this);

        private void Update()
        {
            if (!IsOpen) return;

            var keyboard = Keyboard.current;
            if (keyboard != null && keyboard[_closeKey].wasPressedThisFrame) Close();
        }

        // 操作中に同じPCをもう一度インタラクトしても意味が無いので弾く
        public bool CanInteract(ItemData selectedItem) => !IsOpen;

        public void OnInteract(PlayerInteraction interactor) => Open(interactor);

        public void OnInteractHold(PlayerInteraction interactor) { }

        public string GetInteractPrompt() => "PCを操作する";

        private void Open(PlayerInteraction interactor)
        {
            if (IsOpen) return;
            IsOpen = true;

            // 画面を閉じるキーとポーズのキーが同じ（Esc）なので、開いている間はポーズを開かせない
            GamePause.AddBlocker(this);

            // ワールドスペースCanvasは描画しているカメラを教えないとクリック判定が合わない
            _screenCanvas.worldCamera = Camera.main;

            _screenCamera.Priority = _activePriority;
            _screenUI.SetVisible(true);
            SoundEffectPlayer.Play(_openSe, this);

            // 画面を操作している間は、移動・視点・行動の入力を止め、カーソルを解放する
            PlayerControlLock.Acquire(this);

            if (GameStateMachine.Instance != null) GameStateMachine.Instance.OpenShop();
        }

        /// <summary>画面を閉じてプレイヤーの操作を戻す。UIの「閉じる」ボタンからも呼ぶ。</summary>
        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;

            GamePause.RemoveBlocker(this);

            _screenCamera.Priority = _inactivePriority;
            _screenUI.SetVisible(false);
            SoundEffectPlayer.Play(_closeSe, this);

            PlayerControlLock.Release(this);
        }
    }
}
