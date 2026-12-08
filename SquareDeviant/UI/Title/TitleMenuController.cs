using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using Cysharp.Threading.Tasks;
using System.Threading;
using System;
using TMPro;
using DG.Tweening;

/// <summary>
/// 各メニューパネルの状態と遷移先を一元管理し、複雑化しやすいUIフローの破綻や操作不能バグを防ぐためのコントローラー。
/// </summary>
public class TitleMenuController : MonoBehaviour
{
    [Header("BGM設定")]
    [SerializeField] private AudioClip titleBGM;
    [SerializeField] private AudioClip ambientBGM;

    [Header("メインメニューボタン群")]
    [SerializeField] private CanvasGroup mainMenuCanvasGroup;
    [SerializeField] private RectTransform mainMenuRectTransform;
    [SerializeField] private GameObject firstMainMenuButton;

    [Header("Exitパネル設定")]
    [SerializeField] private CanvasGroup exitPanelCanvasGroup;
    [SerializeField] private GameObject exitDefaultButton;

    [Header("Arcadeサブメニュー設定")]
    [SerializeField] private CanvasGroup arcadeSubMenuCanvasGroup;
    [SerializeField] private RectTransform arcadeSubMenuRectTransform;
    [SerializeField] private GameObject firstArcadeButton;

    [Header("ステージセレクト制御")]
    [SerializeField] private StageSelectController stageSelectController;

    [Header("アニメーション設定")]
    [SerializeField] private float panelFadeDuration = 0.3f;
    [SerializeField] private float slideDistance = 300f;
    [SerializeField] private float slideDuration = 0.4f;
    [SerializeField] private Ease slideEase = Ease.OutCubic;

    [Header("入力設定")]
    [SerializeField] private InputActionReference cancelActionRef;

    [Header("ステージセレクト中に隠すUI")]
    [SerializeField] private CanvasGroup[] hideOnStageSelectGroups;
    [SerializeField] private GameObject[] hideOnStageSelectObjects;

    // マウス操作とゲームパッド操作が混在した際に、最後にフォーカスしたボタンを失って操作不能になるのを防ぐため
    private GameObject _lastSelectedButton;
    private CancellationTokenSource _cts;


    private float _mainMenuInitialPosX;
    private float _arcadeSubMenuInitialPosX;


    private enum MenuState { Main, Exit, Arcade, StageSelect, DifficultySelect, Settings, Popup }
    private MenuState _currentState = MenuState.Main;


    private bool IsTransitioning => UINavigationHelper.Instance != null && UINavigationHelper.Instance.IsTransitioning;
    private bool IsForceSelecting => UINavigationHelper.Instance != null && UINavigationHelper.Instance.IsForceSelecting;

    private void Start()
    {
        _cts = new CancellationTokenSource();


        if (exitPanelCanvasGroup != null)
        {
            exitPanelCanvasGroup.alpha = 0f;
            exitPanelCanvasGroup.interactable = false;
            exitPanelCanvasGroup.blocksRaycasts = false;
            exitPanelCanvasGroup.gameObject.SetActive(false);
        }


        if (arcadeSubMenuCanvasGroup != null)
        {
            arcadeSubMenuCanvasGroup.alpha = 0f;
            arcadeSubMenuCanvasGroup.interactable = false;
            arcadeSubMenuCanvasGroup.blocksRaycasts = false;
            arcadeSubMenuCanvasGroup.gameObject.SetActive(false);
        }


        if (cancelActionRef != null && cancelActionRef.action != null)
        {
            cancelActionRef.action.Enable();
            cancelActionRef.action.performed += OnCancelPerformed;
        }


        if (mainMenuRectTransform != null) _mainMenuInitialPosX = mainMenuRectTransform.anchoredPosition.x;
        if (arcadeSubMenuRectTransform != null) _arcadeSubMenuInitialPosX = arcadeSubMenuRectTransform.anchoredPosition.x;


        if (stageSelectController != null)
        {
            stageSelectController.OnDifficultySelectOpened += () => _currentState = MenuState.DifficultySelect;
            stageSelectController.OnDifficultySelectClosed += () => _currentState = MenuState.StageSelect;
        }

        // ロード画面が明ける前にUI状態を復元しておくことで、画面のチラつきや不自然な遷移を見せないようにするため
        if (GameMaster.Instance != null && GameMaster.Instance.SkipTitleAnimation)
        {
            bool isRS = GameMaster.Instance.LastPlayedIsRS;
            AutoNavigateToStageSelectAsync(isRS, _cts.Token).Forget();
        }

        if (ambientBGM != null && AudioManager.Instance != null)
            AudioManager.Instance.PlayBGM(ambientBGM, 1.0f);
    }

