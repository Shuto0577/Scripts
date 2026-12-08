using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using Cysharp.Threading.Tasks;
using System;
using System.Threading;
using TMPro;
using DG.Tweening;

/// <summary>
/// ステージ選択から難易度決定までの一連のフローを単一画面内で完結させ、ユーザーの操作ステップを最小限に抑えるための制御を担う。
/// </summary>
public class StageSelectController : MonoBehaviour
{

    [Serializable]
    public struct StageInfo
    {
        public string stageName;
        public string sceneName;
        [TextArea(2, 4)]
        public string objective;
        [TextArea(3, 6)]
        public string description;

        [Header("Localization")]
        [Tooltip("ステージ名のローカライズキー（設定時はこちらを優先）")]
        public LocalizedString localizedStageName;
        [Tooltip("目標テキストのローカライズキー（設定時はこちらを優先）")]
        public LocalizedString localizedObjective;
        [Tooltip("ステージ説明のローカライズキー（設定時はこちらを優先）")]
        public LocalizedString localizedDescription;
    }

    [Serializable]
    public struct StageButtonMapping
    {
        public GameObject button;
        public int stageIndex;
    }


    [Serializable]
    public struct StagePanelConfig
    {
        [Header("ステージデータ")]
        public StageInfo[] stages;

        [Header("ステージボタン群")]
        public CanvasGroup canvasGroup;
        public RectTransform rectTransform;
        public GameObject firstButton;
        public StageButtonMapping[] buttonMappings;
    }


    [Header("RSパネル設定")]
    [SerializeField] private StagePanelConfig rsPanel;

    [Header("SSパネル設定")]
    [SerializeField] private StagePanelConfig ssPanel;

    [Header("ステージ情報パネル（右側・共通）")]
    [SerializeField] private CanvasGroup stageInfoPanelCanvasGroup;
    [SerializeField] private TextMeshProUGUI stageNameText;
    [SerializeField] private TextMeshProUGUI objectiveText;
    [SerializeField] private TextMeshProUGUI stageDescriptionText;

    [Header("ベストタイム表示（ステージ情報パネル内）")]
    [Tooltip("Easy難易度のベストタイムを表示するテキスト")]
    [SerializeField] private TextMeshProUGUI bestTimeEasyText;
    [Tooltip("Normal難易度のベストタイムを表示するテキスト")]
    [SerializeField] private TextMeshProUGUI bestTimeNormalText;
    [Tooltip("Hard難易度のベストタイムを表示するテキスト")]
    [SerializeField] private TextMeshProUGUI bestTimeHardText;

    [Header("難易度選択パネル（共通）")]
    [SerializeField] private CanvasGroup difficultyPanelCanvasGroup;
    [SerializeField] private RectTransform difficultyLineTransform;
    [SerializeField] private GameObject firstDifficultyButton;

    [Header("ステージ開始SE（プレイヤー別）")]
    [SerializeField] private AudioClip startSE_R;
    [SerializeField] private AudioClip startSE_S;

    [Header("カメラ設定")]
    [SerializeField] private Camera mainCamera;
    [SerializeField] private float cameraShiftRS = -2f;
    [SerializeField] private float cameraShiftSS = 2f;
    [SerializeField] private float cameraZoomAmount = 1f;
    [SerializeField] private float cameraMoveSpeed = 0.5f;
    [SerializeField] private float difficultyPanelOffsetY = 1f;

    [Header("カメラクランプ（背景範囲）")]
    [Tooltip("背景オブジェクトのRendererを指定すると、そのBoundsをクランプ基準に使用。未指定の場合はMin/Maxを手動設定。")]
    [SerializeField] private Renderer backgroundRenderer;
    [SerializeField] private Vector2 clampMin = new Vector2(-10f, -6f);
    [SerializeField] private Vector2 clampMax = new Vector2(10f, 6f);

