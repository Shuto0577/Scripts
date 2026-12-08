using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Localization.Settings;
using UnityEngine.SceneManagement;
using Cysharp.Threading.Tasks;
using System.Threading;
using TMPro;
using DG.Tweening;


public class SettingsController : MonoBehaviour
{
    public static SettingsController Instance { get; private set; }


    [Header("オーバーレイ / パネル全体")]
    [Tooltip("画面全体を覆う暗転用 CanvasGroup（オーバーレイ）")]
    [SerializeField] private CanvasGroup overlayCanvasGroup;
    [Tooltip("設定パネル本体の CanvasGroup")]
    [SerializeField] private CanvasGroup settingsPanelCanvasGroup;
    [SerializeField] private float fadeDuration = 0.3f;

    [Header("左カラム（カテゴリ選択）")]
    [SerializeField] private CanvasGroup leftColumnCanvasGroup;
    [SerializeField] private GameObject displayCategoryButton;
    [SerializeField] private GameObject soundCategoryButton;
    [SerializeField] private GameObject languageCategoryButton;

    [Header("右カラム（設定内容）")]
    [SerializeField] private CanvasGroup rightColumnCanvasGroup;

    [Header("画面パネル")]
    [SerializeField] private CanvasGroup displayPanelCanvasGroup;
    [Tooltip("画面パネルの最初のフォーカス対象（フルスクリーンボタンなど）")]
    [SerializeField] private GameObject firstDisplayButton;

    [Header("サウンドパネル")]
    [SerializeField] private CanvasGroup soundPanelCanvasGroup;
    [SerializeField] private Slider masterVolumeSlider;
    [SerializeField] private Slider bgmVolumeSlider;
    [SerializeField] private Slider seVolumeSlider;
    [Tooltip("サウンドパネルの最初のフォーカス対象（masterVolumeSliderなど）")]
    [SerializeField] private GameObject firstSoundItem;

    [Header("言語パネル")]
    [SerializeField] private CanvasGroup languagePanelCanvasGroup;
    [Tooltip("言語選択 Dropdown（TMP_Dropdown）。選択肢はコードで Autonym を自動設定します")]
    [SerializeField] private TMP_Dropdown languageDropdown;
    [Tooltip("言語パネルの最初のフォーカス対象（languageDropdown の GameObject）")]
    [SerializeField] private GameObject firstLanguageItem;


    private enum SettingsState { Closed, LeftColumn, RightColumn }
    private enum CategoryType  { None, Language, Sound, Display }

    private SettingsState _state           = SettingsState.Closed;
    private CategoryType  _currentCategory = CategoryType.None;

    private CancellationTokenSource   _cts;
    private UniTaskCompletionSource   _closeCompletionSource;

