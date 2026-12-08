using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Localization;
using Cysharp.Threading.Tasks;
using System;
using System.Threading;
using TMPro;
using DG.Tweening;

/// <summary>
/// プレイヤーにゲームモードのコンテキスト（ステージの目的や難易度）を明確に認識させるための演出を管理する。
/// 演出中はゲームループを停止させることで、安全にUI操作とゲームプレイの境界を切り替えるアーキテクチャとなっている。
/// </summary>
public class StageIntroController : MonoBehaviour
{

    // ArcadeMode かどうかは GameMaster から読み取る
    private bool IsArcadeMode => GameMaster.Instance != null && GameMaster.Instance.IsArcadeMode;

    [Header("テキスト要素")]
    [Tooltip("ステージ名テキスト（例: R1 - INTERCEPTOR）")]
    [SerializeField] private TextMeshProUGUI stageNameText;
    [Tooltip("目標テキスト（例: Eliminate 20 Enemies）")]
    [SerializeField] private TextMeshProUGUI objectiveText;
    [Tooltip("難易度テキスト（例: NORMAL）")]
    [SerializeField] private TextMeshProUGUI difficultyText;
    [Tooltip("Press to Fight テキスト")]
    [SerializeField] private TextMeshProUGUI pressToFightText;

    [Header("難易度テキストカラー設定")]
    [SerializeField] private Color easyColor   = Color.green;
    [SerializeField] private Color normalColor = Color.white;
    [SerializeField] private Color hardColor   = Color.red;

    [Header("パネル")]
    [Tooltip("イントロ演出全体を覆うCanvasGroup")]
    [SerializeField] private CanvasGroup introOverlayCanvasGroup;

    [Header("入力設定")]
    [Tooltip("Press to Fight の入力用 InputActionReference（TitleのPressStartと同じSubmit）")]
    [SerializeField] private InputActionReference submitActionRef;

    [Header("アニメーション設定")]
    [SerializeField] private float initialDelay = 0.3f;
    [SerializeField] private float stageNameDuration = 0.5f;
    [SerializeField] private float objectiveDuration = 0.4f;
    [SerializeField] private float elementInterval = 0.6f;
    [SerializeField] private float difficultyDuration = 0.4f;
    [SerializeField] private float pressToFightDelay = 0.5f;
    [SerializeField] private float blinkSpeed = 1.2f;

    [Header("迫力演出設定")]
    [SerializeField] private float stageNameStartScale = 2.5f;
    [SerializeField] private float stageNamePunchStrength = 0.08f;
    [SerializeField] private float objectiveSlideDistance = 200f;
    [SerializeField] private Ease stageNameEase = Ease.OutExpo;
    [SerializeField] private Ease objectiveEase = Ease.OutCubic;

    [Header("SE設定")]
    [SerializeField] private AudioClip introStageNameSE;
    [SerializeField] private AudioClip introObjectiveSE;
    [SerializeField] private AudioClip introStartSE;

    [Header("BGM設定")]
    [Tooltip("このステージで流すBGM")]
    [SerializeField] private AudioClip stageBGM;

    [Header("Localization（キャッシュ未設定時のフォールバック）")]
    [Tooltip("ステージ名のローカライズキー（GameMasterキャッシュが空の場合に使用）")]
    [SerializeField] private LocalizedString localizedStageName;
    [Tooltip("目標テキストのローカライズキー（GameMasterキャッシュが空の場合に使用）")]
    [SerializeField] private LocalizedString localizedObjective;


    private CancellationTokenSource _cts;
    private CancellationTokenSource _blinkCts;
    private bool _submitPressed;
    private bool _isIntroFinished = false;
    private bool _stopBlinking = false;

    public bool IsIntroFinished => _isIntroFinished;

    public event Action OnIntroComplete;

    private void Awake()
    {
        _cts = new CancellationTokenSource();

        if (!IsArcadeMode)
        {
            _isIntroFinished = true;
            if (introOverlayCanvasGroup != null)
                introOverlayCanvasGroup.gameObject.SetActive(false);

            if (stageBGM != null && AudioManager.Instance != null)
                AudioManager.Instance.PlayBGM(stageBGM, 1.0f);

            return;
        }

        SetTextAlpha(stageNameText, 0f);
        SetTextAlpha(objectiveText, 0f);
        SetTextAlpha(difficultyText, 0f);
        SetTextAlpha(pressToFightText, 0f);

        if (introOverlayCanvasGroup != null)
        {
            introOverlayCanvasGroup.alpha = 1f;
            introOverlayCanvasGroup.interactable = true;
            introOverlayCanvasGroup.blocksRaycasts = true;
            introOverlayCanvasGroup.gameObject.SetActive(true);
        }
    }