    // シーン遷移時のフェード処理の重複と競合を防ぐため、GameMaster側に一任している

    [Header("アニメーション設定")]
    [SerializeField] private float panelFadeDuration = 0.3f;
    [SerializeField] private float slideUpDistance = 100f;       // 下からの浮上距離
    [SerializeField] private float lineExpandDuration = 0.3f;
    [SerializeField] private Ease slideEase = Ease.OutCubic;


    private StagePanelConfig _activePanel;
    private StageInfo[] _currentStages;
    private int _selectedStageIndex = -1;
    private bool _isRS;
    private Vector3 _cameraOriginalPos;
    private float _cameraOriginalSize;
    private Vector3 _cameraShiftedPos;
    private float _rsInitialPosY;
    private float _ssInitialPosY;
    private GameObject _previousSelectedInStage;
    private GameObject _lastSelectedStageButton;
    private Vector2 _infoPanel_OriginalAnchoredPos;
    private Vector2 _infoPanel_OriginalAnchorMin;
    private Vector2 _infoPanel_OriginalAnchorMax;
    private Vector2 _infoPanel_OriginalPivot;



    public bool IsStageSelectVisible { get; private set; }


    public bool IsDifficultySelectVisible { get; private set; }


    public GameObject FirstStageButton => _activePanel.firstButton;


    public CanvasGroup StageSelectCanvasGroup => _activePanel.canvasGroup;


    public event Action OnDifficultySelectOpened;


    public event Action OnDifficultySelectClosed;

    /// <summary>
    /// ロード画面の裏で初期フォーカスを復元する際、対応するボタンオブジェクトの参照が必要になるため定義
    /// </summary>
    public GameObject GetInitialButtonForScene(string sceneName, bool isRS)
    {
        StagePanelConfig panel = isRS ? rsPanel : ssPanel;
        if (panel.stages == null || panel.buttonMappings == null) return null;

        for (int i = 0; i < panel.stages.Length; i++)
        {
            if (panel.stages[i].sceneName == sceneName)
            {
                for (int j = 0; j < panel.buttonMappings.Length; j++)
                {
                    if (panel.buttonMappings[j].stageIndex == i)
                        return panel.buttonMappings[j].button;
                }
                break;
            }
        }
        // 遷移先の整合性が取れない場合に進行不能になるのを防ぐためのフォールバック
        return panel.firstButton;
    }


    private void Start()
    {
        InitPanel(rsPanel);

        InitPanel(ssPanel);

        if (stageInfoPanelCanvasGroup != null)
        {
            stageInfoPanelCanvasGroup.alpha = 0f;
            stageInfoPanelCanvasGroup.gameObject.SetActive(false);

            RectTransform infoRT = stageInfoPanelCanvasGroup.GetComponent<RectTransform>();
            if (infoRT != null)
            {
                _infoPanel_OriginalAnchoredPos = infoRT.anchoredPosition;
                _infoPanel_OriginalAnchorMin = infoRT.anchorMin;
                _infoPanel_OriginalAnchorMax = infoRT.anchorMax;
                _infoPanel_OriginalPivot = infoRT.pivot;
            }
        }

        if (difficultyPanelCanvasGroup != null)
        {
            difficultyPanelCanvasGroup.alpha = 0f;
            difficultyPanelCanvasGroup.interactable = false;
            difficultyPanelCanvasGroup.blocksRaycasts = false;
            difficultyPanelCanvasGroup.gameObject.SetActive(false);
        }

        if (difficultyLineTransform != null)
        {
            difficultyLineTransform.localScale = new Vector3(0f, 1f, 1f);
            difficultyLineTransform.gameObject.SetActive(false);
        }

        if (rsPanel.rectTransform != null)
            _rsInitialPosY = rsPanel.rectTransform.anchoredPosition.y;
        if (ssPanel.rectTransform != null)
            _ssInitialPosY = ssPanel.rectTransform.anchoredPosition.y;

        if (mainCamera != null)
        {
            _cameraOriginalPos = mainCamera.transform.position;
            _cameraOriginalSize = mainCamera.orthographicSize;
        }

        // ゲームプレイ中にオプション等から言語設定が変更された際、再描画を待たずに即座にテキストを更新するため
        LocalizationSettings.SelectedLocaleChanged += OnLocaleChanged;
    }

