using UnityEngine;
using UnityEngine.SceneManagement;
using Cysharp.Threading.Tasks;
using System;
using System.Threading;
using TMPro;
using DG.Tweening;

/// <summary>
/// プレイヤー敗北時の状態遷移とUI表示を管理する。
/// リトライやタイトルへ戻る等の選択肢を提示し、システム全体のライフサイクルを再構築するためのフローへ繋ぐアーキテクチャ上の役割を担う。
/// </summary>
public class GameOverController : MonoBehaviour
{
    [Header("ゲームオーバーパネル全体")]
    [SerializeField] private CanvasGroup gameOverPanelCanvasGroup;

    [Header("テキスト要素")]
    [Tooltip("「GAME OVER」などのテキスト")]
    [SerializeField] private TextMeshProUGUI gameOverTitleText;

    [Header("ボタンパネル")]
    [SerializeField] private CanvasGroup buttonPanelCanvasGroup;
    [SerializeField] private GameObject firstGameOverButton;

    [Header("アニメーション設定")]
    [SerializeField] private float textFadeDuration = 1.0f;
    [SerializeField] private float buttonDelay = 1.0f;
    [SerializeField] private float buttonFadeDuration = 0.5f;

    [Header("ボタン説明文表示")]
    [Tooltip("ボタンの説明文を表示する UIDescriptionDisplay。未設定の場合は Scene内を自動検索する。")]
    [SerializeField] private UIDescriptionDisplay gameOverDescriptionDisplay;

    private CancellationTokenSource _cts;
    private bool _isShowing = false;

    private void Awake()
    {
        _cts = new CancellationTokenSource();

        if (gameOverPanelCanvasGroup != null)
        {
            gameOverPanelCanvasGroup.alpha = 0f;
            gameOverPanelCanvasGroup.interactable = false;
            gameOverPanelCanvasGroup.blocksRaycasts = false;
            gameOverPanelCanvasGroup.gameObject.SetActive(false);
        }

        if (buttonPanelCanvasGroup != null)
        {
            buttonPanelCanvasGroup.alpha = 0f;
            buttonPanelCanvasGroup.interactable = false;
            buttonPanelCanvasGroup.blocksRaycasts = false;
        }

        if (gameOverDescriptionDisplay == null)
            gameOverDescriptionDisplay = UnityEngine.Object.FindFirstObjectByType<UIDescriptionDisplay>();
    }

    private void OnDestroy()
    {
        _cts?.Cancel();
        _cts?.Dispose();
    }

    public void ShowGameOver()
    {
        if (_isShowing) return;
        _isShowing = true;

        ShowGameOverSequenceAsync(_cts.Token).Forget();
    }

    private async UniTask ShowGameOverSequenceAsync(CancellationToken token)
    {
        if (GameMaster.Instance != null)
        {
            GameMaster.Instance.ChangeState(GameMaster.GameState.Result);
        }

        if (gameOverPanelCanvasGroup != null)
        {
            gameOverPanelCanvasGroup.gameObject.SetActive(true);
            await gameOverPanelCanvasGroup.DOFade(1f, textFadeDuration)
                .SetUpdate(true)
                .SetLink(gameOverPanelCanvasGroup.gameObject)
                .ToUniTask(cancellationToken: token);
        }

        await UniTask.Delay(TimeSpan.FromSeconds(buttonDelay), ignoreTimeScale: true, cancellationToken: token);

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
        if (gameOverPanelCanvasGroup != null)
        {
            gameOverPanelCanvasGroup.interactable = true;
            gameOverPanelCanvasGroup.blocksRaycasts = true;
        }

        await ForceSelectButtonAsync(firstGameOverButton, token);
    }

    private async UniTask ForceSelectButtonAsync(GameObject button, CancellationToken token)
    {
        if (UINavigationHelper.Instance != null)
            await UINavigationHelper.Instance.ForceSelectAsync(button, token);
    }

    public void OnRetryPressed()
    {
        PlaySubmitSE();

        // 次シーンの初期化時に物理演算や各種Update処理が停止した状態を引き継ぐことを防ぐため、明示的にスケールをリセットする
        Time.timeScale = 1f;

        if (GameMaster.Instance != null)
            GameMaster.Instance.LoadSceneAsync(GameMaster.Instance.CurrentSceneName);

        if (AudioManager.Instance != null)
        {
            AudioManager.Instance.StopAllSounds();
        }
    }

    public void OnBackToTitlePressed()
    {
        PlaySubmitSE();

        // 次シーンの初期化時に物理演算や各種Update処理が停止した状態を引き継ぐことを防ぐため、明示的にスケールをリセットする
        Time.timeScale = 1f;

        if (GameMaster.Instance != null)
        {
            GameMaster.Instance.RequestSkipTitleAnimation();
            GameMaster.Instance.LoadSceneAsync("Title");
        }
        else
            SceneManager.LoadScene("Title");

        if (AudioManager.Instance != null)
        {
            AudioManager.Instance.StopAllSounds();
        }
    }

    private void PlaySubmitSE()
    {
        if (UISelectSFX.Instance != null)
            UISelectSFX.Instance.PlaySubmitSE();
    }
}