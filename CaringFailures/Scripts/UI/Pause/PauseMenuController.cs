using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using DG.Tweening;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace CaringFailures
{
    /// <summary>
    /// ポーズメニュー（再開・設定・タイトルへ・終了）の表示と操作を担当する。
    /// 時間やプレイヤー操作の停止は GamePause が行う。
    ///
    /// タイトルへ戻るとセーブポイント（その日の開始前・自室に入った時点）からのやり直しになり、
    /// 進めた分が消えるため、終了と同じく確認を挟む。
    /// </summary>
    [RequireComponent(typeof(CanvasGroup))]
    public class PauseMenuController : MonoBehaviour
    {
        [Header("ボタン")]
        [SerializeField] private Button _resumeButton;
        [SerializeField] private Button _settingsButton;
        [SerializeField] private Button _titleButton;
        [SerializeField] private Button _quitButton;

        [Header("入力")]
        [Tooltip("ポーズを開くキー。Player/Pause を割り当てる")]
        [SerializeField] private InputActionReference _pauseAction;
        [Tooltip("ポーズを閉じるキー。UI/Cancel を割り当てる")]
        [SerializeField] private InputActionReference _cancelAction;

        [Header("確認メッセージ")]
        [SerializeField, TextArea] private string _titleConfirmMessage = "タイトルへ戻りますか？\n今日の進行は失われます。";
        [SerializeField, TextArea] private string _quitConfirmMessage = "ゲームを終了しますか？\n今日の進行は失われます。";

        [Header("音")]
        [Tooltip("ポーズを開いたときの音")]
        [SerializeField] private SoundCue _openSe;
        [Tooltip("ポーズを閉じたときの音（キャンセルキー・再開ボタンのどちらで閉じても鳴る）")]
        [SerializeField] private SoundCue _closeSe;

        [SerializeField] private float _fadeDuration = 0.2f;

        private CanvasGroup _canvasGroup;
        private bool _isOpen;
        private bool _isBusy;

        /// <summary>開いたフレーム。開いたキー（Esc）と閉じるキー（Esc）が同じフレームに両方届くため、その回は閉じない。</summary>
        private int _openedFrame = -1;

        private void Awake()
        {
            _canvasGroup = GetComponent<CanvasGroup>();
            SetVisible(false);

            _resumeButton.onClick.AddListener(OnResumePressed);
            _settingsButton.onClick.AddListener(OnSettingsPressed);
            _titleButton.onClick.AddListener(() => ConfirmAndRunAsync(_titleConfirmMessage, ReturnToTitle).Forget());
            _quitButton.onClick.AddListener(() => ConfirmAndRunAsync(_quitConfirmMessage, QuitGame).Forget());
        }

        private void OnEnable()
        {
            if (_pauseAction != null)
            {
                _pauseAction.action.Enable();
                _pauseAction.action.performed += OnPausePerformed;
            }
            if (_cancelAction != null)
            {
                _cancelAction.action.Enable();
                _cancelAction.action.performed += OnCancelPerformed;
            }
            SceneFlow.OnBeforeSceneChange += HideImmediately;
        }

        private void OnDisable()
        {
            if (_pauseAction != null) _pauseAction.action.performed -= OnPausePerformed;
            if (_cancelAction != null) _cancelAction.action.performed -= OnCancelPerformed;
            SceneFlow.OnBeforeSceneChange -= HideImmediately;
        }

        private void OnPausePerformed(InputAction.CallbackContext context)
        {
            if (_isOpen || !GamePause.TryPause()) return;
            SoundEffectPlayer.Play(_openSe, this);
            OpenAsync(this.GetCancellationTokenOnDestroy()).Forget();
        }

        private void OnCancelPerformed(InputAction.CallbackContext context)
        {
            if (!_isOpen || _isBusy || Time.frameCount == _openedFrame) return;
            if (ConfirmPopup.Instance != null && ConfirmPopup.Instance.IsOpen) return;
            OnResumePressed();
        }

        private async UniTaskVoid OpenAsync(CancellationToken token)
        {
            _isOpen = true;
            _isBusy = true;
            _openedFrame = Time.frameCount;

            SetVisible(true);
            _canvasGroup.alpha = 0f;
            await _canvasGroup.DOFade(1f, _fadeDuration).SetUpdate(true).SetLink(gameObject)
                .ToUniTask(cancellationToken: token);

            await SelectAsync(_resumeButton, token);
            _isBusy = false;
        }

        private void OnResumePressed()
        {
            if (!_isOpen || _isBusy) return;
            SoundEffectPlayer.Play(_closeSe, this);
            CloseAsync(this.GetCancellationTokenOnDestroy()).Forget();
        }

        private async UniTaskVoid CloseAsync(CancellationToken token)
        {
            _isBusy = true;
            _canvasGroup.interactable = false;
            UINavigationHelper.Instance?.ClearSelection();
            UINavigationHelper.ResetAnims(this);

            await _canvasGroup.DOFade(0f, _fadeDuration).SetUpdate(true).SetLink(gameObject)
                .ToUniTask(cancellationToken: token);

            SetVisible(false);
            _isOpen = false;
            _isBusy = false;
            GamePause.Resume();
        }

        private void OnSettingsPressed()
        {
            if (!_isOpen || _isBusy) return;

            if (SettingsPanel.Instance == null)
            {

                Debug.LogError("[PauseMenu] 設定画面（SettingsPanel）が共通オーバーレイに無いため開けない。" +
                               "共通オーバーレイのプレハブ（Prefabs/UI/SystemOverlay）に SettingsPanel があるか確認すること。", this);
                return;
            }
            OpenSettingsAsync(this.GetCancellationTokenOnDestroy()).Forget();
        }

        /// <summary>
        /// 設定画面をポーズメニューの上に重ねて開き、閉じたら設定ボタンを選び直す。
        /// 開いている間は Busy にして、設定画面を閉じた Esc でポーズまで閉じないようにする。
        /// </summary>
        private async UniTaskVoid OpenSettingsAsync(CancellationToken token)
        {
            _isBusy = true;
            _canvasGroup.interactable = false;

            await SettingsPanel.Instance.ShowAsync(token);

            _canvasGroup.interactable = true;
            await SelectAsync(_settingsButton, token);
            _isBusy = false;
        }

        private async UniTaskVoid ConfirmAndRunAsync(string message, Action onConfirmed)
        {
            if (!_isOpen || _isBusy || ConfirmPopup.Instance == null) return;

            _isBusy = true;
            var token = this.GetCancellationTokenOnDestroy();
            var previous = EventSystem.current != null
                ? EventSystem.current.currentSelectedGameObject
                : null;

            _canvasGroup.interactable = false;
            bool confirmed = await ConfirmPopup.Instance.ShowAsync(message, token);

            if (confirmed)
            {
                onConfirmed();
                return;
            }

            _canvasGroup.interactable = true;
            await SelectAsync(previous != null ? previous.GetComponent<Button>() : _resumeButton, token);
            _isBusy = false;
        }

        private static void ReturnToTitle()
        {
            if (SceneFlow.Instance == null)
            {

                Debug.LogError("[PauseMenu] SceneFlow が存在しないためタイトルへ戻れない。");
                return;
            }
            SceneFlow.Instance.LoadTitleSceneAsync().Forget();
        }

        private static void QuitGame()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        /// <summary>タイトルへ戻る暗転が終わったら、次のシーンへメニューを持ち込まないよう消す。</summary>
        private void HideImmediately()
        {
            SetVisible(false);
            _isOpen = false;
            _isBusy = false;
            UINavigationHelper.Instance?.ClearSelection();
            UINavigationHelper.ResetAnims(this);
        }

        private static async UniTask SelectAsync(Button button, CancellationToken token)
        {
            if (button == null || UINavigationHelper.Instance == null) return;
            await UINavigationHelper.Instance.ForceSelectAsync(button.gameObject, token);
        }

        private void SetVisible(bool visible)
        {
            _canvasGroup.alpha = visible ? 1f : 0f;
            _canvasGroup.interactable = visible;
            _canvasGroup.blocksRaycasts = visible;
        }
    }
}