    private void OnDestroy()
    {
        _cts?.Cancel();
        _cts?.Dispose();

        if (cancelActionRef != null && cancelActionRef.action != null)
        {
            cancelActionRef.action.performed -= OnCancelPerformed;
        }
    }

    private void Update()
    {
        if (EventSystem.current == null) return;


        GameObject currentSelected = EventSystem.current.currentSelectedGameObject;
        if (currentSelected != null && _currentState == MenuState.Main)
        {
            _lastSelectedButton = currentSelected;
        }
    }

    // 外部から呼ばれるメソッド


    public void PlayTitleBGM()
    {
        if (AudioManager.Instance != null && titleBGM != null)
            AudioManager.Instance.PlayBGM(titleBGM, 1.0f);
    }


    public GameObject GetLastSelectedButton()
    {
        return _lastSelectedButton;
    }


    public void PlaySubmitSE()
    {
        if (UISelectSFX.Instance != null && !IsTransitioning && !IsForceSelecting)
        {
            UISelectSFX.Instance.PlaySubmitSE();
        }
    }



    public void OnSettingsButtonPressed()
    {
        if (IsTransitioning || IsForceSelecting) return;
        if (_currentState != MenuState.Main) return;
        PlaySubmitSE();
        OpenSettingsAsync(_cts.Token).Forget();
    }


    public void OnUndevelopedButtonPressed()
    {
        if (IsTransitioning || IsForceSelecting) return;
        if (_currentState != MenuState.Main && _currentState != MenuState.Arcade) return;
        PlaySubmitSE();
        ShowUndevelopedPopupAsync(_cts.Token).Forget();
    }

    private async UniTaskVoid OpenSettingsAsync(CancellationToken token)
    {
        if (SettingsController.Instance == null) return;


        UINavigationHelper.Instance?.BeginTransition();
        if (mainMenuCanvasGroup != null)
        {
            mainMenuCanvasGroup.interactable   = false;
            mainMenuCanvasGroup.blocksRaycasts = false;
        }
        ResetButtonAnimsInParent(mainMenuCanvasGroup);
        _currentState = MenuState.Settings;


        await SettingsController.Instance.ShowAndWaitAsync(token);


        _currentState = MenuState.Main;
        if (mainMenuCanvasGroup != null)
        {
            mainMenuCanvasGroup.interactable   = true;
            mainMenuCanvasGroup.blocksRaycasts = true;
        }
        await ForceSelectButtonAsync(_lastSelectedButton ?? firstMainMenuButton, token);
        UINavigationHelper.Instance?.EndTransition();
    }

    private async UniTaskVoid ShowUndevelopedPopupAsync(CancellationToken token)
    {
        if (UndevelopedPopupController.Instance == null) return;

        UINavigationHelper.Instance?.BeginTransition();
        var prevState = _currentState;
        _currentState = MenuState.Popup;

        // ポップアップ表示中に背後のメニューが裏で操作されてしまう進行不能バグや不整合を防ぐため
        CanvasGroup activeMenu = (prevState == MenuState.Arcade) ? arcadeSubMenuCanvasGroup : mainMenuCanvasGroup;
        if (activeMenu != null)
        {
            activeMenu.interactable   = false;
            activeMenu.blocksRaycasts = false;
        }
        ResetButtonAnimsInParent(activeMenu);

        await UndevelopedPopupController.Instance.ShowAndWaitAsync(token);


        _currentState = prevState;
        if (activeMenu != null)
        {
            activeMenu.interactable   = true;
            activeMenu.blocksRaycasts = true;
        }

        GameObject targetBtn = _lastSelectedButton;
        if (targetBtn == null)
            targetBtn = (prevState == MenuState.Arcade) ? firstArcadeButton : firstMainMenuButton;

        await ForceSelectButtonAsync(targetBtn, token);
        UINavigationHelper.Instance?.EndTransition();
    }



