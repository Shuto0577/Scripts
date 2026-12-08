using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using Cysharp.Threading.Tasks;
using System;
using System.Threading;
using TMPro;
using DG.Tweening;

/// <summary>
/// アプリケーションのポーズ状態および、それに伴う設定・確認UI群への状態遷移を一元管理する。
/// InputSystemのコールバックと非同期UI演出による状態の不整合を防ぐため、厳密なステートマシンとして設計している。
/// </summary>
[RequireComponent(typeof(AudioSource))]
public class PauseController : MonoBehaviour
{

    [Header("ポーズパネル")]
    [Tooltip("ポーズ画面の半透明背景＋CanvasGroup")]
    [SerializeField] private CanvasGroup pauseOverlayCanvasGroup;
    [Tooltip("ボタン群を載せたパネル（横スライドアニメーション対象）")]
    [SerializeField] private RectTransform buttonPanelRectTransform;
    [SerializeField] private CanvasGroup buttonPanelCanvasGroup;

    [Header("Restart確認パネル（Restart専用）")]
    [SerializeField] private CanvasGroup restartConfirmCanvasGroup;
    [Tooltip("Restart確認パネルの「いいえ」ボタン（デフォルトフォーカス）")]
    [SerializeField] private GameObject restartConfirmNoButton;

    [Header("Back to Title確認パネル（Back to Title専用）")]
    [SerializeField] private CanvasGroup quitConfirmCanvasGroup;
    [Tooltip("Back to Title確認パネルの「いいえ」ボタン（デフォルトフォーカス）")]
    [SerializeField] private GameObject quitConfirmNoButton;

    [Header("フォーカス設定")]
    [SerializeField] private GameObject firstPauseButton;

    [Header("入力設定")]
    [Tooltip("Pause用の InputActionReference（Keyboard: Escape / Gamepad: Start など）")]
    [SerializeField] private InputActionReference pauseActionRef;
    [Tooltip("Cancel用（戻る）の InputActionReference")]
    [SerializeField] private InputActionReference cancelActionRef;

    [Header("SE設定")]
    [Tooltip("ポーズ画面を開いたときのサウンド")]
    [SerializeField] private AudioClip pauseOpenSE;
    [Tooltip("ポーズ画面を閉じたときのサウンド")]
    [SerializeField] private AudioClip pauseCloseSE;

    [Header("アニメーション設定")]
    [SerializeField] private float overlayFadeDuration = 0.25f;
    [SerializeField] private float buttonSlideDistance = 400f;
    [SerializeField] private float buttonSlideDuration = 0.35f;
    [SerializeField] private float confirmFadeDuration = 0.2f;
    [SerializeField] private Ease slideEase = Ease.OutCubic;

    [Header("ボタン説明文表示")]
    [Tooltip("ボタンの説明文を表示する UIDescriptionDisplay。未設定の場合は Scene内を自動検索する。")]
    [SerializeField] private UIDescriptionDisplay pauseDescriptionDisplay;


    private enum PauseState { Closed, Open, ConfirmRestart, ConfirmQuit, Settings, Popup }
    private PauseState _state = PauseState.Closed;

    private CancellationTokenSource _cts;
    private float _buttonPanelInitialPosX;

    public bool IsPaused => _state != PauseState.Closed;

    // ユーザーの連続入力によってUIの多重アニメーションや状態の不整合が発生するのを防ぐための排他制御
    private bool IsTransitioning => UINavigationHelper.Instance != null && UINavigationHelper.Instance.IsTransitioning;

    private AudioSource _audioSource;


    private void Awake()
    {
        _audioSource = GetComponent<AudioSource>();
        _audioSource.ignoreListenerPause = true;
        _audioSource.playOnAwake = false;
    }