    private void OnDestroy()
    {
        LocalizationSettings.SelectedLocaleChanged -= OnLocaleChanged;
    }


    private void OnLocaleChanged(UnityEngine.Localization.Locale locale)
    {
        if (IsStageSelectVisible && _selectedStageIndex >= 0)
        {
            UpdateStageInfo(_selectedStageIndex);
        }
    }

    private void InitPanel(StagePanelConfig panel)
    {
        if (panel.canvasGroup != null)
        {
            panel.canvasGroup.alpha = 0f;
            panel.canvasGroup.interactable = false;
            panel.canvasGroup.blocksRaycasts = false;
            panel.canvasGroup.gameObject.SetActive(false);
        }
    }

    private void Update()
    {
        if (!IsStageSelectVisible || IsDifficultySelectVisible) return;

        if (EventSystem.current == null) return;
        GameObject currentSelected = EventSystem.current.currentSelectedGameObject;
        if (currentSelected != _previousSelectedInStage)
        {
            _previousSelectedInStage = currentSelected;
            if (currentSelected != null)
            {
                TryUpdateStageInfoFromButton(currentSelected);
            }
        }
    }



    public async UniTask ShowStageSelectAsync(bool isRS, CancellationToken token)
    {
        _isRS = isRS;
        _activePanel = isRS ? rsPanel : ssPanel;
        _currentStages = _activePanel.stages;
        IsStageSelectVisible = true;
        _selectedStageIndex = -1;

        float initialPosY = isRS ? _rsInitialPosY : _ssInitialPosY;

        float shiftAmount = isRS ? cameraShiftRS : cameraShiftSS;
        if (mainCamera != null)
        {
            _cameraShiftedPos = _cameraOriginalPos + new Vector3(shiftAmount, 0f, 0f);
            _ = mainCamera.transform.DOMove(_cameraShiftedPos, cameraMoveSpeed)
                .SetEase(slideEase)
                .SetUpdate(true)
                .SetLink(mainCamera.gameObject);
        }

        CanvasGroup cg = _activePanel.canvasGroup;
        RectTransform rt = _activePanel.rectTransform;
        if (cg != null && rt != null)
        {
            cg.gameObject.SetActive(true);
            cg.alpha = 0f;
            rt.anchoredPosition = new Vector2(
                rt.anchoredPosition.x,
                initialPosY - slideUpDistance
            );

            Sequence seq = DOTween.Sequence();
            _ = seq.Join(rt.DOAnchorPosY(initialPosY, panelFadeDuration).SetEase(slideEase));
            _ = seq.Join(cg.DOFade(1f, panelFadeDuration));
            _ = seq.SetUpdate(true).SetLink(cg.gameObject);
            await seq.ToUniTask(cancellationToken: token);

            cg.interactable = true;
            cg.blocksRaycasts = true;
        }

        if (stageInfoPanelCanvasGroup != null)
        {
            RectTransform infoRT = stageInfoPanelCanvasGroup.GetComponent<RectTransform>();
            if (infoRT != null)
            {
                if (isRS)
                {
                    infoRT.anchorMin = _infoPanel_OriginalAnchorMin;
                    infoRT.anchorMax = _infoPanel_OriginalAnchorMax;
                    infoRT.pivot = _infoPanel_OriginalPivot;
                    infoRT.anchoredPosition = _infoPanel_OriginalAnchoredPos;
                }
                else
                {
                    // SSパネル時は右側にステージリストが表示されるため、情報パネルが被らないよう左側に配置する
                    infoRT.anchorMin = new Vector2(1f - _infoPanel_OriginalAnchorMin.x, _infoPanel_OriginalAnchorMin.y);
                    infoRT.anchorMax = new Vector2(1f - _infoPanel_OriginalAnchorMax.x, _infoPanel_OriginalAnchorMax.y);
                    infoRT.pivot = new Vector2(1f - _infoPanel_OriginalPivot.x, _infoPanel_OriginalPivot.y);
                    infoRT.anchoredPosition = new Vector2(-_infoPanel_OriginalAnchoredPos.x, _infoPanel_OriginalAnchoredPos.y);
                }
            }
            stageInfoPanelCanvasGroup.gameObject.SetActive(true);
            await stageInfoPanelCanvasGroup.DOFade(1f, panelFadeDuration)
                .SetUpdate(true)
                .SetLink(stageInfoPanelCanvasGroup.gameObject)
                .ToUniTask(cancellationToken: token);
        }

        // 画面表示の最初のフレームではEventSystemによるフォーカス変更が発火せずステージ情報が空欄になるのを防ぐため、強制的に初期化処理を走らせる
        if (_currentStages != null && _currentStages.Length > 0)
        {
            UpdateStageInfo(0);
        }
        if (_activePanel.firstButton != null)
        {
            UnityEngine.EventSystems.EventSystem.current?.SetSelectedGameObject(null);
            await UniTask.Yield(PlayerLoopTiming.Update, token);
            UnityEngine.EventSystems.EventSystem.current?.SetSelectedGameObject(_activePanel.firstButton);
        }
    }

