using UnityEngine;
using Cysharp.Threading.Tasks;
using System;
using System.Threading;

[RequireComponent(typeof(AudioSource))]
public class BattleManager : MonoBehaviour
{
    public static BattleManager Instance { get; private set; }

    [Header("UIコントローラー")]
    [Tooltip("ResultController への参照")]
    [SerializeField] private ResultController resultController;
    [Tooltip("GameOverController への参照（新規）")]
    [SerializeField] private GameOverController gameOverController;

    [Header("演出パネル")]
    [SerializeField] private GameObject redScreenFlashPanel;
    [Tooltip("時間停止中（ヒットストップ）にのみ表示するパネル")]
    [SerializeField] private GameObject hitStopPanel;

    [Header("演出設定")]
    [Tooltip("プレイヤー死亡時のエフェクト（DeathEffectControllerがアタッチされたプレハブ）")]
    [SerializeField] private EffectDataSO playerDeathEffect;
    public EffectDataSO PlayerDeathEffect => playerDeathEffect;

    [SerializeField] private AudioClip clearFatalSound;
    [SerializeField] private AudioClip playerFatalSound;
    [SerializeField] private AudioClip gameOverSound;

    // ArcadeMode かどうかは GameMaster から読み取る（DontDestroyOnLoad で永続化済み）
    private bool IsArcadeMode => GameMaster.Instance != null && GameMaster.Instance.IsArcadeMode;

    private bool _isGameEnded = false;
    private CancellationTokenSource _gameEndCts;

    private AudioSource _audioSource;

    private void Awake()
    {
        if (Instance == null) Instance = this;
        else Destroy(gameObject);

        if (redScreenFlashPanel != null) redScreenFlashPanel.SetActive(false);
        if (hitStopPanel != null) hitStopPanel.SetActive(false);

        Time.timeScale = 1f; // シーンロード時に念のため時間を戻す
        _gameEndCts = new CancellationTokenSource();

        _audioSource = GetComponent<AudioSource>();
        _audioSource.ignoreListenerPause = true;
        _audioSource.playOnAwake = false;
    }

    private void OnDestroy()
    {
        _gameEndCts?.Cancel();
        _gameEndCts?.Dispose();
    }

    public void GameClear(Action playEffectAction = null, bool isBoss = false)
    {
        if (_isGameEnded) return;
        _isGameEnded = true;

        var player = GameObject.FindGameObjectWithTag("Player");
        if (player != null)
        {
            var status = player.GetComponent<CharacterStatus>();
            if (status != null) status.SetInvincible(true);
        }

        if (isBoss)
        {
            BossDefeatedSequence(playEffectAction).Forget();
        }
        else
        {
            GameClearSequence(playEffectAction).Forget();
        }
    }

    public void OnPlayerDied(Action playEffectAction = null, bool useHitStop = true)
    {
        if (_isGameEnded) return;
        _isGameEnded = true;

        GameOverSequence(playEffectAction, useHitStop).Forget();
    }

    private void ExecuteClearPresentation()
    {
        Time.timeScale = 0f;

        StopAllEntities();

        AudioListener.pause = true;

        if (AudioManager.Instance != null) AudioManager.Instance.StopBGM(0.5f);

        // 致命的な音声（ignoreListenerPauseが必要なため、直接AudioSourceで鳴らす）
        if (clearFatalSound != null)
        {
            _audioSource.PlayOneShot(clearFatalSound);
        }

        if (redScreenFlashPanel != null)
        {
            redScreenFlashPanel.SetActive(true);
        }
    }

    private void StopAllEntities()
    {
        if (GameMaster.Instance != null)
        {
            GameMaster.Instance.ChangeState(GameMaster.GameState.Result);
        }

        var player = GameObject.FindGameObjectWithTag("Player");
        if (player != null)
        {
            var rb = player.GetComponent<Rigidbody2D>();
            if (rb != null)
            {
                rb.linearVelocity = Vector2.zero;
                rb.angularVelocity = 0f;
            }
        }

        var rEnemies = FindObjectsByType<EnemyBaseController>(FindObjectsSortMode.None);
        foreach (var e in rEnemies) { if (e != null) e.StopAction(); }

        var sEnemies = FindObjectsByType<S_EnemyBaseController>(FindObjectsSortMode.None);
        foreach (var e in sEnemies) { if (e != null) e.StopAction(); }
    }

    private async UniTaskVoid GameClearSequence(Action playEffectAction)
    {
        var token = _gameEndCts.Token;

        ExecuteClearPresentation();

        await UniTask.Delay(TimeSpan.FromSeconds(1f), ignoreTimeScale: true, cancellationToken: token);

        if (redScreenFlashPanel != null) redScreenFlashPanel.SetActive(false);

        AudioListener.pause = false;
        Time.timeScale = 1f;

        playEffectAction?.Invoke();

        await UniTask.Delay(TimeSpan.FromSeconds(3f), ignoreTimeScale: false, cancellationToken: token);

        AudioListener.pause = true;
        if (resultController != null)
        {
            resultController.ShowResult();
        }
    }

    private async UniTaskVoid BossDefeatedSequence(Action playEffectAction)
    {
        var token = _gameEndCts.Token;

        ExecuteClearPresentation();

        await UniTask.Delay(TimeSpan.FromSeconds(1.0f), ignoreTimeScale: true, cancellationToken: token);

        if (redScreenFlashPanel != null) redScreenFlashPanel.SetActive(false);

        AudioListener.pause = false;
        Time.timeScale = 1f;

        playEffectAction?.Invoke();

        await UniTask.Delay(TimeSpan.FromSeconds(3.0f), ignoreTimeScale: false, cancellationToken: token);

        AudioListener.pause = true;
        if (resultController != null)
        {
            resultController.ShowResult();
        }
    }

    private async UniTaskVoid GameOverSequence(Action playEffectAction = null, bool useHitStop = true)
    {
        var token = _gameEndCts.Token;

        Time.timeScale = 0f;

        StopAllEntities();

        AudioListener.pause = true;

        if (AudioManager.Instance != null) AudioManager.Instance.StopBGM(0.5f);

        if (useHitStop)
        {
            if (hitStopPanel != null) hitStopPanel.SetActive(true);

            if (playerFatalSound != null) _audioSource.PlayOneShot(playerFatalSound);

            await UniTask.Delay(TimeSpan.FromSeconds(1.0f), ignoreTimeScale: true, cancellationToken: token);

            if (hitStopPanel != null) hitStopPanel.SetActive(false);
        }

        AudioListener.pause = false;
        Time.timeScale = 1f;

        var player = GameObject.FindGameObjectWithTag("Player");
        playEffectAction?.Invoke();
        if (player != null)
        {
            var renderers = player.GetComponentsInChildren<Renderer>();
            foreach (var r in renderers) r.enabled = false;

            var colliders = player.GetComponentsInChildren<Collider2D>();
            foreach (var c in colliders) c.enabled = false;
        }

        await UniTask.Delay(TimeSpan.FromSeconds(3f), ignoreTimeScale: false, cancellationToken: token);

        AudioListener.pause = true;
        if (gameOverSound != null) _audioSource.PlayOneShot(gameOverSound);

        if (gameOverController != null)
        {
            gameOverController.ShowGameOver();
        }
    }
}