    private void Start()
    {
        _cts = new CancellationTokenSource();

        if (pauseOverlayCanvasGroup != null)
        {
            pauseOverlayCanvasGroup.alpha = 0f;
            pauseOverlayCanvasGroup.interactable = false;
            pauseOverlayCanvasGroup.blocksRaycasts = false;
            pauseOverlayCanvasGroup.gameObject.SetActive(false);
        }

        if (buttonPanelCanvasGroup != null)
        {
            buttonPanelCanvasGroup.alpha = 0f;
            buttonPanelCanvasGroup.interactable = false;
            buttonPanelCanvasGroup.blocksRaycasts = false;
        }

        if (restartConfirmCanvasGroup != null)
        {
            restartConfirmCanvasGroup.alpha = 0f;
            restartConfirmCanvasGroup.interactable = false;
            restartConfirmCanvasGroup.blocksRaycasts = false;
            restartConfirmCanvasGroup.gameObject.SetActive(false);
        }

        if (quitConfirmCanvasGroup != null)
        {
            quitConfirmCanvasGroup.alpha = 0f;
            quitConfirmCanvasGroup.interactable = false;
            quitConfirmCanvasGroup.blocksRaycasts = false;
            quitConfirmCanvasGroup.gameObject.SetActive(false);
        }

        if (buttonPanelRectTransform != null)
        {
            _buttonPanelInitialPosX = buttonPanelRectTransform.anchoredPosition.x;
        }

        // 旧: Global Action のバインドは PlayerInput のデバイス専有と競合するため削除し、Updateでポーリングします

        if (pauseDescriptionDisplay == null)
            pauseDescriptionDisplay = UnityEngine.Object.FindFirstObjectByType<UIDescriptionDisplay>();
    }

    private void OnDestroy()
    {
        _cts?.Cancel();
        _cts?.Dispose();
    }

    private void Update()
    {
        if (IsTransitioning || GameMaster.Instance == null) return;

        var playerInput = GameMaster.Instance.PlayerInput;
        if (playerInput == null) return;

        string pauseActionName = (pauseActionRef != null && pauseActionRef.action != null) ? pauseActionRef.action.name : "Pause";
        string cancelActionName = (cancelActionRef != null && cancelActionRef.action != null) ? cancelActionRef.action.name : "Cancel";

        if (_state == PauseState.Closed)
        {
            var pauseAction = playerInput.actions[pauseActionName];
            if (pauseAction != null && pauseAction.WasPressedThisFrame())
            {
                OpenPauseAsync(_cts.Token).Forget();
            }
        }
        else
        {
            var cancelAction = playerInput.actions[cancelActionName];
            if (cancelAction != null && cancelAction.WasPressedThisFrame())
            {
                HandleCancelAction();
            }
        }
    }

    private void HandleCancelAction()
    {
        switch (_state)
        {
            case PauseState.Open:
                OnContinuePressed();
                break;
            case PauseState.ConfirmRestart:
                PlayCancelSE();
                OnRestartConfirmNo();
                break;
            case PauseState.ConfirmQuit:
                PlayCancelSE();
                OnQuitConfirmNo();
                break;
            case PauseState.Settings:
                SettingsController.Instance?.OnCancelInput(_cts.Token);
                break;
            case PauseState.Popup:
                UndevelopedPopupController.Instance?.OnCancelInput(_cts.Token);
                break;
        }
    }


