using UnityEngine;
using UnityEngine.SceneManagement;
using Cysharp.Threading.Tasks;
using System.Threading;
using DG.Tweening;


public class UndevelopedPopupController : MonoBehaviour
{
    public static UndevelopedPopupController Instance { get; private set; }


    [Header("ポップアップパネル")]
    [Tooltip("ポップアップ全体の CanvasGroup")]
    [SerializeField] private CanvasGroup popupCanvasGroup;
    [Tooltip("OK ボタンの GameObject")]
    [SerializeField] private GameObject okButton;
    [SerializeField] private float fadeDuration = 0.25f;


    private CancellationTokenSource _cts;
    private UniTaskCompletionSource  _closeCompletionSource;


    public bool IsOpen { get; private set; }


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
        InitializePanel();
    }


    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (IsOpen) ForceClose();
    }

    private void InitializePanel()
    {
        if (popupCanvasGroup == null) return;
        popupCanvasGroup.alpha          = 0f;
        popupCanvasGroup.interactable   = false;
        popupCanvasGroup.blocksRaycasts = false;
        popupCanvasGroup.gameObject.SetActive(false);
    }



    public async UniTask ShowAndWaitAsync(CancellationToken externalToken)
    {
        _cts?.Cancel();
        _cts?.Dispose();
        _cts = new CancellationTokenSource();
        var internalToken = _cts.Token;

        _closeCompletionSource = new UniTaskCompletionSource();
        IsOpen = true;

        popupCanvasGroup?.gameObject.SetActive(true);

        // ポーズ中（Time.timeScale=0）でもポップアップのアニメーションを正常に再生させるため
        if (popupCanvasGroup != null)
        {
            await popupCanvasGroup
                .DOFade(1f, fadeDuration)
                .SetUpdate(true)
                .ToUniTask(cancellationToken: internalToken);

            popupCanvasGroup.interactable   = true;
            popupCanvasGroup.blocksRaycasts = true;
        }

        if (UINavigationHelper.Instance != null && okButton != null)
            await UINavigationHelper.Instance.ForceSelectAsync(okButton, internalToken);

        await _closeCompletionSource.Task.AttachExternalCancellation(externalToken);
    }


    public void OnCancelInput(CancellationToken callerToken)
    {
        if (!IsOpen) return;
        UISelectSFX.Instance?.PlayCancelSE();
        RequestCloseAsync(callerToken).Forget();
    }



    public void OnOKPressed()
    {
        if (!IsOpen || _cts == null) return;
        if (UISelectSFX.Instance != null) UISelectSFX.Instance.PlaySubmitSE();
        RequestCloseAsync(_cts.Token).Forget();
    }


    private async UniTask RequestCloseAsync(CancellationToken token)
    {
        if (!IsOpen) return;
        IsOpen = false;

        UINavigationHelper.Instance?.BeginTransition();

        if (popupCanvasGroup != null)
        {
            popupCanvasGroup.interactable   = false;
            popupCanvasGroup.blocksRaycasts = false;

            await popupCanvasGroup
                .DOFade(0f, fadeDuration)
                .SetUpdate(true)
                .ToUniTask(cancellationToken: token);

            popupCanvasGroup.gameObject.SetActive(false);
        }

        _closeCompletionSource?.TrySetResult();
    }


    private void ForceClose()
    {
        IsOpen = false;
        if (popupCanvasGroup != null)
        {
            popupCanvasGroup.alpha          = 0f;
            popupCanvasGroup.interactable   = false;
            popupCanvasGroup.blocksRaycasts = false;
            popupCanvasGroup.gameObject.SetActive(false);
        }
        _closeCompletionSource?.TrySetResult();
    }
}
