using UnityEngine;
using UnityEngine.SceneManagement;
using Cysharp.Threading.Tasks;
using System;
using System.Threading;
using TMPro;
using DG.Tweening;

/// <summary>
/// 戦闘結果の集計およびプレイヤーへのフィードバックを担う。
/// モードごとのシーケンスの違い（ArcadeとStoryでのイベント挟み込み有無）を吸収し、
/// 最終的なリザルト表示を統一的に扱うためのレイヤーとして機能する。
/// </summary>
public class ResultController : MonoBehaviour
{

    [Header("リザルトパネル全体")]
    [SerializeField] private CanvasGroup resultPanelCanvasGroup;

    [Header("テキスト要素（順番にアニメーション表示）")]
    [Tooltip("「STAGE CLEAR」等のクリアテキスト")]
    [SerializeField] private TextMeshProUGUI clearTitleText;
    [Tooltip("クリアタイムのラベル（例: Clear Time）")]
    [SerializeField] private TextMeshProUGUI clearTimeLabelText;
    [Tooltip("クリアタイムの数値表示")]
    [SerializeField] private TextMeshProUGUI clearTimeValueText;
    [Tooltip("難易度の表示場所")]
    [SerializeField] private TextMeshProUGUI difficultyText;

    [Header("難易度テキストカラー設定")]
    [SerializeField] private Color easyColor = Color.green;
    [SerializeField] private Color normalColor = Color.white;
    [SerializeField] private Color hardColor = Color.red;

    [Header("ボタンパネル")]
    [SerializeField] private CanvasGroup buttonPanelCanvasGroup;
    [SerializeField] private GameObject firstResultButton;

    [Header("アニメーション設定")]
    [SerializeField] private float elementInterval = 0.4f;
    [SerializeField] private float textFadeDuration = 0.3f;
    [SerializeField] private float textScalePunch = 0.15f;
    [SerializeField] private float buttonFadeDuration = 0.3f;

    [Header("ボタン説明文表示")]
    [Tooltip("ボタンの説明文を表示する UIDescriptionDisplay。未設定の場合は Scene内を自動検索する。")]
    [SerializeField] private UIDescriptionDisplay resultDescriptionDisplay;

    [Header("クリアタイム管理")]
    [Tooltip("ステージ開始からの経過時間を自動計測する")]
    [SerializeField] private bool autoTrackTime = true;

    [Header("NEW RECORD表示")]
    [Tooltip("ベストタイム更新時に表示するテキスト（例: NEW RECORD!!）")]
    [SerializeField] private TextMeshProUGUI newRecordText;


    private CancellationTokenSource _cts;
    private bool _isShowing = false;
    private float _stageStartTime;
    private float _clearTime;
    private bool _isNewRecord = false;

    public bool IsShowing => _isShowing;


    private void Awake()
    {
        _cts = new CancellationTokenSource();

        if (resultPanelCanvasGroup != null)
        {
            resultPanelCanvasGroup.alpha = 0f;
            resultPanelCanvasGroup.interactable = false;
            resultPanelCanvasGroup.blocksRaycasts = false;
            resultPanelCanvasGroup.gameObject.SetActive(false);
        }

        SetTextAlpha(clearTitleText, 0f);
        SetTextAlpha(clearTimeLabelText, 0f);
        SetTextAlpha(clearTimeValueText, 0f);
        SetTextAlpha(difficultyText, 0f);
        SetTextAlpha(newRecordText, 0f);

        if (buttonPanelCanvasGroup != null)
        {
            buttonPanelCanvasGroup.alpha = 0f;
            buttonPanelCanvasGroup.interactable = false;
            buttonPanelCanvasGroup.blocksRaycasts = false;
        }
    }

    private void Start()
    {
        if (autoTrackTime)
        {
            _stageStartTime = Time.time;
        }

        if (resultDescriptionDisplay == null)
            resultDescriptionDisplay = UnityEngine.Object.FindFirstObjectByType<UIDescriptionDisplay>();
    }

