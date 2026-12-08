using UnityEngine;
using UnityEngine.UI;
using Cysharp.Threading.Tasks;
using System.Threading;
using System;
using DG.Tweening;
using TMPro;
using UnityEngine.InputSystem;

public class LoadingScreenController : MonoBehaviour
{
    public static LoadingScreenController Instance { get; private set; }

    private enum LoadingPattern { HyphenCatExtension, VoidCatCircular }
    private LoadingPattern _currentPattern;

    [Header("UI参照")]
    [SerializeField] private CanvasGroup rootCanvasGroup;
    [SerializeField] private TextMeshProUGUI pressEnterText;
    [SerializeField] private InputActionReference submitActionRef;
    private bool _submitPressed;
    private CancellationTokenSource _blinkCts;

    [Header("アニメーション設定")]
    [SerializeField] private float fadeDuration = 0.3f;
    [SerializeField] private float minLoadDuration = 2.0f;

    [Header("HyphenCat演出設定")]
    [SerializeField] private GameObject hyphenCatPanel;
    [SerializeField] private RectTransform hyphenCatBodyRect;
    [SerializeField] private float minBodyWidth = 20f;
    [SerializeField] private float maxBodyWidth = 400f;

    [Header("VoidCat演出設定")]
    [SerializeField] private GameObject voidCatPanel;
    [SerializeField] private Image circularGaugeBar;
    [SerializeField] private CanvasGroup voidCatPrefabGroup;

    [Header("操作説明パネル設定")]
    [SerializeField] private GameObject rifleistInstructionPanel;
    [SerializeField] private GameObject sharpInstructionPanel;

    [Header("Tips（豆知識）設定")]
    [Tooltip("Tipsパネルを管理するコンポーネント。ロード画面Prefab内に配置してアサインする。")]
    [SerializeField] private LoadingTipsController tipsController;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        DontDestroyOnLoad(gameObject);