    private void Start()
    {
        if (!IsArcadeMode) return;

        // イントロ演出中に敵の移動やタイマー等のゲームの進行が裏で行われてしまうのを防ぐため、タイムスケールを完全に停止する
        Time.timeScale = 0f;

        PlayIntroSequenceAsync(_cts.Token).Forget();
    }

    private void OnDestroy()
    {
        _cts?.Cancel();
        _cts?.Dispose();
        _blinkCts?.Cancel();
        _blinkCts?.Dispose();
    }


    private async UniTask PlayIntroSequenceAsync(CancellationToken token)
    {
        _stopBlinking = false;

        if (GameMaster.Instance != null)
        {
            await UniTask.WaitWhile(() => GameMaster.Instance.IsTransitioning, cancellationToken: token);
        }
        await UniTask.Delay(TimeSpan.FromSeconds(initialDelay), ignoreTimeScale: true, cancellationToken: token);

        await ResolveStageTextsAsync(token);

        // 2つのテキストが同時出現するため、SEの重複再生による音割れを防ぐ目的でステージ名側のみ鳴らす
        var nameTask = ShowStageNameAsync(token);
        var objTask  = ShowObjectiveAsync(token);
        await UniTask.WhenAll(nameTask, objTask);

        await UniTask.Delay(TimeSpan.FromSeconds(elementInterval), ignoreTimeScale: true, cancellationToken: token);

        await ShowDifficultyAsync(token);

        await UniTask.Delay(TimeSpan.FromSeconds(pressToFightDelay), ignoreTimeScale: true, cancellationToken: token);

        if (pressToFightText != null)
        {
            await pressToFightText.DOFade(1f, 0.3f)
                .SetUpdate(true)
                .SetLink(pressToFightText.gameObject)
                .ToUniTask(cancellationToken: token);

            _blinkCts = new CancellationTokenSource();
            BlinkPressToFightAsync(_blinkCts.Token).Forget();
        }

        await WaitForSubmitAsync(token);

        _stopBlinking = true;

        if (introStartSE != null && AudioManager.Instance != null)
        {
            AudioManager.Instance.PlaySE(introStartSE);
        }

        if (stageBGM != null && AudioManager.Instance != null)
        {
            AudioManager.Instance.PlayBGM(stageBGM, 1.0f);
        }

        _blinkCts?.Cancel();
        _blinkCts?.Dispose();
        _blinkCts = null;

        Sequence fadeOut = DOTween.Sequence();
        if (stageNameText   != null) _ = fadeOut.Join(stageNameText.DOFade(0f, 0.3f));
        if (objectiveText   != null) _ = fadeOut.Join(objectiveText.DOFade(0f, 0.3f));
        if (difficultyText  != null) _ = fadeOut.Join(difficultyText.DOFade(0f, 0.3f));
        if (pressToFightText != null) _ = fadeOut.Join(pressToFightText.DOFade(0f, 0.3f));
        _ = fadeOut.SetUpdate(true).SetLink(gameObject);
        await fadeOut.ToUniTask(cancellationToken: token);

        if (introOverlayCanvasGroup != null)
        {
            await introOverlayCanvasGroup.DOFade(0f, 0.3f)
                .SetUpdate(true)
                .SetLink(introOverlayCanvasGroup.gameObject)
                .ToUniTask(cancellationToken: token);
            introOverlayCanvasGroup.interactable = false;
            introOverlayCanvasGroup.blocksRaycasts = false;
            introOverlayCanvasGroup.gameObject.SetActive(false);
        }

        Time.timeScale = 1f;

        if (GameMaster.Instance != null)
        {
            GameMaster.Instance.ChangeState(GameMaster.GameState.Gameplay);
        }

        _isIntroFinished = true;
        OnIntroComplete?.Invoke();
    }


    private async UniTask ResolveStageTextsAsync(CancellationToken token)
    {
        if (stageNameText != null)
        {
            string cached = GameMaster.Instance?.CachedStageName;
            if (!string.IsNullOrEmpty(cached))
            {
                stageNameText.text = cached;
            }
            else if (localizedStageName != null && !localizedStageName.IsEmpty)
            {
                var handle = localizedStageName.GetLocalizedStringAsync();
                await handle.Task;
                stageNameText.text = handle.Result;
            }
        }

        if (objectiveText != null)
        {
            string cached = GameMaster.Instance?.CachedObjective;
            if (!string.IsNullOrEmpty(cached))
            {
                objectiveText.text = cached;
            }
            else if (localizedObjective != null && !localizedObjective.IsEmpty)
            {
                var handle = localizedObjective.GetLocalizedStringAsync();
                await handle.Task;
                objectiveText.text = handle.Result;
            }
        }
    }