    private async UniTask OpenPauseAsync(CancellationToken token)
    {
        UINavigationHelper.Instance?.BeginTransition();
        _state = PauseState.Open;

        if (pauseOpenSE != null) _audioSource.PlayOneShot(pauseOpenSE);

        // ゲーム内の物理演算およびゲームループを完全に停止し、ポーズ中の不測の進行を遮断するため
        Time.timeScale = 0f;

        if (GameMaster.Instance != null)
        {
            GameMaster.Instance.ChangeState(GameMaster.GameState.Paused);
        }

        if (pauseOverlayCanvasGroup != null)
        {
            pauseOverlayCanvasGroup.gameObject.SetActive(true);
            await pauseOverlayCanvasGroup.DOFade(1f, overlayFadeDuration)
                .SetUpdate(true)
                .SetLink(pauseOverlayCanvasGroup.gameObject)
                .ToUniTask(cancellationToken: token);
            pauseOverlayCanvasGroup.interactable = true;
            pauseOverlayCanvasGroup.blocksRaycasts = true;
        }

        if (buttonPanelRectTransform != null && buttonPanelCanvasGroup != null)
        {
            buttonPanelRectTransform.anchoredPosition = new Vector2(
                _buttonPanelInitialPosX + buttonSlideDistance,
                buttonPanelRectTransform.anchoredPosition.y
            );
            buttonPanelCanvasGroup.alpha = 0f;

            Sequence seq = DOTween.Sequence();
            _ = seq.Join(buttonPanelRectTransform.DOAnchorPosX(_buttonPanelInitialPosX, buttonSlideDuration).SetEase(slideEase));
            _ = seq.Join(buttonPanelCanvasGroup.DOFade(1f, buttonSlideDuration));
            _ = seq.SetUpdate(true).SetLink(buttonPanelCanvasGroup.gameObject);
            await seq.ToUniTask(cancellationToken: token);

            buttonPanelCanvasGroup.interactable = true;
            buttonPanelCanvasGroup.blocksRaycasts = true;
        }

        await ForceSelectButtonAsync(firstPauseButton, token);
        UINavigationHelper.Instance?.EndTransition();
    }

    private async UniTask ClosePauseAsync(CancellationToken token)
    {
        UINavigationHelper.Instance?.BeginTransition();

        if (pauseCloseSE != null) _audioSource.PlayOneShot(pauseCloseSE);

        ResetButtonAnimsInParent(buttonPanelCanvasGroup);

        if (buttonPanelRectTransform != null && buttonPanelCanvasGroup != null)
        {
            buttonPanelCanvasGroup.interactable = false;
            buttonPanelCanvasGroup.blocksRaycasts = false;

            Sequence seq = DOTween.Sequence();
            _ = seq.Join(buttonPanelRectTransform.DOAnchorPosX(_buttonPanelInitialPosX + buttonSlideDistance, buttonSlideDuration).SetEase(slideEase));
            _ = seq.Join(buttonPanelCanvasGroup.DOFade(0f, buttonSlideDuration));
            _ = seq.SetUpdate(true).SetLink(buttonPanelCanvasGroup.gameObject);
            await seq.ToUniTask(cancellationToken: token);
        }

        if (pauseOverlayCanvasGroup != null)
        {
            pauseOverlayCanvasGroup.interactable = false;
            pauseOverlayCanvasGroup.blocksRaycasts = false;
            await pauseOverlayCanvasGroup.DOFade(0f, overlayFadeDuration)
                .SetUpdate(true)
                .SetLink(pauseOverlayCanvasGroup.gameObject)
                .ToUniTask(cancellationToken: token);
            pauseOverlayCanvasGroup.gameObject.SetActive(false);
        }

        _state = PauseState.Closed;

        Time.timeScale = 1f;

        pauseDescriptionDisplay?.ClearDescription();

        if (GameMaster.Instance != null)
        {
            GameMaster.Instance.ChangeState(GameMaster.GameState.Gameplay);
        }

        UINavigationHelper.Instance?.EndTransition();
    }

    // メインポーズボタンのコールバック（Inspectorから設定）

    public void OnContinuePressed()
    {
        if (IsTransitioning || _state != PauseState.Open) return;
        PlayCancelSE();
        ClosePauseAsync(_cts.Token).Forget();
    }

    public void OnRestartPressed()
    {
        if (IsTransitioning || _state != PauseState.Open) return;
        PlaySubmitSE();
        ShowRestartConfirmAsync(_cts.Token).Forget();
    }

    public void OnSettingsPressed()
    {
        if (IsTransitioning || _state != PauseState.Open) return;
        PlaySubmitSE();
        OpenSettingsFromPauseAsync(_cts.Token).Forget();
    }

