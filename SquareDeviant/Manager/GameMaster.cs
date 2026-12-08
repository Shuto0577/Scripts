using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.InputSystem;
using UnityEngine.Localization.Settings;
using Cysharp.Threading.Tasks;
using System;
using System.IO;
using System.Threading;
using DG.Tweening;

public class GameMaster : MonoBehaviour
{

    public static GameMaster Instance { get; private set; }


    [Header("フェード設定")]
    [Tooltip("暗転パネルのPrefab（CanvasGroup を持つ Canvas）をアサインしてください")]
    [SerializeField] private GameObject fadePanelPrefab;

    [Tooltip("フェードアウト/インにかかる秒数")]
    [SerializeField] private float fadeDuration = 0.4f;

    [Header("ロード画面設定")]
    [Tooltip("ロード画面のPrefabをアサインしてください")]
    [SerializeField] private LoadingScreenController loadingScreenPrefab;

    [Header("設定UIプレハブ")]
    [Tooltip("設定パネルのPrefabをアサインしてください")]
    [SerializeField] private SettingsController settingsControllerPrefab;
    [Tooltip("未実装ポップアップのPrefabをアサインしてください")]
    [SerializeField] private UndevelopedPopupController undevelopedPopupControllerPrefab;


    private CanvasGroup _fadePanelCanvasGroup;

    // シーン遷移の重複実行を防ぐフラグ
    private bool _isTransitioning = false;

    // タイトル画面の山底でロード画面が非表示になるまで待機するためのコールバック
    private Action _onTitleReadyCallback;

    public bool IsTransitioning => _isTransitioning;

    private string SystemSettingsPath => Path.Combine(Application.persistentDataPath, "system_settings.json");
    private string ProgressDataPath => Path.Combine(Application.persistentDataPath, "game_progress.json");

    public SystemSettings CurrentSettings { get; private set; } = new SystemSettings();

    public GameProgressData CurrentProgress { get; private set; } = new GameProgressData();

    public string CurrentSceneName { get; private set; } = string.Empty;


    public enum GameState
    {
        Title,
        Gameplay,
        Paused,
        Result,
    }

    public GameState CurrentState { get; private set; } = GameState.Title;

    public event Action<GameState> OnGameStateChanged;


    public bool IsArcadeMode { get; private set; } = true;

    public void SetArcadeMode(bool value)
    {
        IsArcadeMode = value;
        Debug.Log($"[GameMaster] ArcadeMode = {value}");
    }

    /// <summary>
    /// 前回プレイしたステージのScene名。タイトル画面に戻った際に該当ステージボタンを選択状態にするために使用する。
    /// </summary>
    public string LastPlayedSceneName { get; private set; } = string.Empty;

    public bool LastPlayedIsRS { get; private set; } = true;

    public void SetLastPlayedStage(string sceneName, bool isRS)
    {
        LastPlayedSceneName = sceneName;
        LastPlayedIsRS = isRS;

    }


    /// <summary>
    /// ステージセレクトで選択されたステージ名（ローカライズ済み）。
    /// StageIntroController がイントロ演出で表示するために参照する。
    /// </summary>
    public string CachedStageName { get; private set; } = string.Empty;

    /// <summary>
    /// ステージセレクトで選択された目標テキスト（ローカライズ済み）。
    /// StageIntroController がイントロ演出で表示するために参照する。
    /// </summary>
    public string CachedObjective { get; private set; } = string.Empty;

    /// <summary>
    /// 難易度選択後・シーン遷移直前に StageSelectController から呼ぶ。
    /// イントロ演出用にステージ名・目標テキスト（ローカライズ済み）をキャッシュする。
    /// </summary>
    public void SetSelectedStageInfo(string stageName, string objective)
    {
        CachedStageName = stageName ?? string.Empty;
        CachedObjective = objective ?? string.Empty;
        Debug.Log($"[GameMaster] ステージ情報キャッシュ: name={CachedStageName}, obj={CachedObjective}");
    }


    public void RequestSkipTitleAnimation()
    {
        SkipTitleAnimation = true;
    }

    public bool SkipTitleAnimation { get; private set; } = false;

    public void NotifyTitleReady()
    {
        SkipTitleAnimation = false;
        _onTitleReadyCallback?.Invoke();
        _onTitleReadyCallback = null;
    }


    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            transform.SetParent(null);
            DontDestroyOnLoad(gameObject);

            InitializeFadePanel();
            InitializeLoadingScreen();
            InitializeSettingsUI();

