using System;
using System.Threading;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.InputSystem;
using Cysharp.Threading.Tasks;
using DG.Tweening;
using TMPro;

/// <summary>
/// ローディング画面中にキャラクター別のTips（豆知識）を表示・切り替える。
/// LoadingScreenController から Show / Hide を呼び出して制御する。
/// </summary>
public class LoadingTipsController : MonoBehaviour
{
    [Header("Tipsデータ（RS）")]
    [SerializeField] private LocalizedString[] rsTips;

    [Header("Tipsデータ（SS）")]
    [SerializeField] private LocalizedString[] ssTips;

    [Header("UI参照")]
    [Tooltip("Tipsテキストを表示するTextMeshProUGUI")]
    [SerializeField] private TextMeshProUGUI tipsText;

    [Tooltip("ページインジケーター「・」のTextMeshProUGUI配列。Tipsの最大個数分用意する。")]
    [SerializeField] private TextMeshProUGUI[] dotTexts;

    [Header("ドット設定")]
    [Tooltip("現在表示中のTipsに対応するドットの色（ハイライト）")]
    [SerializeField] private Color dotActiveColor = Color.white;
    [Tooltip("非アクティブなドットの色")]
    [SerializeField] private Color dotInactiveColor = Color.black;
    [Tooltip("ドットのフェード時間（秒）")]
    [SerializeField] private float dotFadeDuration = 0.2f;

    [Header("入力設定")]
    [Tooltip("UIアクションマップの Move アクションを指定する")]
    [SerializeField] private InputActionReference navigateActionRef;

    [Tooltip("入力連続発火を防ぐクールダウン（秒）")]
    [SerializeField] private float inputCooldown = 0.25f;

    [Header("自動切り替え設定")]
    [Tooltip("Tips を自動で次へ切り替える間隔（秒）。0 以下なら自動切り替え無効。")]
    [SerializeField] private float autoChangeDuration = 4f;

    private LocalizedString[] _currentTips;
    private int _currentIndex;
    private bool _isActive;
    private float _lastInputTime = -999f;

    // 自動切り替えループのキャンセルトークン
    private CancellationTokenSource _autoChangeCts;

    // Show() の非同期初期化処理用キャンセルトークン
    private CancellationTokenSource _showCts;

    // 現在 StringChanged を登録している LocalizedString
    private LocalizedString _subscribedLocalizedString;

    private void Start()
    {
        // 最初のシーン遷移時（timeScale=0 かつ シーン非同期ロード中）に
        // 初めてテーブルをロードしようとするとコールバックが間に合わない問題を防ぐため、
        // インスタンス化された直後にテーブルを事前ロードしてキャッシュに乗せておく
        PreloadTipsTableAsync().Forget();
    }

    private async UniTaskVoid PreloadTipsTableAsync()
    {
        try
        {
            if (!LocalizationSettings.InitializationOperation.IsDone)
            {
                await LocalizationSettings.InitializationOperation.ToUniTask();
            }

            // "Tips" コレクションのテーブルを明示的に事前ロードする
            var handle = LocalizationSettings.StringDatabase.GetTableAsync("Tips");
            await handle.ToUniTask();
            Debug.Log("[LoadingTipsController] Tipsテーブルの事前ロード完了");
        }
        catch (Exception e)
        {
            Debug.LogError($"[LoadingTipsController] Tipsテーブル事前ロード中にエラー: {e.Message}");
        }
    }

    private void OnDestroy()
    {
        StopAutoChange();
        CancelShow();
        UnsubscribeStringChanged();
    }

    /// <summary>
    /// ロード開始時に LoadingScreenController から呼ぶ。
    /// isRS が true なら RS 用 Tips、false なら SS 用 Tips を使用する。
    /// LocalizationSettings の初期化完了を待ってから Tips を表示する。
    /// </summary>
    public void Show(bool isRS)
    {
        Debug.Log($"[LoadingTipsController] Show(isRS: {isRS}) 呼ばれました");
        _currentTips = isRS ? rsTips : ssTips;

        // Tips が未設定または空なら非表示にして早期リターン
        if (_currentTips == null || _currentTips.Length == 0)
        {
            Debug.LogWarning("[LoadingTipsController] Tipsデータが空です");
            gameObject.SetActive(false);
            return;
        }

        gameObject.SetActive(true);
        _currentIndex = 0;
        _isActive = true;
        _lastInputTime = -999f;

        // ドットの初期化（Tipsの個数に合わせて表示/非表示）
        InitializeDots();

        // 自動切り替えループを開始
        StartAutoChange();

        // Localization 初期化完了を待ってから最初の Tips を表示（非同期）
        CancelShow();
        _showCts = new CancellationTokenSource();
        ShowAfterLocalizationInitAsync(_showCts.Token).Forget();
    }