    public void OnExitButtonPressed()
    {
        PlaySubmitSE();
        ShowExitPanelAsync(_cts.Token).Forget();
    }

    private async UniTask ShowExitPanelAsync(CancellationToken token)
    {
        _currentState = MenuState.Exit;
        UINavigationHelper.Instance?.BeginTransition();


        if (mainMenuCanvasGroup != null)
        {
            mainMenuCanvasGroup.interactable = false;
            mainMenuCanvasGroup.blocksRaycasts = false;
        }


        ResetButtonAnimsInParent(mainMenuCanvasGroup);

        if (exitPanelCanvasGroup == null) return;

        exitPanelCanvasGroup.gameObject.SetActive(true);
        exitPanelCanvasGroup.interactable = true;
        exitPanelCanvasGroup.blocksRaycasts = true;
        await exitPanelCanvasGroup.DOFade(1f, panelFadeDuration)
            .SetUpdate(true)
            .SetLink(exitPanelCanvasGroup.gameObject)
            .ToUniTask(cancellationToken: token);
        // 誤操作による意図しないゲーム終了を防ぐため、安全な選択肢をデフォルトフォーカスとする
        await ForceSelectButtonAsync(exitDefaultButton, token);
        UINavigationHelper.Instance?.EndTransition();
    }

    private async UniTask HideExitPanelAsync(CancellationToken token)
    {
        if (exitPanelCanvasGroup == null) return;
        UINavigationHelper.Instance?.BeginTransition();

        ResetButtonAnimsInParent(exitPanelCanvasGroup);

        await exitPanelCanvasGroup.DOFade(0f, panelFadeDuration)
            .SetUpdate(true)
            .SetLink(exitPanelCanvasGroup.gameObject)
            .ToUniTask(cancellationToken: token);
        exitPanelCanvasGroup.interactable = false;
        exitPanelCanvasGroup.blocksRaycasts = false;
        exitPanelCanvasGroup.gameObject.SetActive(false);


        if (mainMenuCanvasGroup != null)
        {
            mainMenuCanvasGroup.interactable = true;
            mainMenuCanvasGroup.blocksRaycasts = true;
        }

        _currentState = MenuState.Main;


        await ForceSelectButtonAsync(firstMainMenuButton, token);
        UINavigationHelper.Instance?.EndTransition();
    }


    public void OnExitConfirmed()
    {
        PlaySubmitSE();
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }


    public void OnExitCancelled()
    {
        PlayCancelSE();
        HideExitPanelAsync(_cts.Token).Forget();
    }



    public void OnArcadeButtonPressed()
    {
        PlaySubmitSE();
        TransitionToArcadeAsync(_cts.Token).Forget();
    }


    public void OnRifleistStagePressed()
    {
        if (stageSelectController == null) return;
        PlaySubmitSE();
        ShowStageSelectFromArcadeAsync(true, _cts.Token).Forget();
    }


    public void OnSharpStagePressed()
    {
        if (stageSelectController == null) return;
        PlaySubmitSE();
        ShowStageSelectFromArcadeAsync(false, _cts.Token).Forget();
    }