    /// <summary>
    /// ロード画面の裏で初期化を行う際、不要な演出が再生されたりカメラが動いたりして不自然な状態になるのを防ぐ
    /// </summary>
    public void ShowStageSelectInstant(bool isRS, string lastPlayedSceneName)
    {
        _isRS = isRS;
        _activePanel = isRS ? rsPanel : ssPanel;
        _currentStages = _activePanel.stages;
        IsStageSelectVisible = true;

        float initialPosY = isRS ? _rsInitialPosY : _ssInitialPosY;

        if (mainCamera != null)
        {
            float shiftAmount = isRS ? cameraShiftRS : cameraShiftSS;
            _cameraShiftedPos = _cameraOriginalPos + new Vector3(shiftAmount, 0f, 0f);
            mainCamera.transform.position = _cameraShiftedPos;
        }

        CanvasGroup cg = _activePanel.canvasGroup;
        RectTransform rt = _activePanel.rectTransform;
        if (cg != null && rt != null)
        {
            cg.gameObject.SetActive(true);
            cg.alpha = 1f;
            cg.interactable = true;
            cg.blocksRaycasts = true;
            rt.anchoredPosition = new Vector2(rt.anchoredPosition.x, initialPosY);
        }

        if (stageInfoPanelCanvasGroup != null)
        {
            RectTransform infoRT = stageInfoPanelCanvasGroup.GetComponent<RectTransform>();
            if (infoRT != null)
            {
                if (isRS)
                {
                    infoRT.anchorMin = _infoPanel_OriginalAnchorMin;
                    infoRT.anchorMax = _infoPanel_OriginalAnchorMax;
                    infoRT.pivot = _infoPanel_OriginalPivot;
                    infoRT.anchoredPosition = _infoPanel_OriginalAnchoredPos;
                }
                else
                {
                    infoRT.anchorMin = new Vector2(1f - _infoPanel_OriginalAnchorMin.x, _infoPanel_OriginalAnchorMin.y);
                    infoRT.anchorMax = new Vector2(1f - _infoPanel_OriginalAnchorMax.x, _infoPanel_OriginalAnchorMax.y);
                    infoRT.pivot = new Vector2(1f - _infoPanel_OriginalPivot.x, _infoPanel_OriginalPivot.y);
                    infoRT.anchoredPosition = new Vector2(-_infoPanel_OriginalAnchoredPos.x, _infoPanel_OriginalAnchoredPos.y);
                }
            }
            stageInfoPanelCanvasGroup.gameObject.SetActive(true);
            stageInfoPanelCanvasGroup.alpha = 1f;
        }

        int targetIndex = 0;
        if (_currentStages != null)
        {
            for (int i = 0; i < _currentStages.Length; i++)
            {
                if (_currentStages[i].sceneName == lastPlayedSceneName)
                {
                    targetIndex = i;
                    break;
                }
            }
        }
        UpdateStageInfo(targetIndex);

        if (_activePanel.buttonMappings != null)
        {
            for (int i = 0; i < _activePanel.buttonMappings.Length; i++)
            {
                if (_activePanel.buttonMappings[i].stageIndex == targetIndex)
                {
                    _lastSelectedStageButton = _activePanel.buttonMappings[i].button;
                    ApplyCameraZoom(_lastSelectedStageButton);
                    // ロード画面の裏で入力が暴発するのを防ぐため、ここでのフォーカス設定は行わない
                    break;
                }
            }
        }
    }