    /// <summary>
    /// ロード終了時（HideAsync 内）に LoadingScreenController から呼ぶ。
    /// </summary>
    public void Hide()
    {
        Debug.Log("[LoadingTipsController] Hide 呼ばれました");
        _isActive = false;
        StopAutoChange();
        CancelShow();
        UnsubscribeStringChanged();
        gameObject.SetActive(false);
    }

    private void Update()
    {
        if (!_isActive) return;
        if (_currentTips == null || _currentTips.Length <= 1) return;
        if (navigateActionRef == null || navigateActionRef.action == null) return;

        // Time.timeScale = 0 の状態なので unscaledTime を使用
        if (Time.unscaledTime - _lastInputTime < inputCooldown) return;

        Vector2 nav = navigateActionRef.action.ReadValue<Vector2>();

        if (nav.x > 0.5f)
        {
            Navigate(1);
        }
        else if (nav.x < -0.5f)
        {
            Navigate(-1);
        }
    }

    private void Navigate(int direction)
    {
        int prevIndex = _currentIndex;
        _currentIndex = (_currentIndex + direction + _currentTips.Length) % _currentTips.Length;
        _lastInputTime = Time.unscaledTime;

        UpdateDots(prevIndex, _currentIndex);

        ShowTip(_currentIndex);

        // 手動操作後はタイマーをリセットして再開（操作直後にすぐ自動切り替えされないようにする）
        StartAutoChange();
    }

    /// <summary>
    /// LocalizationSettings の初期化（Locale 確定）を待ってから最初の Tip を表示する。
    /// </summary>
    private async UniTaskVoid ShowAfterLocalizationInitAsync(CancellationToken ct)
    {
        try
        {
            // 1. LocalizationSettings の初期化完了を待つ
            if (!LocalizationSettings.InitializationOperation.IsDone)
            {
                Debug.Log("[LoadingTipsController] InitializationOperation 待機中...");
                await UniTask.WaitUntil(
                    () => LocalizationSettings.InitializationOperation.IsDone,
                    PlayerLoopTiming.Update,
                    ct);
                if (ct.IsCancellationRequested || !_isActive) return;
            }

            // 2. SelectedLocale が確定するまで待つ
            if (LocalizationSettings.SelectedLocale == null)
            {
                Debug.Log("[LoadingTipsController] SelectedLocale 確定待機中...");
                await UniTask.WaitUntil(
                    () => LocalizationSettings.SelectedLocale != null,
                    PlayerLoopTiming.Update,
                    ct);
                if (ct.IsCancellationRequested || !_isActive) return;
            }

            Debug.Log($"[LoadingTipsController] Locale 確定 ({LocalizationSettings.SelectedLocale.Identifier.Code}), Tipsを表示します");
            
            // 3. Locale が確定したので Tips を表示する
            ShowTip(_currentIndex);
        }
        catch (OperationCanceledException)
        {
            Debug.Log("[LoadingTipsController] ShowAfterLocalizationInitAsync キャンセルされました");
        }
    }

    /// <summary>
    /// 指定インデックスの Tips の文字列取得を開始する。
    /// </summary>
    private void ShowTip(int index)
    {
        Debug.Log($"[LoadingTipsController] ShowTip(index: {index})");

        // 前の LocalizedString の購読を解除
        UnsubscribeStringChanged();

        if (_currentTips == null || index < 0 || index >= _currentTips.Length) return;
        if (tipsText == null) return;

        LocalizedString localizedString = _currentTips[index];
        if (localizedString == null || localizedString.IsEmpty)
        {
            tipsText.text = string.Empty;
            return;
        }

        // StringChanged イベントに登録する。
        _subscribedLocalizedString = localizedString;
        _subscribedLocalizedString.StringChanged += OnStringChanged;
        
        // 【重要】初回の強制更新 (イベント登録だけではキャッシュから返らない稀なケース用)
        // もしすでにロード済みなら即座に反映される。
        var op = localizedString.GetLocalizedStringAsync();
        if (op.IsDone)
        {
            OnStringChanged(op.Result);
        }
    }