    private async UniTask ShowStageSelectFromArcadeAsync(bool isRS, CancellationToken token)
    {
        UINavigationHelper.Instance?.BeginTransition();


        ResetButtonAnimsInParent(arcadeSubMenuCanvasGroup);


        if (arcadeSubMenuCanvasGroup != null && arcadeSubMenuRectTransform != null)
        {
            Sequence arcadeOut = DOTween.Sequence();
            _ = arcadeOut.Join(arcadeSubMenuRectTransform.DOAnchorPosX(_arcadeSubMenuInitialPosX - slideDistance, slideDuration).SetEase(slideEase));
            _ = arcadeOut.Join(arcadeSubMenuCanvasGroup.DOFade(0f, slideDuration));
            _ = arcadeOut.SetUpdate(true).SetLink(arcadeSubMenuCanvasGroup.gameObject);
            await arcadeOut.ToUniTask(cancellationToken: token);

            arcadeSubMenuCanvasGroup.interactable = false;
            arcadeSubMenuCanvasGroup.blocksRaycasts = false;
        }


        await FadeHideOnStageSelectAsync(token);


        await stageSelectController.ShowStageSelectAsync(isRS, token);

        _currentState = MenuState.StageSelect;


        await ForceSelectButtonAsync(stageSelectController.FirstStageButton, token);
        UINavigationHelper.Instance?.EndTransition();
    }

    private async UniTask HideStageSelectToArcadeAsync(CancellationToken token)
    {
        UINavigationHelper.Instance?.BeginTransition();


        ResetButtonAnimsInParent(stageSelectController.StageSelectCanvasGroup);
        await stageSelectController.HideStageSelectAsync(token);


        await FadeShowOnStageSelectAsync(token);


        if (arcadeSubMenuCanvasGroup != null && arcadeSubMenuRectTransform != null)
        {
            arcadeSubMenuCanvasGroup.gameObject.SetActive(true);
            Sequence arcadeIn = DOTween.Sequence();
            _ = arcadeIn.Join(arcadeSubMenuRectTransform.DOAnchorPosX(_arcadeSubMenuInitialPosX, slideDuration).SetEase(slideEase));
            _ = arcadeIn.Join(arcadeSubMenuCanvasGroup.DOFade(1f, slideDuration));
            _ = arcadeIn.SetUpdate(true).SetLink(arcadeSubMenuCanvasGroup.gameObject);
            await arcadeIn.ToUniTask(cancellationToken: token);

            arcadeSubMenuCanvasGroup.interactable = true;
            arcadeSubMenuCanvasGroup.blocksRaycasts = true;
        }

        _currentState = MenuState.Arcade;

        await ForceSelectButtonAsync(firstArcadeButton, token);
        UINavigationHelper.Instance?.EndTransition();
    }

    private async UniTask TransitionToArcadeAsync(CancellationToken token)
    {
        if (mainMenuRectTransform == null || arcadeSubMenuCanvasGroup == null || arcadeSubMenuRectTransform == null) return;

        UINavigationHelper.Instance?.BeginTransition();

        ResetButtonAnimsInParent(mainMenuCanvasGroup);


        Sequence mainOut = DOTween.Sequence();
        _ = mainOut.Join(mainMenuRectTransform.DOAnchorPosX(_mainMenuInitialPosX - slideDistance, slideDuration).SetEase(slideEase));
        _ = mainOut.Join(mainMenuCanvasGroup.DOFade(0f, slideDuration));
        _ = mainOut.SetUpdate(true).SetLink(mainMenuCanvasGroup.gameObject);

        await mainOut.ToUniTask(cancellationToken: token);

        mainMenuCanvasGroup.interactable = false;
        mainMenuCanvasGroup.blocksRaycasts = false;


        arcadeSubMenuCanvasGroup.gameObject.SetActive(true);
        arcadeSubMenuRectTransform.anchoredPosition = new Vector2(_arcadeSubMenuInitialPosX + slideDistance, arcadeSubMenuRectTransform.anchoredPosition.y);

        Sequence arcadeIn = DOTween.Sequence();
        _ = arcadeIn.Join(arcadeSubMenuRectTransform.DOAnchorPosX(_arcadeSubMenuInitialPosX, slideDuration).SetEase(slideEase));
        _ = arcadeIn.Join(arcadeSubMenuCanvasGroup.DOFade(1f, slideDuration));
        _ = arcadeIn.SetUpdate(true).SetLink(arcadeSubMenuCanvasGroup.gameObject);

        await arcadeIn.ToUniTask(cancellationToken: token);

        arcadeSubMenuCanvasGroup.interactable = true;
        arcadeSubMenuCanvasGroup.blocksRaycasts = true;

        _currentState = MenuState.Arcade;

        await UniTask.Yield(PlayerLoopTiming.Update, token);


        await ForceSelectButtonAsync(firstArcadeButton, token);
        UINavigationHelper.Instance?.EndTransition();
    }