    public void OnHelpPressed()
    {
        if (IsTransitioning || _state != PauseState.Open) return;
        PlaySubmitSE();
        ShowUndevelopedFromPauseAsync(_cts.Token).Forget();
    }

    private async UniTaskVoid OpenSettingsFromPauseAsync(CancellationToken token)
    {
        if (SettingsController.Instance == null) return;

        UINavigationHelper.Instance?.BeginTransition();
        _state = PauseState.Settings;

        SetButtonPanelInteractable(false);
        ResetButtonAnimsInParent(buttonPanelCanvasGroup);

        await SettingsController.Instance.ShowAndWaitAsync(token);

        _state = PauseState.Open;
        SetButtonPanelInteractable(true);
        await ForceSelectButtonAsync(firstPauseButton, token);
        UINavigationHelper.Instance?.EndTransition();
    }

    private async UniTaskVoid ShowUndevelopedFromPauseAsync(CancellationToken token)
    {
        if (UndevelopedPopupController.Instance == null) return;

        UINavigationHelper.Instance?.BeginTransition();
        _state = PauseState.Popup;

        SetButtonPanelInteractable(false);
        ResetButtonAnimsInParent(buttonPanelCanvasGroup);

        await UndevelopedPopupController.Instance.ShowAndWaitAsync(token);

        _state = PauseState.Open;
        SetButtonPanelInteractable(true);
        await ForceSelectButtonAsync(firstPauseButton, token);
        UINavigationHelper.Instance?.EndTransition();
    }

    public void OnBackToTitlePressed()
    {
        if (IsTransitioning || _state != PauseState.Open) return;
        PlaySubmitSE();
        ShowQuitConfirmAsync(_cts.Token).Forget();
    }


    private async UniTask ShowRestartConfirmAsync(CancellationToken token)
    {
        UINavigationHelper.Instance?.BeginTransition();
        _state = PauseState.ConfirmRestart;

        SetButtonPanelInteractable(false);
        ResetButtonAnimsInParent(buttonPanelCanvasGroup);

        if (restartConfirmCanvasGroup != null)
        {
            restartConfirmCanvasGroup.gameObject.SetActive(true);
            restartConfirmCanvasGroup.alpha = 0f;
            await restartConfirmCanvasGroup.DOFade(1f, confirmFadeDuration)
                .SetUpdate(true)
                .SetLink(restartConfirmCanvasGroup.gameObject)
                .ToUniTask(cancellationToken: token);
            restartConfirmCanvasGroup.interactable = true;
            restartConfirmCanvasGroup.blocksRaycasts = true;
        }

        await ForceSelectButtonAsync(restartConfirmNoButton, token);
        UINavigationHelper.Instance?.EndTransition();
    }

    private async UniTask HideRestartConfirmAsync(CancellationToken token)
    {
        UINavigationHelper.Instance?.BeginTransition();

        ResetButtonAnimsInParent(restartConfirmCanvasGroup);

        if (restartConfirmCanvasGroup != null)
        {
            restartConfirmCanvasGroup.interactable = false;
            restartConfirmCanvasGroup.blocksRaycasts = false;
            await restartConfirmCanvasGroup.DOFade(0f, confirmFadeDuration)
                .SetUpdate(true)
                .SetLink(restartConfirmCanvasGroup.gameObject)
                .ToUniTask(cancellationToken: token);
            restartConfirmCanvasGroup.gameObject.SetActive(false);
        }

        SetButtonPanelInteractable(true);
        _state = PauseState.Open;
        await ForceSelectButtonAsync(firstPauseButton, token);
        UINavigationHelper.Instance?.EndTransition();
    }

    public void OnRestartConfirmYes()
    {
        if (IsTransitioning) return;
        PlaySubmitSE();

        // 遷移後のシーンで物理演算やUpdate処理が停止した状態を引き継ぐことを防ぐための状態リセット
        Time.timeScale = 1f;

        var gm = GameMaster.Instance;
        if (gm != null)
            gm.LoadSceneAsync(gm.CurrentSceneName);
        else
            Debug.LogError("[PauseController] GameMaster が存在しないため Restart できません。");

        if (AudioManager.Instance != null)
        {
            AudioManager.Instance.StopAllSounds();
        }
    }

