using UnityEngine;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using System;
using Random = UnityEngine.Random;

[RequireComponent(typeof(Rigidbody2D))]
[RequireComponent(typeof(EnemyStatus))]
public abstract class EnemyBaseController : MonoBehaviour
{
    protected Rigidbody2D rb;
    protected EnemyStatus status;
    protected BarrierManager barrierManager;

    [Header("基本設定")]
    [SerializeField] protected float moveSpeed = 3.0f;
    [SerializeField] protected float normalPhaseDuration = 10.0f;
    [SerializeField] protected float specialPhaseDuration = 10.0f;
    [SerializeField] protected EffectDataSO specialReadyEffect;
    [SerializeField] protected float effectRadius = 10.0f;
    [SerializeField] protected float barrierWarningDuration = 1.5f;
    [SerializeField] protected float barrierWarningRadius = 5.0f;
    protected int normalPatternMax;
    protected int specialPatternMax;
    protected Vector3 resetPos;

    protected float maxScreenX = 10.0f;
    protected float minScreenX = -10.0f;
    protected float maxScreenY = 10.0f;
    protected float minScreenY = -10.0f;

    [SerializeField] protected int debugNormalPattern = 0;
    [SerializeField] protected int debugSpecialPattern = 0;
    [SerializeField] protected bool debugMode = false;

    protected bool isSpecialPhase = false;

    private List<int> availableNormalPatterns = new List<int>();
    private List<int> availableSpecialPatterns = new List<int>();
    private int lastNormalPattern = -1;
    private int lastSpecialPattern = -1;

    protected System.Threading.CancellationTokenSource loopCts;
    protected System.Threading.CancellationToken LoopToken => loopCts != null ? loopCts.Token : this.GetCancellationTokenOnDestroy();
    private bool hasStarted = false;

    protected virtual void OnEnable()
    {
        if (hasStarted)
        {
            if (status != null) status.OnDeath += OnDiedHandler;
            StartCombatLoop();
        }
    }

    protected virtual void OnDisable()
    {
        if (status != null) status.OnDeath -= OnDiedHandler;
        loopCts?.Cancel();
        loopCts?.Dispose();
        loopCts = null;
    }

    private void OnDiedHandler()
    {
        // 二重発火を防ぐため即座に解除
        if (status != null) status.OnDeath -= OnDiedHandler;

        loopCts?.Cancel();
        loopCts?.Dispose();
        loopCts = null;

        if (rb != null)
        {
            rb.linearVelocity = Vector2.zero;
            rb.angularVelocity = 0f;
        }
    }

    public void StopAction()
    {
        loopCts?.Cancel();
        if (rb != null)
        {
            rb.linearVelocity = Vector2.zero;
            rb.angularVelocity = 0f;
        }
    }