    public async UniTask HideStageSelectAsync(CancellationToken token)
    {
        IsStageSelectVisible = false;

        if (stageInfoPanelCanvasGroup != null)
        {
            await stageInfoPanelCanvasGroup.DOFade(0f, panelFadeDuration)
                .SetUpdate(true)
                .SetLink(stageInfoPanelCanvasGroup.gameObject)
                .ToUniTask(cancellationToken: token);
            stageInfoPanelCanvasGroup.gameObject.SetActive(false);

            RectTransform infoRT = stageInfoPanelCanvasGroup.GetComponent<RectTransform>();
            if (infoRT != null)
            {
                infoRT.anchorMin = _infoPanel_OriginalAnchorMin;
                infoRT.anchorMax = _infoPanel_OriginalAnchorMax;
                infoRT.pivot = _infoPanel_OriginalPivot;
                infoRT.anchoredPosition = _infoPanel_OriginalAnchoredPos;
            }
        }

        CanvasGroup cg = _activePanel.canvasGroup;
        if (cg != null)
        {
            cg.interactable = false;
            cg.blocksRaycasts = false;
            await cg.DOFade(0f, panelFadeDuration)
                .SetUpdate(true)
                .SetLink(cg.gameObject)
                .ToUniTask(cancellationToken: token);
            cg.gameObject.SetActive(false);
        }

        if (mainCamera != null)
        {
            _ = mainCamera.transform.DOMove(_cameraOriginalPos, cameraMoveSpeed).SetEase(slideEase).SetUpdate(true).SetLink(mainCamera.gameObject);
            _ = mainCamera.DOOrthoSize(_cameraOriginalSize, cameraMoveSpeed).SetEase(slideEase).SetUpdate(true).SetLink(mainCamera.gameObject);
        }

        _previousSelectedInStage = null;
    }


    private void TryUpdateStageInfoFromButton(GameObject button)
    {
        StageButtonMapping[] mappings = _activePanel.buttonMappings;
        if (mappings == null) return;

        for (int i = 0; i < mappings.Length; i++)
        {
            if (mappings[i].button == button)
            {
                int idx = mappings[i].stageIndex;
                UpdateStageInfo(idx);
                _lastSelectedStageButton = button;

                ApplyCameraZoom(button);
                return;
            }
        }
    }

    private int _updateStageInfoTokenId;

    private void UpdateStageInfo(int stageIndex)
    {
        if (_currentStages == null || stageIndex < 0 || stageIndex >= _currentStages.Length) return;

        _selectedStageIndex = stageIndex;
        StageInfo info = _currentStages[stageIndex];

        _updateStageInfoTokenId++;
        UpdateStageInfoAsync(info, _updateStageInfoTokenId).Forget();

        UpdateBestTimeDisplay(info.sceneName);
    }