            SceneManager.sceneLoaded += OnSceneLoaded;
        }
        else
        {
            Destroy(gameObject);
        }
    }

    private void ApplyGraphicsSettings()
    {
        FullScreenMode mode = CurrentSettings.isFullscreen
            ? FullScreenMode.FullScreenWindow
            : FullScreenMode.Windowed;

        Screen.SetResolution(
            CurrentSettings.resolutionWidth,
            CurrentSettings.resolutionHeight,
            mode
        );
        Debug.Log($"[GameMaster] 解像度: {CurrentSettings.resolutionWidth}x{CurrentSettings.resolutionHeight}, モード: {mode}");
    }

    private void ApplyAudioSettings()
    {
        AudioManager.Instance?.ApplyVolume(
            CurrentSettings.masterVolume,
            CurrentSettings.bgmVolume,
            CurrentSettings.seVolume
        );
    }

    private async UniTask InitializeAsync(CancellationToken token)
    {
        // TitleAnimationManager がフェードイン完了を待つためにこのフラグを参照する
        _isTransitioning = true;

        SetFadeAlpha(1f);

        LoadSystemSettings();

        await ApplyLocalizationAsync(token);

        ApplyGraphicsSettings();
        ApplyAudioSettings();

        LoadProgressData();

        await FadeInAsync(token);

        _isTransitioning = false;
    }


    private async UniTask ApplyLocalizationAsync(CancellationToken token)
    {
        await LocalizationSettings.InitializationOperation.ToUniTask(cancellationToken: token);

        string code = CurrentSettings.localeCode;
        var locale = LocalizationSettings.AvailableLocales.Locales.Find(l => l.Identifier.Code == code);
        if (locale != null)
        {
            LocalizationSettings.SelectedLocale = locale;
            Debug.Log($"[GameMaster] ロケールを '{code}' に設定しました。");
        }
        else
        {
            Debug.LogWarning($"[GameMaster] ロケール '{code}' が見つかりませんでした。デフォルトを使用します。");
        }
    }

    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }


    // 現在有効な PlayerInput。シーンをまたいで null になる可能性があるため private 保持。
    private PlayerInput _playerInput;

    public PlayerInput PlayerInput => _playerInput;

    /// <summary>
    /// シーンロード完了時に呼ばれるイベントハンドラ。
    /// PlayerInput.all からアクティブな PlayerInput を自動取得する。
    /// PlayerInput は各シーンに配置されるScene依存コンポーネントなので、
    /// GameMaster の SerializeField では取得できない。
    /// </summary>
    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        CurrentSceneName = scene.name;

        _playerInput = null;
        var all = PlayerInput.all;
        if (all.Count > 0)
        {
            _playerInput = all[0];
            Debug.Log($"[GameMaster] PlayerInput を取得しました: {_playerInput.gameObject.name} (Scene: {scene.name})");
        }
        else
        {
            Debug.Log($"[GameMaster] シーン '{scene.name}' に PlayerInput が見つかりませんでした。");
        }

        SwitchActionMap(CurrentState);

        // InitializeAsync（初回起動）でもフェードインを行うため、_isTransitioning が false のときは
        // SkipTitleAnimation 時はロード画面が表示中でフェードパネルは透明なので FadeIn は不要
        if (_isTransitioning && !SkipTitleAnimation)
        {
            FadeInAndFinishTransitionAsync(this.GetCancellationTokenOnDestroy()).Forget();
        }
    }

    /// <summary>
    /// シーン内の各スクリプトから明示的に PlayerInput を登録する。
    /// OnSceneLoaded で自動取得したものが別の PlayerInput だった場合や、
    /// 複数 PlayerInput が存在する場合に手動上書きするために使用する。
    /// </summary>
    public void RegisterPlayerInput(PlayerInput input)
    {
        _playerInput = input;
        Debug.Log($"[GameMaster] PlayerInput を登録しました: {(input != null ? input.gameObject.name : "null")}");
        SwitchActionMap(CurrentState);
    }


    /// <summary>
    /// システム設定をJSONファイルから読み込みます。
    /// ファイルが存在しない場合はデフォルト値を使用します。
    /// TODO: [UNIMPLEMENTED] 暗号化・バックアップ等のロバスト化
    /// </summary>
    public void LoadSystemSettings()
    {
        if (File.Exists(SystemSettingsPath))
        {
            try
            {
                string json = File.ReadAllText(SystemSettingsPath);
                CurrentSettings = JsonUtility.FromJson<SystemSettings>(json) ?? new SystemSettings();
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[GameMaster] システム設定の読み込みに失敗しました: {e.Message}");
                CurrentSettings = new SystemSettings();
            }
        }
        else
        {
            CurrentSettings = new SystemSettings();
        }
    }

    public void SaveSystemSettings()
    {
        try
        {
            string json = JsonUtility.ToJson(CurrentSettings, prettyPrint: true);
            File.WriteAllText(SystemSettingsPath, json);
        }
        catch (Exception e)
        {
            Debug.LogError($"[GameMaster] システム設定の保存に失敗しました: {e.Message}");
        }
    }

    /// <summary>
    /// ゲーム進行データをJSONファイルから読み込みます。
    /// TODO: [UNIMPLEMENTED] ロバスト化・複数スロット対応
    /// </summary>
    public void LoadProgressData()
    {
        if (File.Exists(ProgressDataPath))
        {
            try
            {
                string json = File.ReadAllText(ProgressDataPath);
                CurrentProgress = JsonUtility.FromJson<GameProgressData>(json) ?? new GameProgressData();
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[GameMaster] 進行データの読み込みに失敗しました: {e.Message}");
                CurrentProgress = new GameProgressData();
            }
        }
        else
        {
            CurrentProgress = new GameProgressData();
        }
    }

    public void SaveProgressData()
    {
        try
        {
            string json = JsonUtility.ToJson(CurrentProgress, prettyPrint: true);
            File.WriteAllText(ProgressDataPath, json);
        }
        catch (Exception e)
        {
            Debug.LogError($"[GameMaster] 進行データの保存に失敗しました: {e.Message}");
        }
    }


    private static string MakeTimeKey(string sceneName, DifficultyManager.DifficultyLevel difficulty)
        => $"{sceneName}_{difficulty}";

    public bool TryUpdateBestTime(string sceneName, DifficultyManager.DifficultyLevel difficulty, float time)
    {
        string key = MakeTimeKey(sceneName, difficulty);
        bool updated = false;

        if (CurrentProgress.bestClearTimes.TryGetValue(key, out float existing))
        {
            if (time < existing)
            {
                CurrentProgress.bestClearTimes.Set(key, time);
                updated = true;
            }
        }
        else
        {
            CurrentProgress.bestClearTimes.Set(key, time);
            updated = true;
        }

        if (updated)
        {
            SaveProgressData();
            Debug.Log($"[GameMaster] ベストタイム更新: {key} = {time:F2}s");
        }

        return updated;
    }

    public float GetBestTime(string sceneName, DifficultyManager.DifficultyLevel difficulty)
    {
        string key = MakeTimeKey(sceneName, difficulty);
        if (CurrentProgress.bestClearTimes.TryGetValue(key, out float value))
            return value;
        return -1f;
    }


    /// <summary>
    /// フェードアウト → 非同期シーンロード → フェードインを自動で行います。
    /// 各シーンのコントローラーからはこのメソッドだけを呼んでください。
    ///
    /// 使用例: GameMaster.Instance.LoadSceneAsync("Stage1");
    /// </summary>
    /// <param name="sceneName">ロードするシーン名</param>
    public void LoadSceneAsync(string sceneName)
    {
        if (_isTransitioning)
        {
            Debug.LogWarning("[GameMaster] シーン遷移中です。多重呼び出しは無視されました。");
            return;
        }
        LoadSceneSequenceAsync(sceneName, this.GetCancellationTokenOnDestroy()).Forget();
    }

    private async UniTaskVoid LoadSceneSequenceAsync(string sceneName, CancellationToken token)
    {
        _isTransitioning = true;

        if (AudioManager.Instance != null)
        {
            AudioManager.Instance.StopBGM(fadeDuration);
        }

        await FadeOutAsync(token);

        LoadingScreenController.Instance?.ShowImmediate();

        SetFadeAlpha(0f);

        Time.timeScale = 0f;
        AudioListener.pause = true;

        AsyncOperation op = SceneManager.LoadSceneAsync(sceneName);
        if (op != null)
        {
            if (LoadingScreenController.Instance != null)
            {
                await LoadingScreenController.Instance.WaitForLoadAsync(op, token);
            }
            else
            {
                await op.ToUniTask(cancellationToken: token);
            }
        }

        Time.timeScale = 1f;
        AudioListener.pause = false;

        if (sceneName == "Title" && SkipTitleAnimation)
        {
            bool titleReady = false;
            _onTitleReadyCallback = () => titleReady = true;

            while (!titleReady && !token.IsCancellationRequested)
            {
                await UniTask.Yield(PlayerLoopTiming.Update, token);
            }
        }

        if (LoadingScreenController.Instance != null)
        {
            await LoadingScreenController.Instance.HideAsync(token);
        }

        _isTransitioning = false;
    }

    /// <summary>
    /// フェードインを実行し、完了後に _isTransitioning を解除する。
    /// LoadSceneAsync 経由のシーン遷移で OnSceneLoaded から呼ばれる。
    /// </summary>
    private async UniTaskVoid FadeInAndFinishTransitionAsync(CancellationToken token)
    {
        await FadeInAsync(token);
        _isTransitioning = false;
    }


    private void InitializeFadePanel()
    {
        if (fadePanelPrefab == null)
        {
            Debug.LogError("[GameMaster] fadePanelPrefab がアサインされていません。インスペクターで DarkScreen Prefab を設定してください。");
            return;
        }

        GameObject panel = Instantiate(fadePanelPrefab);
        DontDestroyOnLoad(panel);

        _fadePanelCanvasGroup = panel.GetComponentInChildren<CanvasGroup>();
        if (_fadePanelCanvasGroup == null)
        {
            Debug.LogError("[GameMaster] fadePanelPrefab の子に CanvasGroup が見つかりません。");
        }

        SetFadeAlpha(0f);
    }

    private void InitializeLoadingScreen()
    {
        if (loadingScreenPrefab == null)
        {
            Debug.LogWarning("[GameMaster] loadingScreenPrefab がアサインされていません。ロード画面なしで動作します。");
            return;
        }

        LoadingScreenController instance = Instantiate(loadingScreenPrefab);
        DontDestroyOnLoad(instance.gameObject);
    }

    private void InitializeSettingsUI()
    {
        if (settingsControllerPrefab != null)
        {
            var sc = Instantiate(settingsControllerPrefab);
            DontDestroyOnLoad(sc.gameObject);
        }
        else
        {
            Debug.LogWarning("[GameMaster] settingsControllerPrefab がアサインされていません。設定パネルなしで動作します。");
        }

        if (undevelopedPopupControllerPrefab != null)
        {
            var uc = Instantiate(undevelopedPopupControllerPrefab);
            DontDestroyOnLoad(uc.gameObject);
        }
        else
        {
            Debug.LogWarning("[GameMaster] undevelopedPopupControllerPrefab がアサインされていません。未実装ポップアップなしで動作します。");
        }
    }


    public async UniTask FadeOutAsync(CancellationToken token)
    {
        if (_fadePanelCanvasGroup == null) return;
        _fadePanelCanvasGroup.blocksRaycasts = true;
        try
        {
            await _fadePanelCanvasGroup.DOFade(1f, fadeDuration).SetUpdate(true).ToUniTask(cancellationToken: token);
        }
        finally
        {
            // 非同期処理キャンセルの際も、画面が半端なアルファ値で固着するのを防ぐため状態を確定させる
            if (_fadePanelCanvasGroup != null)
            {
                _fadePanelCanvasGroup.alpha = 1f;
                _fadePanelCanvasGroup.blocksRaycasts = true;
            }
        }
    }

    public async UniTask FadeInAsync(CancellationToken token)
    {
        if (_fadePanelCanvasGroup == null) return;
        try
        {
            await _fadePanelCanvasGroup.DOFade(0f, fadeDuration).SetUpdate(true).ToUniTask(cancellationToken: token);
        }
        finally
        {
            if (_fadePanelCanvasGroup != null)
            {
                _fadePanelCanvasGroup.alpha = 0f;
                _fadePanelCanvasGroup.blocksRaycasts = false;
            }
        }
    }

    private void SetFadeAlpha(float alpha)
    {
        if (_fadePanelCanvasGroup == null) return;
        _fadePanelCanvasGroup.alpha = alpha;
        _fadePanelCanvasGroup.blocksRaycasts = alpha > 0f;
    }


    public void ChangeState(GameState newState)
    {
        // （例: 前回のゲームオーバーで Result のままリトライ → 再びゲームオーバー → SwitchActionMap がスキップされる問題を防ぐ）
        bool stateChanged = (CurrentState != newState);

        CurrentState = newState;

        if (stateChanged)
        {
            OnGameStateChanged?.Invoke(newState);
        }

        SwitchActionMap(newState);

        // Paused から抜けるときのみ再開する。
        if (newState == GameState.Paused)
        {
            AudioListener.pause = true;
        }
        else if (newState == GameState.Gameplay)
        {
            AudioListener.pause = false;
        }

        Debug.Log($"[GameMaster] ゲームステート → {newState}");
    }

    private void SwitchActionMap(GameState state)
    {
        if (_playerInput == null) return;

        string mapName = state == GameState.Gameplay ? "Player" : "UI";

        try
        {
            _playerInput.SwitchCurrentActionMap(mapName);
            Debug.Log($"[GameMaster] ActionMap → \"{mapName}\" (State: {state})");
        }
        catch (System.Exception e)
        {
            Debug.LogError($"[GameMaster] ActionMap \"{mapName}\" への切り替えに失敗しました: {e.Message}");
        }
    }


    public void SaveInputBindings()
    {
    }

    public void LoadInputBindings()
    {
    }
}