    protected virtual void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        status = GetComponent<EnemyStatus>();
    }

    protected virtual void Start()
    {
        hasStarted = true;
        ApplyDifficultyVariables();
        // OnEnableはStart前に呼ばれるため、ここで登録する
        if (status != null) status.OnDeath += OnDiedHandler;
        barrierManager = BarrierManager.Instance;
        if (Camera.main != null)
        {
            minScreenX = Camera.main.ViewportToWorldPoint(new Vector3(0.24f, 0, Camera.main.nearClipPlane)).x;
            maxScreenX = Camera.main.ViewportToWorldPoint(new Vector3(0.76f, 0, Camera.main.nearClipPlane)).x;
            minScreenY = Camera.main.ViewportToWorldPoint(new Vector3(0, 0, Camera.main.nearClipPlane)).y;
            maxScreenY = Camera.main.ViewportToWorldPoint(new Vector3(0, 1, Camera.main.nearClipPlane)).y;
        }

        StartCombatLoop();
    }

    private void StartCombatLoop()
    {
        loopCts?.Cancel();
        loopCts?.Dispose();
        loopCts = new System.Threading.CancellationTokenSource();
        CombatLoop(loopCts.Token).Forget();
    }

    private int GetNextNormalPattern()
    {
        if (normalPatternMax <= 0) return 0;

        if (availableNormalPatterns.Count == 0)
        {
            for (int i = 0; i < normalPatternMax; i++)
            {
                if (i != lastNormalPattern || normalPatternMax == 1)
                    availableNormalPatterns.Add(i);
            }
        }

        int index = Random.Range(0, availableNormalPatterns.Count);
        int selected = availableNormalPatterns[index];
        availableNormalPatterns.RemoveAt(index);
        lastNormalPattern = selected;
        return selected;
    }

    private int GetNextSpecialPattern()
    {
        if (specialPatternMax <= 0) return 0;

        if (availableSpecialPatterns.Count == 0)
        {
            for (int i = 0; i < specialPatternMax; i++)
            {
                if (i != lastSpecialPattern || specialPatternMax == 1)
                    availableSpecialPatterns.Add(i);
            }
        }

        int index = Random.Range(0, availableSpecialPatterns.Count);
        int selected = availableSpecialPatterns[index];
        availableSpecialPatterns.RemoveAt(index);
        lastSpecialPattern = selected;
        return selected;
    }

    private async UniTaskVoid CombatLoop(System.Threading.CancellationToken token)
    {
        while (!token.IsCancellationRequested)
        {
            if (GameMaster.Instance != null && GameMaster.Instance.CurrentState != GameMaster.GameState.Gameplay)
            {
                if (rb != null) rb.linearVelocity = Vector2.zero;
                await UniTask.WaitUntil(() => GameMaster.Instance.CurrentState == GameMaster.GameState.Gameplay, cancellationToken: token);
            }

            isSpecialPhase = false;
            float startTime = Time.time;
            float phaseEndTime = startTime + normalPhaseDuration;
            float phaseMidTime = startTime + normalPhaseDuration / 2f;
            bool hasSwitched = false;

            int currentPattern = debugMode ? debugNormalPattern : GetNextNormalPattern();

            resetPos = GetNormalAttackStartPosition(currentPattern);
            await MoveToResetPosition(resetPos, token, 20f);

            if (barrierManager != null)
            {
                // バリアの初期化不良を防ぐため、1フレーム待機して完全に消去してから生成する
                barrierManager.ClearAllBarriers();
                await UniTask.Yield(PlayerLoopTiming.Update, token);

                Vector3 spawnPos = GetBarrierSpawnPosition(currentPattern, false);
                Quaternion spawnRot = GetBarrierSpawnRotation(currentPattern, false);
                BarrierSettings settings = GetBarrierSettings(currentPattern, false);

                await EffectManager.Instance.PlayBarrierWarningForPattern(
                    barrierWarningDuration,
                    GetBarrierPattern(currentPattern, false),
                    spawnPos, spawnRot, settings,
                    GetBarrierPrefabs(currentPattern, false),
                    token);

                barrierManager.SpawnPattern(spawnPos, spawnRot, GetBarrierPattern(currentPattern, false), settings, GetBarrierPrefabs(currentPattern, false));
            }

            while (Time.time < phaseEndTime)
            {
                if (!hasSwitched && Time.time >= phaseMidTime)
                {
                    hasSwitched = true;

                    currentPattern = debugMode ? debugNormalPattern : GetNextNormalPattern();
                    resetPos = GetNormalAttackStartPosition(currentPattern);

                    await MoveToResetPosition(resetPos, token, 20f);

                    if (barrierManager != null)
                    {
                        // バリアの初期化不良を防ぐため、1フレーム待機して完全に消去してから生成する
                        barrierManager.ClearAllBarriers();
                        await UniTask.Yield(PlayerLoopTiming.Update, token);

                        Vector3 spawnPos = GetBarrierSpawnPosition(currentPattern, false);
                        Quaternion spawnRot = GetBarrierSpawnRotation(currentPattern, false);
                        BarrierSettings settings = GetBarrierSettings(currentPattern, false);

                        await EffectManager.Instance.PlayBarrierWarningForPattern(
                            barrierWarningDuration,
                            GetBarrierPattern(currentPattern, false),
                            spawnPos, spawnRot, settings,
                            GetBarrierPrefabs(currentPattern, false),
                            token);

                        barrierManager.SpawnPattern(spawnPos, spawnRot, GetBarrierPattern(currentPattern, false), settings, GetBarrierPrefabs(currentPattern, false));
                    }
                }

                await ExecuteNormalAttack(currentPattern);

                int interval = GetNormalAttackInterval(currentPattern);
                if (interval > 0)
                {
                    await UniTask.Delay(interval, cancellationToken: token);
                }
            }

            isSpecialPhase = true;

            int pattern = debugMode ? debugSpecialPattern : GetNextSpecialPattern();

            float specialEndTime = Time.time + specialPhaseDuration;

            resetPos = GetSpecialAttackStartPosition(pattern);
            EffectManager.Instance.PlayEffect(specialReadyEffect, transform.position, effectRadius);
            await MoveToResetPosition(resetPos, token, 20f);

            if (barrierManager != null)
            {
                // バリアの初期化不良を防ぐため、1フレーム待機して完全に消去してから生成する
                barrierManager.ClearAllBarriers();
                await UniTask.Yield(PlayerLoopTiming.Update, token);

                Vector3 spawnPos = GetBarrierSpawnPosition(pattern, true);
                Quaternion spawnRot = GetBarrierSpawnRotation(pattern, true);
                BarrierSettings settings = GetBarrierSettings(pattern, true);

                await EffectManager.Instance.PlayBarrierWarningForPattern(
                    barrierWarningDuration,
                    GetBarrierPattern(pattern, true),
                    spawnPos, spawnRot, settings,
                    GetBarrierPrefabs(pattern, true),
                    token);

                barrierManager.SpawnPattern(spawnPos, spawnRot, GetBarrierPattern(pattern, true), settings, GetBarrierPrefabs(pattern, true));
            }


            await ExecuteSpecialAttack(pattern);

            await UniTask.Delay(1000, cancellationToken: token);

            if (barrierManager != null)
            {
                barrierManager.ClearAllBarriers();
            }

            await UniTask.Delay(2000, cancellationToken: token);
        }
    }

    public virtual void OnDamageDealt()
    {
        if (status != null) status.OnDamageDealt();
    }

    private async UniTask MoveToResetPosition(Vector3 targetPos, System.Threading.CancellationToken token, float speed = -1f)
    {
        float maxSpeed = (speed < 0) ? moveSpeed : speed;

        Vector2 target = new Vector2(targetPos.x, targetPos.y);

        while (Vector2.Distance(rb.position, target) > 0.01f)
        {
            float distance = Vector2.Distance(rb.position, target);

            float currentSpeed = maxSpeed;
            if (distance < 3.0f)
            {
                // 目的地到達に時間がかかりすぎないよう、最低速度（2.0f）は保証する
                currentSpeed = Mathf.Max(maxSpeed * (distance / 3.0f), 2.0f);
            }

            float step = currentSpeed * Time.fixedDeltaTime;

            // 行き過ぎバグ防止のためMoveTowardsで正確な位置へ移動
            Vector2 newPos = Vector2.MoveTowards(rb.position, target, step);

            rb.MovePosition(newPos);

            await UniTask.Yield(PlayerLoopTiming.FixedUpdate, cancellationToken: token);
        }

        rb.linearVelocity = Vector2.zero;
        transform.position = new Vector3(targetPos.x, targetPos.y, transform.position.z);
    }

    protected async UniTask LerpMoveToPosition(Vector3 targetPos, System.Threading.CancellationToken token, float duration)
    {
        float elapsed = 0f;
        Vector3 startPos = transform.position;
        Vector3 dir = (targetPos - transform.position).normalized;
        dir.z = 0;
        float distance = (targetPos - transform.position).magnitude;

        transform.rotation = Quaternion.Euler(0, 0, Vector2.SignedAngle(Vector2.up, dir));
        while (elapsed < duration)
        {
            float t = elapsed / duration;
            rb.MovePosition(Vector3.Lerp(startPos, startPos + dir * distance, t));
            elapsed += Time.fixedDeltaTime;
            await UniTask.Yield(PlayerLoopTiming.FixedUpdate, cancellationToken: token);
        }
        rb.MovePosition(targetPos);
    }

    protected abstract Vector3 GetNormalAttackStartPosition(int pattern);
    protected abstract Vector3 GetSpecialAttackStartPosition(int pattern);

    protected abstract UniTask ExecuteNormalAttack(int pattern);
    protected abstract UniTask ExecuteSpecialAttack(int pattern);
    protected abstract IBarrierPattern GetBarrierPattern(int pattern, bool isSpecial);

    protected abstract List<GameObject> GetBarrierPrefabs(int pattern, bool isSpecial);
    protected abstract Vector3 GetBarrierSpawnPosition(int pattern, bool isSpecial);

    protected abstract Quaternion GetBarrierSpawnRotation(int pattern, bool isSpecial);

    protected abstract BarrierSettings GetBarrierSettings(int pattern, bool isSpecial);

    protected virtual int GetNormalAttackInterval(int pattern)
    {
        return 1000;
    }

    protected async UniTask WaitWithStunCheck(float durationSeconds, System.Threading.CancellationToken token)
    {
        await UniTask.Delay(System.TimeSpan.FromSeconds(durationSeconds), cancellationToken: token);
    }

    /// <summary>
    /// 難易度による変数の値の変化を適用する関数
    /// 子クラスでoverrideして使用します。
    /// TODO : 今後すべてのRifelistの敵がこれを使うので、abstract に変更する。
    /// </summary>
    protected virtual void ApplyDifficultyVariables() { }
}