    private void OnDestroy()
    {
        _cts?.Cancel();
        _cts?.Dispose();
    }

    // 外部から呼ばれるAPI

    public void ShowResult()
    {
        if (_isShowing) return;
        _isShowing = true;

        _clearTime = Time.time - _stageStartTime;

        _isNewRecord = false;
        if (GameMaster.Instance != null && DifficultyManager.Instance != null)
        {
            string sceneName = GameMaster.Instance.CurrentSceneName;
            var difficulty = DifficultyManager.Instance.CurrentDifficulty;
            _isNewRecord = GameMaster.Instance.TryUpdateBestTime(sceneName, difficulty, _clearTime);
        }

        ShowResultSequenceAsync(_cts.Token).Forget();
    }

    public void SetClearTime(float time)
    {
        _clearTime = time;
    }


    private async UniTask ShowResultSequenceAsync(CancellationToken token)
    {
        if (GameMaster.Instance != null)
        {
            GameMaster.Instance.ChangeState(GameMaster.GameState.Result);
        }

        if (resultPanelCanvasGroup != null)
        {
            resultPanelCanvasGroup.gameObject.SetActive(true);
            await resultPanelCanvasGroup.DOFade(1f, textFadeDuration)
                .SetUpdate(true)
                .SetLink(resultPanelCanvasGroup.gameObject)
                .ToUniTask(cancellationToken: token);
        }

        if (difficultyText != null && DifficultyManager.Instance != null)
        {
            var difficulty = DifficultyManager.Instance.CurrentDifficulty;
            difficultyText.text = difficulty.ToString();
            
            switch (difficulty)
            {
                case DifficultyManager.DifficultyLevel.Easy:
                    difficultyText.color = easyColor;
                    break;
                case DifficultyManager.DifficultyLevel.Normal:
                    difficultyText.color = normalColor;
                    break;
                case DifficultyManager.DifficultyLevel.Hard:
                    difficultyText.color = hardColor;
                    break;
            }
            SetTextAlpha(difficultyText, 0f); // 色を設定するとアルファが変わる可能性があるため再設定
        }

        await ShowTextWithPunchAsync(clearTitleText, token);
        await UniTask.Delay(TimeSpan.FromSeconds(elementInterval), ignoreTimeScale: true, cancellationToken: token);

        if (difficultyText != null)
        {
            await ShowTextWithPunchAsync(difficultyText, token);
            await UniTask.Delay(TimeSpan.FromSeconds(elementInterval), ignoreTimeScale: true, cancellationToken: token);
        }

        await ShowTextWithPunchAsync(clearTimeLabelText, token);

        if (clearTimeValueText != null)
        {
            await ShowTimeCountUpAsync(clearTimeValueText, _clearTime, token);
        }

        if (_isNewRecord)
        {
            await ShowTextWithPunchAsync(newRecordText, token);
        }
        await UniTask.Delay(TimeSpan.FromSeconds(elementInterval), ignoreTimeScale: true, cancellationToken: token);

        if (buttonPanelCanvasGroup != null)
        {
            await buttonPanelCanvasGroup.DOFade(1f, buttonFadeDuration)
                .SetUpdate(true)
                .SetLink(buttonPanelCanvasGroup.gameObject)
                .ToUniTask(cancellationToken: token);
            buttonPanelCanvasGroup.interactable = true;
            buttonPanelCanvasGroup.blocksRaycasts = true;
        }

        // 親CanvasGroupがinteractable=falseのままだと、UINavigationHelper側でのForceSelect時にOnSelectイベントが発火せずScaleGlow等のUIフィードバックが機能しなくなるのを防ぐため、事前にレイキャストを有効化している
        if (resultPanelCanvasGroup != null)
        {
            resultPanelCanvasGroup.interactable = true;
            resultPanelCanvasGroup.blocksRaycasts = true;
        }

        await ForceSelectButtonAsync(firstResultButton, token);
    }