        if (rootCanvasGroup != null)
        {
            rootCanvasGroup.alpha = 0f;
            rootCanvasGroup.interactable = false;
            rootCanvasGroup.blocksRaycasts = false;
        }
    }

    private void OnDestroy()
    {
        _blinkCts?.Cancel();
        _blinkCts?.Dispose();
    }

    public void ShowImmediate()
    {
        if (rootCanvasGroup == null) return;
        rootCanvasGroup.alpha = 1f;
        rootCanvasGroup.interactable = true;
        rootCanvasGroup.blocksRaycasts = true;

        _currentPattern = (LoadingPattern)UnityEngine.Random.Range(0, 2);
        SetupPattern(_currentPattern);
        UpdateProgressUI(0f);
        
        if (pressEnterText != null) pressEnterText.alpha = 0f;
    }

    public async UniTask WaitForLoadAsync(AsyncOperation op, CancellationToken token)
    {
        if (op == null) return;

        op.allowSceneActivation = false;

        // シーンロード中はTime.timeScaleが0になるため、実時間ベースで進行を管理する
        float startTime = Time.realtimeSinceStartup;
        bool isComplete = false;

        while (!isComplete)
        {
            float elapsed = Time.realtimeSinceStartup - startTime;
            float actualProgress = Mathf.Clamp01(op.progress / 0.9f);

            float timeProgress = Mathf.Clamp01(elapsed / minLoadDuration);

            // ロードが速すぎる場合にUIアニメーションが飛ぶのを防ぐため、最低待機時間による制約をかける
            float displayProgress = Mathf.Min(actualProgress, timeProgress);

            UpdateProgressUI(displayProgress);

            if (actualProgress >= 1f && elapsed >= minLoadDuration)
            {
                isComplete = true;
            }

            if (token.IsCancellationRequested) break;
            await UniTask.Yield(PlayerLoopTiming.Update, token);
        }

        UpdateProgressUI(1f);

        if (pressEnterText != null)
        {
            pressEnterText.alpha = 0f;
            _blinkCts = new CancellationTokenSource();
            BlinkPressEnterAsync(_blinkCts.Token).Forget();
        }

        if (submitActionRef != null && submitActionRef.action != null)
        {
            var submitAction = submitActionRef.action;
            submitAction.Enable();
            _submitPressed = false;
            
            Action<InputAction.CallbackContext> onPerformed = (ctx) => _submitPressed = true;
            submitAction.performed += onPerformed;

            try
            {
                await UniTask.WaitUntil(() => _submitPressed || token.IsCancellationRequested, cancellationToken: token);
            }
            finally
            {
                submitAction.performed -= onPerformed;
            }
        }
        else
        {
            // フォールバック（設定忘れ対策）
            await UniTask.Delay(TimeSpan.FromSeconds(1.0f), cancellationToken: token);
        }

        op.allowSceneActivation = true;
        await op.ToUniTask(cancellationToken: token);
    }

    public async UniTask HideAsync(CancellationToken token)
    {
        _blinkCts?.Cancel();
        tipsController?.Hide();

        if (rootCanvasGroup == null) return;

        await rootCanvasGroup.DOFade(0f, fadeDuration)
            .SetUpdate(true)
            .SetLink(gameObject)
            .ToUniTask(cancellationToken: token);

        rootCanvasGroup.interactable = false;
        rootCanvasGroup.blocksRaycasts = false;
    }

    private void SetupPattern(LoadingPattern pattern)
    {
        if (hyphenCatPanel != null) hyphenCatPanel.SetActive(false);
        if (voidCatPanel != null) voidCatPanel.SetActive(false);

        if (pattern == LoadingPattern.HyphenCatExtension)
        {
            if (hyphenCatPanel != null) hyphenCatPanel.SetActive(true);
        }
        else if (pattern == LoadingPattern.VoidCatCircular)
        {
            if (voidCatPanel != null) voidCatPanel.SetActive(true);
        }

        if (rifleistInstructionPanel != null) rifleistInstructionPanel.SetActive(false);
        if (sharpInstructionPanel != null) sharpInstructionPanel.SetActive(false);

        if (GameMaster.Instance != null)
        {
            bool isRS = GameMaster.Instance.LastPlayedIsRS;
            if (isRS)
            {
                if (rifleistInstructionPanel != null) rifleistInstructionPanel.SetActive(true);
            }
            else
            {
                if (sharpInstructionPanel != null) sharpInstructionPanel.SetActive(true);
            }

            tipsController?.Show(isRS);
        }
        else
        {
            // GameMaster が存在しない場合（開発用直接起動など）はデフォルトでRSを表示
            tipsController?.Show(true);
        }
    }

    private async UniTask BlinkPressEnterAsync(CancellationToken token)
    {
        try
        {
            float blinkSpeed = 2f;
            while (!token.IsCancellationRequested)
            {
                if (pressEnterText != null)
                {
                    pressEnterText.alpha = Mathf.PingPong(Time.unscaledTime * blinkSpeed, 1.0f);
                }
                await UniTask.Yield(PlayerLoopTiming.Update, token);
            }
        }
        catch (OperationCanceledException) { }
    }

    private void UpdateProgressUI(float progressValue)
    {
        if (_currentPattern == LoadingPattern.HyphenCatExtension)
        {
            if (hyphenCatBodyRect != null)
            {
                float currentWidth = Mathf.Lerp(minBodyWidth, maxBodyWidth, progressValue);
                hyphenCatBodyRect.sizeDelta = new Vector2(currentWidth, hyphenCatBodyRect.sizeDelta.y);
            }
        }
        else if (_currentPattern == LoadingPattern.VoidCatCircular)
        {
            if (circularGaugeBar != null) circularGaugeBar.fillAmount = progressValue;
            if (voidCatPrefabGroup != null) voidCatPrefabGroup.alpha = progressValue;
        }
    }
}