    /// <summary>
    /// LocalizedString の StringChanged イベントハンドラ。
    /// ロード完了時に自動で呼ばれる。
    /// </summary>
    private void OnStringChanged(string value)
    {
        Debug.Log($"[LoadingTipsController] OnStringChanged 発火: {value}");
        // Hide() 後に遅延で呼ばれるケースに備えてガード
        if (!_isActive) return;
        if (tipsText == null) return;
        tipsText.text = value;
    }

    /// <summary>
    /// 現在購読中の LocalizedString の StringChanged イベントを解除する。
    /// </summary>
    private void UnsubscribeStringChanged()
    {
        if (_subscribedLocalizedString != null)
        {
            _subscribedLocalizedString.StringChanged -= OnStringChanged;
            _subscribedLocalizedString = null;
        }
    }

    private void CancelShow()
    {
        _showCts?.Cancel();
        _showCts?.Dispose();
        _showCts = null;
    }

    private void InitializeDots()
    {
        if (dotTexts == null) return;

        int tipsCount = _currentTips != null ? _currentTips.Length : 0;
        for (int i = 0; i < dotTexts.Length; i++)
        {
            if (dotTexts[i] == null) continue;

            bool isVisible = i < tipsCount;
            dotTexts[i].gameObject.SetActive(isVisible);

            if (isVisible)
            {
                // 残留Tweenをキルしてから初期色を直接セット
                DOTween.Kill(dotTexts[i]);
                dotTexts[i].color = (i == 0) ? dotActiveColor : dotInactiveColor;
            }
        }
    }

    private void UpdateDots(int prevIndex, int newIndex)
    {
        if (dotTexts == null) return;

        // 旧ドットをフェードアウト（非アクティブ色へ）
        if (prevIndex >= 0 && prevIndex < dotTexts.Length && dotTexts[prevIndex] != null)
        {
            DOTween.Kill(dotTexts[prevIndex]);
            dotTexts[prevIndex]
                .DOColor(dotInactiveColor, dotFadeDuration)
                .SetUpdate(true)
                .SetLink(dotTexts[prevIndex].gameObject);
        }

        // 新ドットをフェードイン（アクティブ色へ）
        if (newIndex >= 0 && newIndex < dotTexts.Length && dotTexts[newIndex] != null)
        {
            DOTween.Kill(dotTexts[newIndex]);
            dotTexts[newIndex]
                .DOColor(dotActiveColor, dotFadeDuration)
                .SetUpdate(true)
                .SetLink(dotTexts[newIndex].gameObject);
        }
    }

    private void StartAutoChange()
    {
        // 既存のループをキャンセルしてから再開
        StopAutoChange();

        if (autoChangeDuration <= 0f) return;
        if (_currentTips == null || _currentTips.Length <= 1) return;

        _autoChangeCts = new CancellationTokenSource();
        AutoChangeTipAsync(_autoChangeCts.Token).Forget();
    }

    private void StopAutoChange()
    {
        _autoChangeCts?.Cancel();
        _autoChangeCts?.Dispose();
        _autoChangeCts = null;
    }

    private async UniTaskVoid AutoChangeTipAsync(CancellationToken token)
    {
        try
        {
            while (!token.IsCancellationRequested && _isActive)
            {
                // timeScale = 0 のため UnscaledDeltaTime を使用
                await UniTask.Delay(
                    TimeSpan.FromSeconds(autoChangeDuration),
                    DelayType.UnscaledDeltaTime,
                    PlayerLoopTiming.Update,
                    token);

                if (token.IsCancellationRequested || !_isActive) break;

                int prevIndex = _currentIndex;
                _currentIndex = (_currentIndex + 1) % _currentTips.Length;

                UpdateDots(prevIndex, _currentIndex);

                ShowTip(_currentIndex);
            }
        }
        catch (OperationCanceledException) { }
    }
}