    private async UniTask ShowTextWithPunchAsync(TextMeshProUGUI text, CancellationToken token)
    {
        if (text == null) return;

        text.transform.localScale = Vector3.one;

        Sequence seq = DOTween.Sequence();
        _ = seq.Join(text.DOFade(1f, textFadeDuration));
        _ = seq.Join(text.transform.DOPunchScale(Vector3.one * textScalePunch, textFadeDuration, 1, 0.5f));
        _ = seq.SetUpdate(true).SetLink(text.gameObject);
        await seq.ToUniTask(cancellationToken: token);
    }

    private async UniTask ShowTimeCountUpAsync(TextMeshProUGUI text, float targetTime, CancellationToken token)
    {
        if (text == null) return;

        text.alpha = 0f;
        await text.DOFade(1f, textFadeDuration * 0.5f)
            .SetUpdate(true)
            .SetLink(text.gameObject)
            .ToUniTask(cancellationToken: token);

        // 演出のテンポを保つため、タイムの長さに関わらず1.0秒の固定時間でカウントアップを完了させる
        float countUpDuration = 1.0f;
        float elapsed = 0f;

        while (elapsed < countUpDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / countUpDuration);
            // 単調な線形変化を避け、終盤に向けて数字の更新が遅くなるOutQuartのイージングを適用することで、プレイヤーの期待感を高める演出意図
            float easedT = 1f - Mathf.Pow(1f - t, 4f);
            float displayTime = targetTime * easedT;
            text.text = FormatTime(displayTime);
            await UniTask.Yield(PlayerLoopTiming.Update, token);
        }

        text.text = FormatTime(targetTime);

        await text.transform.DOPunchScale(Vector3.one * textScalePunch, 0.2f, 1, 0.5f)
            .SetUpdate(true)
            .SetLink(text.gameObject)
            .ToUniTask(cancellationToken: token);
    }

    private string FormatTime(float timeInSeconds)
    {
        int minutes = Mathf.FloorToInt(timeInSeconds / 60f);
        int seconds = Mathf.FloorToInt(timeInSeconds % 60f);
        int milliseconds = Mathf.FloorToInt((timeInSeconds * 100f) % 100f);
        return $"{minutes:00}:{seconds:00}.{milliseconds:00}";
    }

    // ボタンコールバック（Inspectorから設定）

    public void OnRestartPressed()
    {
        PlaySubmitSE();

        // 遷移後のシーンで物理演算やUpdate処理が停止した状態を引き継ぐことを防ぐための状態リセット
        Time.timeScale = 1f;

        var gm = GameMaster.Instance;
        if (gm != null)
            gm.LoadSceneAsync(gm.CurrentSceneName);
        else
            Debug.LogError("[ResultController] GameMaster が存在しないため Restart できません。");

        if (AudioManager.Instance != null)
        {
            AudioManager.Instance.StopAllSounds();
        }
    }

    public void OnBackToTitlePressed()
    {
        PlaySubmitSE();

        // 遷移後のシーンで物理演算やUpdate処理が停止した状態を引き継ぐことを防ぐための状態リセット
        Time.timeScale = 1f;

        if (GameMaster.Instance != null)
        {
            GameMaster.Instance.RequestSkipTitleAnimation();
            GameMaster.Instance.LoadSceneAsync("Title");
        }
        else
        {
            SceneManager.LoadScene("Title");
        }

        if (AudioManager.Instance != null)
        {
            AudioManager.Instance.StopAllSounds();
        }
    }


    private void SetTextAlpha(TextMeshProUGUI text, float alpha)
    {
        if (text == null) return;
        Color c = text.color;
        c.a = alpha;
        text.color = c;
    }

    private async UniTask ForceSelectButtonAsync(GameObject button, CancellationToken token)
    {
        if (UINavigationHelper.Instance != null)
            await UINavigationHelper.Instance.ForceSelectAsync(button, token);
    }

    private void PlaySubmitSE()
    {
        if (UISelectSFX.Instance != null)
            UISelectSFX.Instance.PlaySubmitSE();
    }
}