    private async UniTaskVoid UpdateStageInfoAsync(StageInfo info, int tokenId)
    {
        string stageName = await ResolveLocalizedStringAsync(info.localizedStageName, info.stageName);
        string objective = await ResolveLocalizedStringAsync(info.localizedObjective, info.objective);

        if (tokenId != _updateStageInfoTokenId) return;

        if (stageNameText != null)
            stageNameText.text = stageName;
        if (objectiveText != null)
            objectiveText.text = objective;

        // TODO : ストーリー確定次第、説明文を.csvに書く。現在は空の状態なので、仮置きとして代替テキストを表示させている。
        if (stageDescriptionText != null)
        {
            stageDescriptionText.text = "No Description.";
        }
    }


    private void UpdateBestTimeDisplay(string sceneName)
    {
        if (GameMaster.Instance == null) return;

        bestTimeEasyText?.SetText(FormatBestTime(
            GameMaster.Instance.GetBestTime(sceneName, DifficultyManager.DifficultyLevel.Easy)));
        bestTimeNormalText?.SetText(FormatBestTime(
            GameMaster.Instance.GetBestTime(sceneName, DifficultyManager.DifficultyLevel.Normal)));
        bestTimeHardText?.SetText(FormatBestTime(
            GameMaster.Instance.GetBestTime(sceneName, DifficultyManager.DifficultyLevel.Hard)));
    }


    private static string FormatBestTime(float time)
    {
        if (time < 0f) return "--:--:--";
        int minutes      = Mathf.FloorToInt(time / 60f);
        int seconds      = Mathf.FloorToInt(time % 60f);
        int milliseconds = Mathf.FloorToInt((time * 100f) % 100f);
        return $"{minutes:00}:{seconds:00}:{milliseconds:00}";
    }


    private static async UniTask<string> ResolveLocalizedStringAsync(LocalizedString localizedString, string fallback)
    {
        if (localizedString == null || localizedString.IsEmpty)
            return fallback;

        var handle = localizedString.GetLocalizedStringAsync();
        if (!handle.IsDone)
        {
            await handle.Task;
        }
        return handle.Result;
    }

    private void ApplyCameraZoom(GameObject stageButton)
    {
        if (mainCamera == null || stageButton == null) return;

        Vector3 buttonWorldPos = stageButton.transform.position;
        float targetSize = _cameraOriginalSize - cameraZoomAmount;
        float targetX = (_isRS) ? 3f : -3f;

        Vector3 targetCamPos = ClampCameraPosition(
            new Vector3(buttonWorldPos.x + targetX, buttonWorldPos.y, _cameraShiftedPos.z),
            targetSize
        );

        _ = mainCamera.transform.DOMove(targetCamPos, cameraMoveSpeed).SetEase(slideEase).SetUpdate(true).SetLink(mainCamera.gameObject);
        _ = mainCamera.DOOrthoSize(targetSize, cameraMoveSpeed).SetEase(slideEase).SetUpdate(true).SetLink(mainCamera.gameObject);
    }


    private void ResetCameraZoom()
    {
        if (mainCamera == null) return;
        _ = mainCamera.transform.DOMove(_cameraShiftedPos, cameraMoveSpeed).SetEase(slideEase).SetUpdate(true).SetLink(mainCamera.gameObject);
        _ = mainCamera.DOOrthoSize(_cameraOriginalSize, cameraMoveSpeed).SetEase(slideEase).SetUpdate(true).SetLink(mainCamera.gameObject);
    }