    // 右カラム非選択時、元の情報を保ちつつ「非アクティブであること」を直感的に伝えるための透明度
    private const float RightColumnDimAlpha = 0.35f;


    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        DontDestroyOnLoad(gameObject);

        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
        SceneManager.sceneLoaded -= OnSceneLoaded;
        _cts?.Cancel();
        _cts?.Dispose();
    }

    private void Start()
    {
        _cts = new CancellationTokenSource();
        InitializePanels();
        InitializeLanguageDropdown();
        BindSliderEvents();
    }


    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (_state != SettingsState.Closed)
            ForceClose();
    }

    private void InitializePanels()
    {
        HideCanvasGroup(overlayCanvasGroup);
        HideCanvasGroup(settingsPanelCanvasGroup);
        HideCanvasGroup(leftColumnCanvasGroup);
        HideCanvasGroup(rightColumnCanvasGroup);
        HideCanvasGroup(languagePanelCanvasGroup);
        HideCanvasGroup(soundPanelCanvasGroup);
        HideCanvasGroup(displayPanelCanvasGroup);
    }

    /// <summary>
    /// 各言語のユーザーが、現在の設定言語を読めなくても自分の言語を選択できるようにするため、Autonym(自称)で選択肢を生成する
    /// </summary>
    private void InitializeLanguageDropdown()
    {
        if (languageDropdown == null) return;

        languageDropdown.ClearOptions();
        languageDropdown.AddOptions(new System.Collections.Generic.List<string>
        {
            "日本語",
            "English",
            "한국어",
            "中文（简体）"
        });

        languageDropdown.SetValueWithoutNotify(LocaleCodeToIndex(
            GameMaster.Instance?.CurrentSettings.localeCode ?? "ja"));

        languageDropdown.onValueChanged.AddListener(OnLanguageDropdownChanged);
    }


    private static int LocaleCodeToIndex(string code) => code switch
    {
        "ja"      => 0,
        "en"      => 1,
        "ko"      => 2,
        "zh-Hans" => 3,
        _         => 0
    };


    private static string IndexToLocaleCode(int index) => index switch
    {
        0 => "ja",
        1 => "en",
        2 => "ko",
        3 => "zh-Hans",
        _ => "ja"
    };

    private void BindSliderEvents()
    {
        // リスナー登録時に意図せず値が変更されてしまう副作用を防ぐため、初期化時にはリスナー登録のみ行い、実際の値同期はパネル表示直前に実行する
        masterVolumeSlider?.onValueChanged.AddListener(OnMasterVolumeChanged);
        bgmVolumeSlider?.onValueChanged.AddListener(OnBGMVolumeChanged);
        seVolumeSlider?.onValueChanged.AddListener(OnSEVolumeChanged);
    }



    public async UniTask ShowAndWaitAsync(CancellationToken externalToken)
    {
        _cts?.Cancel();
        _cts?.Dispose();
        _cts = new CancellationTokenSource();
        var internalToken = _cts.Token;

        _closeCompletionSource = new UniTaskCompletionSource();

        RefreshSliderValues();

        _state           = SettingsState.LeftColumn;
        _currentCategory = CategoryType.Display;

        // SetActive(false) では IButtonAnimResettable.OnDeselect が発火せずハイライトが残留するため、表示前に強制リセットを行う
        UINavigationHelper.Instance?.ResetAnims(settingsPanelCanvasGroup);
        UINavigationHelper.Instance?.ClearGuard();

        overlayCanvasGroup?.gameObject.SetActive(true);
        settingsPanelCanvasGroup?.gameObject.SetActive(true);
        leftColumnCanvasGroup?.gameObject.SetActive(true);
        rightColumnCanvasGroup?.gameObject.SetActive(true);

        // 画面を開いた直後に右カラムが空欄になるのを防ぐため、初期フォーカスに合わせたDisplayカテゴリのプレビューを表示する
        ShowCategoryPreview(CategoryType.Display);

        // ポーズ画面などでTime.timeScale=0になっている場合でも、パネルのアニメーションを正常に再生させるため
        var seq = DOTween.Sequence().SetUpdate(true);
        if (overlayCanvasGroup       != null) _ = seq.Join(overlayCanvasGroup.DOFade(0.65f,                   fadeDuration));
        if (settingsPanelCanvasGroup != null) _ = seq.Join(settingsPanelCanvasGroup.DOFade(1f,                fadeDuration));
        if (leftColumnCanvasGroup    != null) _ = seq.Join(leftColumnCanvasGroup.DOFade(1f,                   fadeDuration));
        if (rightColumnCanvasGroup   != null) _ = seq.Join(rightColumnCanvasGroup.DOFade(RightColumnDimAlpha, fadeDuration));
        await seq.ToUniTask(cancellationToken: internalToken);

        SetInteractable(settingsPanelCanvasGroup, true);
        SetInteractable(leftColumnCanvasGroup,    true);
        SetInteractable(rightColumnCanvasGroup,   false);

        if (UINavigationHelper.Instance != null && displayCategoryButton != null)
            await UINavigationHelper.Instance.ForceSelectAsync(displayCategoryButton, internalToken);

        UINavigationHelper.Instance?.EndTransition();

        await _closeCompletionSource.Task.AttachExternalCancellation(externalToken);
    }


    public void OnCancelInput(CancellationToken callerToken)
    {
        if (_state == SettingsState.Closed) return;

        if (_state == SettingsState.RightColumn)
            ReturnToLeftColumnAsync(callerToken).Forget();
        else
            RequestCloseAsync(callerToken).Forget();
    }


    public bool IsOpen => _state != SettingsState.Closed;



    public void OnLanguageCategorySelected()
    {
        if (_state != SettingsState.LeftColumn) return;
        PreviewCategory(CategoryType.Language);
    }


    public void OnSoundCategorySelected()
    {
        if (_state != SettingsState.LeftColumn) return;
        PreviewCategory(CategoryType.Sound);
    }


    public void OnDisplayCategorySelected()
    {
        if (_state != SettingsState.LeftColumn) return;
        PreviewCategory(CategoryType.Display);
    }


    public void OnLanguageCategoryPressed() => EnterCategoryAsync(CategoryType.Language).Forget();
    public void OnSoundCategoryPressed()    => EnterCategoryAsync(CategoryType.Sound).Forget();
    public void OnDisplayCategoryPressed()  => EnterCategoryAsync(CategoryType.Display).Forget();

    private async UniTaskVoid EnterCategoryAsync(CategoryType category)
    {
        if (_state != SettingsState.LeftColumn || _cts == null) return;
        var token = _cts.Token;

        _currentCategory = category;
        _state           = SettingsState.RightColumn;

        UISelectSFX.Instance?.PlaySubmitSE();

        UINavigationHelper.Instance?.BeginTransition();
        SetInteractable(leftColumnCanvasGroup, false);

        ShowCategoryContent(category);
        SetInteractable(rightColumnCanvasGroup, true);
        rightColumnCanvasGroup?.DOFade(1f, fadeDuration * 0.5f).SetUpdate(true);

        await UniTask.Yield(PlayerLoopTiming.Update, token);

        GameObject firstItem = GetFirstItemInCategory(category);
        if (UINavigationHelper.Instance != null && firstItem != null)
            await UINavigationHelper.Instance.ForceSelectAsync(firstItem, token);

        UINavigationHelper.Instance?.EndTransition();
    }


    private void OnLanguageDropdownChanged(int index)
    {
        ApplyLanguage(IndexToLocaleCode(index));
    }

    private void ApplyLanguage(string code)
    {
        if (GameMaster.Instance == null) return;
        GameMaster.Instance.CurrentSettings.localeCode = code;

        var locale = LocalizationSettings.AvailableLocales.Locales
            .Find(l => l.Identifier.Code == code);

        if (locale != null)
        {
            LocalizationSettings.SelectedLocale = locale;
            Debug.Log($"[SettingsController] 言語を '{locale.Identifier.Code}' に変更しました。");
        }
        else
        {
            Debug.LogWarning($"[SettingsController] ロケール '{code}' が見つかりませんでした。");
        }
    }


    private void OnMasterVolumeChanged(float value)
    {
        if (GameMaster.Instance == null) return;
        GameMaster.Instance.CurrentSettings.masterVolume = value;
        ApplyVolumeNow();
    }

    private void OnBGMVolumeChanged(float value)
    {
        if (GameMaster.Instance == null) return;
        GameMaster.Instance.CurrentSettings.bgmVolume = value;
        ApplyVolumeNow();
    }

    private void OnSEVolumeChanged(float value)
    {
        if (GameMaster.Instance == null) return;
        GameMaster.Instance.CurrentSettings.seVolume = value;
        ApplyVolumeNow();
    }

    private void ApplyVolumeNow()
    {
        if (GameMaster.Instance == null) return;
        var s = GameMaster.Instance.CurrentSettings;
        AudioManager.Instance?.ApplyVolume(s.masterVolume, s.bgmVolume, s.seVolume);
    }


    public void OnFullscreenPressed()
    {
#if UNITY_WEBGL
        return;
#endif
        if (GameMaster.Instance == null) return;
        GameMaster.Instance.CurrentSettings.isFullscreen = true;
        GameMaster.Instance.CurrentSettings.resolutionWidth = 1920;
        GameMaster.Instance.CurrentSettings.resolutionHeight = 1080;
        Screen.SetResolution(1920, 1080, FullScreenMode.FullScreenWindow);
        Debug.Log("[SettingsController] フルスクリーンに変更しました。");
    }

    public void OnWindowedPressed()
    {
#if UNITY_WEBGL
        return;
#endif
        if (GameMaster.Instance == null) return;
        GameMaster.Instance.CurrentSettings.isFullscreen = false;
        GameMaster.Instance.CurrentSettings.resolutionWidth = 1280;
        GameMaster.Instance.CurrentSettings.resolutionHeight = 720;
        Screen.SetResolution(1280, 720, FullScreenMode.Windowed);
        Debug.Log("[SettingsController] ウィンドウモードに変更しました。");
    }


    public void OnCloseButtonPressed()
    {
        if (_cts == null) return;
        if (_state == SettingsState.RightColumn)
            ReturnToLeftColumnAsync(_cts.Token).Forget();
        else if (_state == SettingsState.LeftColumn)
            RequestCloseAsync(_cts.Token).Forget();
    }


    private async UniTask ReturnToLeftColumnAsync(CancellationToken token)
    {
        if (_state != SettingsState.RightColumn) return;
        _state = SettingsState.LeftColumn;

        UISelectSFX.Instance?.PlayCancelSE();

        // パネル間のフォーカス移動中（ForceSelectAsync）にユーザーの追加入力を受け付けないようにし、状態異常を防ぐため
        UINavigationHelper.Instance?.BeginTransition();

        UINavigationHelper.Instance?.ResetAnims(rightColumnCanvasGroup);
        SetInteractable(rightColumnCanvasGroup, false);
        rightColumnCanvasGroup?.DOFade(RightColumnDimAlpha, fadeDuration * 0.5f).SetUpdate(true);

        SetInteractable(leftColumnCanvasGroup, true);

        GameObject targetBtn = GetCategoryButton(_currentCategory);
        if (UINavigationHelper.Instance != null && targetBtn != null)
            await UINavigationHelper.Instance.ForceSelectAsync(targetBtn, token);

        UINavigationHelper.Instance?.EndTransition();
    }

    private async UniTask RequestCloseAsync(CancellationToken token)
    {
        if (_state == SettingsState.Closed) return;
        _state = SettingsState.Closed;

        UISelectSFX.Instance?.PlayCancelSE();

        // 非表示時（SetActive(false)）にOnDeselectが発火せず、次回表示時にハイライトが残留する不具合を防ぐため
        UINavigationHelper.Instance?.ResetAnims(settingsPanelCanvasGroup);
        UINavigationHelper.Instance?.ClearGuard();

        UINavigationHelper.Instance?.BeginTransition();

        GameMaster.Instance?.SaveSystemSettings();

        SetInteractable(settingsPanelCanvasGroup, false);
        SetInteractable(leftColumnCanvasGroup,    false);
        SetInteractable(rightColumnCanvasGroup,   false);

        var seq = DOTween.Sequence().SetUpdate(true);
        if (overlayCanvasGroup       != null) _ = seq.Join(overlayCanvasGroup.DOFade(0f,       fadeDuration));
        if (settingsPanelCanvasGroup != null) _ = seq.Join(settingsPanelCanvasGroup.DOFade(0f, fadeDuration));
        await seq.ToUniTask(cancellationToken: token);

        overlayCanvasGroup?.gameObject.SetActive(false);
        settingsPanelCanvasGroup?.gameObject.SetActive(false);

        _closeCompletionSource?.TrySetResult();
    }


    private void ForceClose()
    {
        _state = SettingsState.Closed;
        UINavigationHelper.Instance?.ResetAnims(settingsPanelCanvasGroup);
        UINavigationHelper.Instance?.ClearGuard();
        if (overlayCanvasGroup       != null) { overlayCanvasGroup.alpha       = 0f; overlayCanvasGroup.gameObject.SetActive(false); }
        if (settingsPanelCanvasGroup != null) { settingsPanelCanvasGroup.alpha = 0f; settingsPanelCanvasGroup.gameObject.SetActive(false); }
        _closeCompletionSource?.TrySetResult();
    }



    private void PreviewCategory(CategoryType category)
    {
        if (_currentCategory == category) return;

        _currentCategory = category;

        ShowCategoryPreview(category);
    }

    private void ShowCategoryPreview(CategoryType category)
    {
        // プレビュー状態では右カラムの要素にフォーカスが当たらない（非アクティブ）ため、アニメーションリセットの負荷を削減する
        HideCanvasGroup(languagePanelCanvasGroup);
        HideCanvasGroup(soundPanelCanvasGroup);
        HideCanvasGroup(displayPanelCanvasGroup);

        CanvasGroup targetPanel = GetCategoryPanel(category);
        if (targetPanel == null) return;

        targetPanel.gameObject.SetActive(true);
        targetPanel.interactable   = false;
        targetPanel.blocksRaycasts = false;
        targetPanel.alpha          = 1f;
    }


    private void ShowCategoryContent(CategoryType category)
    {
        HideCanvasGroup(languagePanelCanvasGroup);
        HideCanvasGroup(soundPanelCanvasGroup);
        HideCanvasGroup(displayPanelCanvasGroup);

        CanvasGroup targetPanel = GetCategoryPanel(category);
        if (targetPanel == null) return;

        targetPanel.gameObject.SetActive(true);
        SetInteractable(targetPanel, true);
        targetPanel.alpha = 1f;
    }


    private void RefreshSliderValues()
    {
        if (GameMaster.Instance == null) return;
        var s = GameMaster.Instance.CurrentSettings;
        masterVolumeSlider?.SetValueWithoutNotify(s.masterVolume);
        bgmVolumeSlider?.SetValueWithoutNotify(s.bgmVolume);
        seVolumeSlider?.SetValueWithoutNotify(s.seVolume);
        languageDropdown?.SetValueWithoutNotify(LocaleCodeToIndex(s.localeCode));
    }


    private static void HideCanvasGroup(CanvasGroup cg)
    {
        if (cg == null) return;
        cg.alpha          = 0f;
        cg.interactable   = false;
        cg.blocksRaycasts = false;
        cg.gameObject.SetActive(false);
    }

    private static void SetInteractable(CanvasGroup cg, bool value)
    {
        if (cg == null) return;
        cg.interactable   = value;
        cg.blocksRaycasts = value;
    }

    private CanvasGroup GetCategoryPanel(CategoryType category) => category switch
    {
        CategoryType.Language => languagePanelCanvasGroup,
        CategoryType.Sound    => soundPanelCanvasGroup,
        CategoryType.Display  => displayPanelCanvasGroup,
        _ => null
    };

    private GameObject GetFirstItemInCategory(CategoryType category) => category switch
    {
        CategoryType.Language => firstLanguageItem,
        CategoryType.Sound    => firstSoundItem,
        CategoryType.Display  => firstDisplayButton,
        _ => null
    };

    private GameObject GetCategoryButton(CategoryType category) => category switch
    {
        CategoryType.Language => languageCategoryButton,
        CategoryType.Sound    => soundCategoryButton,
        CategoryType.Display  => displayCategoryButton,
        _ => null
    };
}