    private async UniTask TransitionToMainMenuAsync(CancellationToken token)
    {
        if (mainMenuRectTransform == null || arcadeSubMenuCanvasGroup == null || arcadeSubMenuRectTransform == null) return;
        UINavigationHelper.Instance?.BeginTransition();

        ResetButtonAnimsInParent(arcadeSubMenuCanvasGroup);


        Sequence arcadeOut = DOTween.Sequence();
        _ = arcadeOut.Join(arcadeSubMenuRectTransform.DOAnchorPosX(_arcadeSubMenuInitialPosX + slideDistance, slideDuration).SetEase(slideEase));
        _ = arcadeOut.Join(arcadeSubMenuCanvasGroup.DOFade(0f, slideDuration));
        _ = arcadeOut.SetUpdate(true).SetLink(arcadeSubMenuCanvasGroup.gameObject);

        await arcadeOut.ToUniTask(cancellationToken: token);

        arcadeSubMenuCanvasGroup.interactable = false;
        arcadeSubMenuCanvasGroup.blocksRaycasts = false;
        arcadeSubMenuCanvasGroup.gameObject.SetActive(false);


        if (mainMenuCanvasGroup != null)
        {
            mainMenuCanvasGroup.gameObject.SetActive(true);
        }


        Sequence mainIn = DOTween.Sequence();
        _ = mainIn.Join(mainMenuRectTransform.DOAnchorPosX(_mainMenuInitialPosX, slideDuration).SetEase(slideEase));
        _ = mainIn.Join(mainMenuCanvasGroup.DOFade(1f, slideDuration));
        _ = mainIn.SetUpdate(true).SetLink(mainMenuCanvasGroup.gameObject);

        await mainIn.ToUniTask(cancellationToken: token);

        mainMenuCanvasGroup.interactable = true;
        mainMenuCanvasGroup.blocksRaycasts = true;

        _currentState = MenuState.Main;


        await ForceSelectButtonAsync(firstMainMenuButton, token);
        UINavigationHelper.Instance?.EndTransition();
    }


    private void OnCancelPerformed(InputAction.CallbackContext context)
    {
        if (IsTransitioning || IsForceSelecting) return;
        switch (_currentState)
        {
            case MenuState.Exit:
                OnExitCancelled();
                break;
            case MenuState.Arcade:
                PlayCancelSE();
                TransitionToMainMenuAsync(_cts.Token).Forget();
                break;
            case MenuState.StageSelect:
                PlayCancelSE();
                HideStageSelectToArcadeAsync(_cts.Token).Forget();
                break;
            case MenuState.DifficultySelect:
                PlayCancelSE();
                HideDifficultyToStageSelectAsync(_cts.Token).Forget();
                break;
            case MenuState.Settings:
                SettingsController.Instance?.OnCancelInput(_cts.Token);
                break;
            case MenuState.Popup:
                UndevelopedPopupController.Instance?.OnCancelInput(_cts.Token);
                break;
            case MenuState.Main:
                break;
        }
    }

    private async UniTask HideDifficultyToStageSelectAsync(CancellationToken token)
    {
        UINavigationHelper.Instance?.BeginTransition();

        if (stageSelectController != null)
        {
            await stageSelectController.HideDifficultySelectAsync(token);
        }

        _currentState = MenuState.StageSelect;
        UINavigationHelper.Instance?.EndTransition();
    }