    /// <summary>
    /// 画面に叩きつけるような物理的な衝撃感を表現し、プレイヤーの闘争心を煽る意図でズームイン演出を採用している。
    /// </summary>
    private async UniTask ShowStageNameAsync(CancellationToken token)
    {
        if (stageNameText == null) return;

        if (introStageNameSE != null && AudioManager.Instance != null)
        {
            AudioManager.Instance.PlaySE(introStageNameSE);
        }

        stageNameText.transform.localScale = Vector3.one * stageNameStartScale;
        SetTextAlpha(stageNameText, 0f);

        Sequence seq = DOTween.Sequence();
        _ = seq.Join(stageNameText.transform.DOScale(Vector3.one, stageNameDuration).SetEase(stageNameEase));
        // スケールアニメーションの終盤には完全に不透明にしておき、着地の衝撃を強調するため早めにフェードを完了させる
        _ = seq.Join(stageNameText.DOFade(1f, stageNameDuration * 0.6f));
        _ = seq.SetUpdate(true).SetLink(stageNameText.gameObject);
        await seq.ToUniTask(cancellationToken: token);

        // 画面に叩きつけるような物理的な衝撃感を表現するためパンチスケールを適用する
        await stageNameText.transform.DOPunchScale(
            Vector3.one * stageNamePunchStrength, 0.2f, 2, 0.5f
        ).SetUpdate(true)
         .SetLink(stageNameText.gameObject)
         .ToUniTask(cancellationToken: token);
    }


    private async UniTask ShowObjectiveAsync(CancellationToken token)
    {
        if (objectiveText == null) return;

        if (introObjectiveSE != null && AudioManager.Instance != null)
        {
            AudioManager.Instance.PlaySE(introObjectiveSE);
        }

        RectTransform rt = objectiveText.GetComponent<RectTransform>();
        if (rt == null) return;

        float originalX = rt.anchoredPosition.x;
        rt.anchoredPosition = new Vector2(originalX - objectiveSlideDistance, rt.anchoredPosition.y);
        SetTextAlpha(objectiveText, 0f);

        Sequence seq = DOTween.Sequence();
        _ = seq.Join(rt.DOAnchorPosX(originalX, objectiveDuration).SetEase(objectiveEase));
        _ = seq.Join(objectiveText.DOFade(1f, objectiveDuration));
        _ = seq.SetUpdate(true).SetLink(objectiveText.gameObject);
        await seq.ToUniTask(cancellationToken: token);
    }


    private async UniTask ShowDifficultyAsync(CancellationToken token)
    {
        if (difficultyText == null) return;

        if (DifficultyManager.Instance != null)
        {
            var difficulty = DifficultyManager.Instance.CurrentDifficulty;
            difficultyText.text = difficulty.ToString().ToUpper();

            Color targetColor = difficulty switch
            {
                DifficultyManager.DifficultyLevel.Easy   => easyColor,
                DifficultyManager.DifficultyLevel.Normal => normalColor,
                DifficultyManager.DifficultyLevel.Hard   => hardColor,
                _ => normalColor
            };
            // Color設定時にアルファ値が1にリセットされて見えてしまうのを防ぐため、明示的に0に設定する
            targetColor.a = 0f;
            difficultyText.color = targetColor;
        }

        difficultyText.transform.localScale = Vector3.one;

        Sequence seq = DOTween.Sequence();
        _ = seq.Join(difficultyText.DOFade(1f, difficultyDuration));
        _ = seq.Join(difficultyText.transform.DOPunchScale(Vector3.one * 0.15f, difficultyDuration, 1, 0.5f));
        _ = seq.SetUpdate(true).SetLink(difficultyText.gameObject);
        await seq.ToUniTask(cancellationToken: token);
    }

    private async UniTask BlinkPressToFightAsync(CancellationToken token)
    {
        try
        {
            while (!token.IsCancellationRequested && !_stopBlinking)
            {
                if (pressToFightText != null)
                {
                    pressToFightText.alpha = Mathf.PingPong(Time.unscaledTime * blinkSpeed, 1.0f);
                }
                await UniTask.Yield(PlayerLoopTiming.Update, token);
            }
        }
        catch (OperationCanceledException) { }
    }


    private async UniTask WaitForSubmitAsync(CancellationToken token)
    {
        if (submitActionRef == null || submitActionRef.action == null) return;

        InputAction submitAction = submitActionRef.action;
        submitAction.Enable();

        _submitPressed = false;
        submitAction.performed += OnSubmitPerformed;

        try
        {
            await UniTask.WaitUntil(() => _submitPressed, cancellationToken: token);
        }
        finally
        {
            submitAction.performed -= OnSubmitPerformed;
        }
    }

    private void OnSubmitPerformed(InputAction.CallbackContext context)
    {
        _submitPressed = true;
    }


    private void SetTextAlpha(TextMeshProUGUI text, float alpha)
    {
        if (text == null) return;
        Color c = text.color;
        c.a = alpha;
        text.color = c;
    }
}