    /// <summary>
    /// 背景の境界外（黒帯）がカメラに映り込んでビジュアルの没入感が損なわれるのを防ぐ
    /// </summary>
    private Vector3 ClampCameraPosition(Vector3 targetPos, float orthoSize)
    {
        Vector2 bgMin, bgMax;
        if (backgroundRenderer != null)
        {
            Bounds bounds = backgroundRenderer.bounds;
            bgMin = new Vector2(bounds.min.x, bounds.min.y);
            bgMax = new Vector2(bounds.max.x, bounds.max.y);
        }
        else
        {
            bgMin = clampMin;
            bgMax = clampMax;
        }

        float halfHeight = orthoSize;
        float halfWidth = orthoSize * mainCamera.aspect;

        float minX = bgMin.x + halfWidth;
        float maxX = bgMax.x - halfWidth;
        float minY = bgMin.y + halfHeight;
        float maxY = bgMax.y - halfHeight;

        // 背景画像よりもカメラの表示範囲が広い環境（超広角アスペクト比など）で、描画の破綻を防ぐため
        float clampedX = minX > maxX ? (bgMin.x + bgMax.x) * 0.5f : Mathf.Clamp(targetPos.x, minX, maxX);
        float clampedY = minY > maxY ? (bgMin.y + bgMax.y) * 0.5f : Mathf.Clamp(targetPos.y, minY, maxY);

        return new Vector3(clampedX, clampedY, targetPos.z);
    }

    // ステージボタン押下（外部から呼ばれる）


    public void OnStageButtonPressed(int stageIndex)
    {
        if (_currentStages == null || stageIndex < 0 || stageIndex >= _currentStages.Length) return;
        _selectedStageIndex = stageIndex;
        ShowDifficultySelectAsync(stageIndex, this.GetCancellationTokenOnDestroy()).Forget();
    }


    private async UniTask ShowDifficultySelectAsync(int stageIndex, CancellationToken token)
    {
        IsDifficultySelectVisible = true;
        OnDifficultySelectOpened?.Invoke();

        if (_lastSelectedStageButton != null && difficultyPanelCanvasGroup != null)
        {
            Vector3 buttonPos = _lastSelectedStageButton.transform.position;
            difficultyPanelCanvasGroup.transform.position = new Vector3(
                buttonPos.x,
                buttonPos.y + difficultyPanelOffsetY,
                buttonPos.z
            );
        }

        if (_lastSelectedStageButton != null && difficultyLineTransform != null)
        {
            Vector3 buttonPos = _lastSelectedStageButton.transform.position;
            difficultyLineTransform.position = new Vector3(
                buttonPos.x,
                buttonPos.y + difficultyPanelOffsetY * 0.5f,
                buttonPos.z
            );
        }

        CanvasGroup cg = _activePanel.canvasGroup;
        if (cg != null)
        {
            cg.interactable = false;
            cg.blocksRaycasts = false;
        }

        if (difficultyLineTransform != null)
        {
            difficultyLineTransform.gameObject.SetActive(true);
            difficultyLineTransform.localScale = new Vector3(0f, 1f, 1f);
            await difficultyLineTransform.DOScaleX(1f, lineExpandDuration)
                .SetEase(Ease.OutCubic)
                .SetUpdate(true)
                .SetLink(difficultyLineTransform.gameObject)
                .ToUniTask(cancellationToken: token);
        }

        if (difficultyPanelCanvasGroup != null)
        {
            difficultyPanelCanvasGroup.gameObject.SetActive(true);
            difficultyPanelCanvasGroup.alpha = 0f;
            await difficultyPanelCanvasGroup.DOFade(1f, panelFadeDuration)
                .SetUpdate(true)
                .SetLink(difficultyPanelCanvasGroup.gameObject)
                .ToUniTask(cancellationToken: token);
            difficultyPanelCanvasGroup.interactable = true;
            difficultyPanelCanvasGroup.blocksRaycasts = true;
        }

        if (firstDifficultyButton != null)
        {
            EventSystem.current.SetSelectedGameObject(null);
            await UniTask.Yield(PlayerLoopTiming.Update, token);
            EventSystem.current.SetSelectedGameObject(firstDifficultyButton);
        }
    }