    private void PlayCancelSE()
    {
        if (UISelectSFX.Instance != null && !IsTransitioning && !IsForceSelecting)
        {
            UISelectSFX.Instance.PlayCancelSE();
        }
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


    private async UniTask FadeHideOnStageSelectAsync(CancellationToken token)
    {

        if (hideOnStageSelectGroups != null && hideOnStageSelectGroups.Length > 0)
        {
            var seq = DOTween.Sequence().SetUpdate(true).SetLink(gameObject);
            foreach (var cg in hideOnStageSelectGroups)
            {
                if (cg != null)
                    _ = seq.Join(cg.DOFade(0f, panelFadeDuration).SetUpdate(true).SetLink(cg.gameObject));
            }
            await seq.ToUniTask(cancellationToken: token);
            foreach (var cg in hideOnStageSelectGroups)
            {
                if (cg != null)
                {
                    cg.interactable = false;
                    cg.blocksRaycasts = false;
                }
            }
        }


        if (hideOnStageSelectObjects != null)
        {
            foreach (var go in hideOnStageSelectObjects)
            {
                if (go != null) go.SetActive(false);
            }
        }
    }

    private async UniTask FadeShowOnStageSelectAsync(CancellationToken token)
    {

        if (hideOnStageSelectObjects != null)
        {
            foreach (var go in hideOnStageSelectObjects)
            {
                if (go != null) go.SetActive(true);
            }
        }


        if (hideOnStageSelectGroups != null && hideOnStageSelectGroups.Length > 0)
        {
            foreach (var cg in hideOnStageSelectGroups)
            {
                if (cg != null)
                {
                    cg.interactable = true;
                    cg.blocksRaycasts = true;
                }
            }
            var seq = DOTween.Sequence().SetUpdate(true).SetLink(gameObject);
            foreach (var cg in hideOnStageSelectGroups)
            {
                if (cg != null)
                    _ = seq.Join(cg.DOFade(1f, panelFadeDuration).SetUpdate(true).SetLink(cg.gameObject));
            }
            await seq.ToUniTask(cancellationToken: token);
        }
    }

    /// <summary>
    /// ロード画面が明ける前に状態を復元し、演出や遷移アニメーションを見せずに直接プレイできる状態を担保するため
    /// </summary>
    private async UniTaskVoid AutoNavigateToStageSelectAsync(bool isRS, CancellationToken token)
    {
        if (stageSelectController == null) return;

        string lastScene = GameMaster.Instance?.LastPlayedSceneName ?? string.Empty;


        if (arcadeSubMenuCanvasGroup != null && arcadeSubMenuRectTransform != null)
        {
            arcadeSubMenuCanvasGroup.gameObject.SetActive(false);
            arcadeSubMenuCanvasGroup.alpha = 0f;
            arcadeSubMenuRectTransform.anchoredPosition = new Vector2(_arcadeSubMenuInitialPosX - slideDistance, arcadeSubMenuRectTransform.anchoredPosition.y);
        }


        if (mainMenuCanvasGroup != null && mainMenuRectTransform != null)
        {
            mainMenuCanvasGroup.gameObject.SetActive(false);
            mainMenuCanvasGroup.alpha = 0f;
            mainMenuRectTransform.anchoredPosition = new Vector2(_mainMenuInitialPosX - slideDistance, mainMenuRectTransform.anchoredPosition.y);
        }


        if (hideOnStageSelectGroups != null)
        {
            foreach (var cg in hideOnStageSelectGroups)
            {
                if (cg != null) { cg.alpha = 0f; cg.interactable = false; cg.blocksRaycasts = false; }
            }
        }

        if (hideOnStageSelectObjects != null)
        {
            foreach (var go in hideOnStageSelectObjects)
            {
                if (go != null) go.SetActive(false);
            }
        }


        stageSelectController.ShowStageSelectInstant(isRS, lastScene);
        _currentState = MenuState.StageSelect;

        // EventSystemが適切に処理できるタイミングを待ってからフォーカスを当て、入力抜けを防ぐため
        await UniTask.Yield(PlayerLoopTiming.Update, token);

        GameObject targetButton = stageSelectController.GetInitialButtonForScene(lastScene, isRS);
        if (targetButton != null && UnityEngine.EventSystems.EventSystem.current != null)
        {
            UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(null);
            await UniTask.Yield(PlayerLoopTiming.Update, token);
            UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(targetButton);
        }


        GameMaster.Instance?.NotifyTitleReady();

        PlayTitleBGM();
    }
}