    public void OnRestartConfirmNo()
    {
        if (IsTransitioning) return;
        PlayCancelSE();
        HideRestartConfirmAsync(_cts.Token).Forget();
    }


    private async UniTask ShowQuitConfirmAsync(CancellationToken token)
    {
        UINavigationHelper.Instance?.BeginTransition();
        _state = PauseState.ConfirmQuit;

        SetButtonPanelInteractable(false);
        ResetButtonAnimsInParent(buttonPanelCanvasGroup);

        if (quitConfirmCanvasGroup != null)
        {
            quitConfirmCanvasGroup.gameObject.SetActive(true);
            quitConfirmCanvasGroup.alpha = 0f;
            await quitConfirmCanvasGroup.DOFade(1f, confirmFadeDuration)
                .SetUpdate(true)
                .SetLink(quitConfirmCanvasGroup.gameObject)
                .ToUniTask(cancellationToken: token);
            quitConfirmCanvasGroup.interactable = true;
            quitConfirmCanvasGroup.blocksRaycasts = true;
        }

        await ForceSelectButtonAsync(quitConfirmNoButton, token);
        UINavigationHelper.Instance?.EndTransition();
    }

    private async UniTask HideQuitConfirmAsync(CancellationToken token)
    {
        UINavigationHelper.Instance?.BeginTransition();

        ResetButtonAnimsInParent(quitConfirmCanvasGroup);

        if (quitConfirmCanvasGroup != null)
        {
            quitConfirmCanvasGroup.interactable = false;
            quitConfirmCanvasGroup.blocksRaycasts = false;
            await quitConfirmCanvasGroup.DOFade(0f, confirmFadeDuration)
                .SetUpdate(true)
                .SetLink(quitConfirmCanvasGroup.gameObject)
                .ToUniTask(cancellationToken: token);
            quitConfirmCanvasGroup.gameObject.SetActive(false);
        }

        SetButtonPanelInteractable(true);
        _state = PauseState.Open;
        await ForceSelectButtonAsync(firstPauseButton, token);
        UINavigationHelper.Instance?.EndTransition();
    }

    public void OnQuitConfirmYes()
    {
        if (IsTransitioning) return;
        PlaySubmitSE();

        // 遷移後のシーンで物理演算やUpdate処理が停止した状態を引き継ぐことを防ぐための状態リセット
        Time.timeScale = 1f;

        if (GameMaster.Instance != null)
            GameMaster.Instance.LoadSceneAsync("Title");
        else
            SceneManager.LoadScene("Title");

        if (AudioManager.Instance != null)
        {
            AudioManager.Instance.StopAllSounds();
        }
    }

    public void OnQuitConfirmNo()
    {
        if (IsTransitioning) return;
        PlayCancelSE();
        HideQuitConfirmAsync(_cts.Token).Forget();
    }


    private void SetButtonPanelInteractable(bool value)
    {
        if (buttonPanelCanvasGroup == null) return;
        buttonPanelCanvasGroup.interactable = value;
        buttonPanelCanvasGroup.blocksRaycasts = value;
    }

    private async UniTask ForceSelectButtonAsync(GameObject button, CancellationToken token)
    {
        if (UINavigationHelper.Instance != null)
            await UINavigationHelper.Instance.ForceSelectAsync(button, token);
    }

    private void ResetButtonAnimsInParent(Component parent)
    {
        if (UINavigationHelper.Instance != null)
            UINavigationHelper.Instance.ResetAnims(parent);
    }

    private void PlaySubmitSE()
    {
        if (UISelectSFX.Instance != null)
            UISelectSFX.Instance.PlaySubmitSE();
    }

    private void PlayCancelSE()
    {
        if (UISelectSFX.Instance != null)
            UISelectSFX.Instance.PlayCancelSE();
    }
}