    public async UniTask HideDifficultySelectAsync(CancellationToken token)
    {
        IsDifficultySelectVisible = false;

        // パネルを閉じた際にボタンのハイライト状態が視覚的に残る不具合を防ぐため
        UINavigationHelper.Instance?.ResetAnims(difficultyPanelCanvasGroup);

        if (difficultyPanelCanvasGroup != null)
        {
            difficultyPanelCanvasGroup.interactable = false;
            difficultyPanelCanvasGroup.blocksRaycasts = false;
            await difficultyPanelCanvasGroup.DOFade(0f, panelFadeDuration)
                .SetUpdate(true)
                .SetLink(difficultyPanelCanvasGroup.gameObject)
                .ToUniTask(cancellationToken: token);
            difficultyPanelCanvasGroup.gameObject.SetActive(false);
        }

        if (difficultyLineTransform != null)
        {
            await difficultyLineTransform.DOScaleX(0f, lineExpandDuration)
                .SetEase(Ease.InCubic)
                .SetUpdate(true)
                .SetLink(difficultyLineTransform.gameObject)
                .ToUniTask(cancellationToken: token);
            difficultyLineTransform.gameObject.SetActive(false);
        }


        CanvasGroup cg = _activePanel.canvasGroup;
        if (cg != null)
        {
            cg.interactable = true;
            cg.blocksRaycasts = true;
        }


        if (_activePanel.firstButton != null && UINavigationHelper.Instance != null)
        {
            await UINavigationHelper.Instance.ForceSelectAsync(_activePanel.firstButton, token);
        }


        OnDifficultySelectClosed?.Invoke();
    }



    public void OnDifficultySelected(int difficulty)
    {
        if (_currentStages == null || _selectedStageIndex < 0 || _selectedStageIndex >= _currentStages.Length) return;
        OnDifficultySelectedAsync(difficulty).Forget();
    }

    private async UniTaskVoid OnDifficultySelectedAsync(int difficulty)
    {
        DifficultyManager.DifficultyLevel level = (DifficultyManager.DifficultyLevel)difficulty;

        if (DifficultyManager.Instance != null)
        {
            DifficultyManager.Instance.SetDifficulty(level);
        }

        string sceneName = _currentStages[_selectedStageIndex].sceneName;

        // シーン遷移後もArcadeModeとしての挙動を維持させるため
        if (GameMaster.Instance != null)
        {
            GameMaster.Instance.SetArcadeMode(true);
            // タイトル画面へ戻った際に、直前にプレイしていたステージを自動選択して再挑戦の利便性を高めるため
            GameMaster.Instance.SetLastPlayedStage(sceneName, _isRS);
            // シーンロード後のイントロ演出で表示するテキストを確保し、遷移後の文字欠けや遅延を防ぐため
            StageInfo selectedStage = _currentStages[_selectedStageIndex];
            string cachedName = await ResolveLocalizedStringAsync(selectedStage.localizedStageName, selectedStage.stageName);
            string cachedObj  = await ResolveLocalizedStringAsync(selectedStage.localizedObjective,  selectedStage.objective);
            GameMaster.Instance.SetSelectedStageInfo(cachedName, cachedObj);
        }

        // シーン遷移後も途切れることなくSEを再生し続けるため、破棄されないUISelectSFXを利用する
        AudioClip clip = _isRS ? startSE_R : startSE_S;
        if (clip != null && UISelectSFX.Instance != null)
        {
            UISelectSFX.Instance.PlayOneShot(clip);
        }

        // シーン遷移時のフェードイン・フェードアウト表示が途中で破棄されてしまうのを防ぐため、DontDestroyOnLoadなGameMasterに処理を委譲する
        if (GameMaster.Instance != null)
        {
            GameMaster.Instance.LoadSceneAsync(sceneName);
        }
        else
        {
            // 開発環境における該当シーンの直接起動時にも進行可能にするためのフォールバック
            SceneManager.LoadScene(sceneName);
        }
    }
}
