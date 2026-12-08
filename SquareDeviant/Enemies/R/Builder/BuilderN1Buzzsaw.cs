using UnityEngine;
using Cysharp.Threading.Tasks;
using System.Threading;
using System.Collections.Generic;

/// <summary>
/// Builder N1 攻撃用の丸ノコオブジェクト。
/// 指定された画面の端から端まで直進しながら、指定された生成ポイントから火花（弾）を散らして去っていく。
/// </summary>
[RequireComponent(typeof(Rigidbody2D), typeof(Collider2D))]
public class BuilderN1Buzzsaw : MonoBehaviour
{
    [Header("ダメージ設定")]
    [SerializeField] private int contactDamage = 30;
    [SerializeField] private float hitCooldown = 0.5f;
    [SerializeField] private EffectDataSO HitEffect;

    [Header("ビジュアル")]
    [Tooltip("回転させるノコギリの画像オブジェクト（未指定なら親ごと回す）")]
    [SerializeField] private Transform sawVisual;
    
    [Tooltip("火花の生成ポイント（空のオブジェクトを複数指定）。指定があればこちらを優先")]
    [SerializeField] private List<Transform> sparkSpawnPoints;

    [Tooltip("丸ノコの中心から、どれくらい『後ろ』から火花を出すかの距離（フォールバック用）")]
    [SerializeField] private float sparkSpawnOffset = 1.8f;

    [Header("SE")]
    [SerializeField] private AudioClip buzzsawSound;
    public float fadeDuration = 0.5f;

    private float _lastHitTime = -100f;
    private Vector2 _currentMoveDir;

    private AudioSource _audioSource;
    private static HashSet<BuilderN1Buzzsaw> _activeSaws = new HashSet<BuilderN1Buzzsaw>();
    private static AudioSource _sharedAudioSource;
    private static float _targetVolume = 0f;
    private static CancellationTokenSource _fadeCts;
    private static float _sharedFadeDuration = 0.5f;

    private void Awake()
    {
        var rb = GetComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Kinematic;
        rb.simulated = true;

        var col = GetComponent<Collider2D>();
        col.isTrigger = true;

        _audioSource = gameObject.AddComponent<AudioSource>();
        _audioSource.playOnAwake = false;
        _audioSource.loop = true;
        _audioSource.spatialBlend = 0f;
        _audioSource.volume = 0f;
    }

    private void OnEnable()
    {
        _activeSaws.Add(this);
        UpdateAudioState();
    }

    private void OnDisable()
    {
        _activeSaws.Remove(this);
        UpdateAudioState();
    }

    private static void UpdateAudioState()
    {
        if (_activeSaws.Count == 0)
        {
            if (_sharedAudioSource != null)
            {
                FadeGlobalAudio(0f, _sharedFadeDuration).Forget();
            }
        }
        else
        {
            BuilderN1Buzzsaw firstSaw = null;
            foreach (var saw in _activeSaws)
            {
                firstSaw = saw;
                break;
            }

            if (firstSaw != null)
            {
                _sharedFadeDuration = firstSaw.fadeDuration;
                if (_sharedAudioSource == null || _sharedAudioSource.clip != firstSaw.buzzsawSound)
                {
                    _sharedAudioSource = firstSaw._audioSource;
                    if (_sharedAudioSource.clip == null)
                    {
                        _sharedAudioSource.clip = firstSaw.buzzsawSound;
                    }
                    if (!_sharedAudioSource.isPlaying)
                    {
                        _sharedAudioSource.volume = 0f;
                        _sharedAudioSource.Play();
                    }
                }
                FadeGlobalAudio(1f, _sharedFadeDuration).Forget();
            }
        }
    }

    private static async UniTaskVoid FadeGlobalAudio(float targetVol, float duration)
    {
        if (_sharedAudioSource == null) return;

        _fadeCts?.Cancel();
        _fadeCts = new CancellationTokenSource();
        var token = _fadeCts.Token;

        _targetVolume = targetVol;
        float startVol = _sharedAudioSource.volume;
        float elapsed = 0f;
        
        try
        {
            while (elapsed < duration && !token.IsCancellationRequested)
            {
                elapsed += Time.deltaTime;
                if (_sharedAudioSource != null)
                {
                    _sharedAudioSource.volume = Mathf.Lerp(startVol, _targetVolume, elapsed / duration);
                }
                await UniTask.Yield(PlayerLoopTiming.Update, token);
            }
            if (_sharedAudioSource != null)
            {
                _sharedAudioSource.volume = _targetVolume;
                if (_targetVolume <= 0.01f)
                {
                    _sharedAudioSource.Stop();
                    _sharedAudioSource = null;
                }
            }
        }
        catch (System.OperationCanceledException) { }
    }

    private void OnTriggerStay2D(Collider2D other)
    {
        if (other.CompareTag("Player") && Time.time > _lastHitTime + hitCooldown)
        {
            EffectManager.Instance.PlayEffect(HitEffect, other.transform.position);
            _lastHitTime = Time.time;
            var damageable = other.GetComponent<IDamageable>();
            if (damageable != null) damageable.TakeDamage(Mathf.RoundToInt(contactDamage * (DifficultyManager.Instance != null ? DifficultyManager.Instance.GetEnemyDamageMultiplier() : 1f)));
        }
    }

    public async UniTask RunBuzzsawStraight(
        Vector2 startPos, Vector2 endPos, float appearTime, float speed, 
        bool isClockwise, GameObject sparkPrefab, float fireInterval,
        int sparkCount, float spreadPower, float spreadAngle, float sparkSpeed, int sparkDamage,
        CancellationToken token)
    {
        CancellationTokenSource fireCts = null;

        try
        {
            _currentMoveDir = (endPos - startPos).normalized;
            Vector2 entryPos = startPos - _currentMoveDir * 2f;
            transform.position = entryPos;

            float elapsed = 0f;
            while (elapsed < appearTime && !token.IsCancellationRequested)
            {
                elapsed += Time.deltaTime;
                transform.position = Vector2.Lerp(entryPos, startPos, elapsed / appearTime);
                RotateVisual(isClockwise);
                await UniTask.Yield(PlayerLoopTiming.Update, token);
            }
            transform.position = startPos;

            fireCts = new CancellationTokenSource();
            var combinedCts = CancellationTokenSource.CreateLinkedTokenSource(token, fireCts.Token);

            FireContinuousSparksLoop(sparkPrefab, fireInterval, sparkCount, spreadPower, spreadAngle, sparkSpeed, sparkDamage, combinedCts.Token).Forget();

            float dist = Vector2.Distance(startPos, endPos);
            float timeToMove = dist / speed;
            float moveTimer = 0f;

            while (moveTimer < timeToMove && !token.IsCancellationRequested)
            {
                moveTimer += Time.deltaTime;
                transform.position = Vector2.Lerp(startPos, endPos, moveTimer / timeToMove);
                RotateVisual(isClockwise);
                await UniTask.Yield(PlayerLoopTiming.Update, token);
            }
            transform.position = endPos;

            fireCts.Cancel();

            Vector2 exitTarget = endPos + _currentMoveDir * 3f;
            
            float exitElapsed = 0f;
            float exitTime = 0.5f;
            while (exitElapsed < exitTime && !token.IsCancellationRequested)
            {
                exitElapsed += Time.deltaTime;
                transform.position = Vector2.Lerp(endPos, exitTarget, exitElapsed / exitTime);
                RotateVisual(isClockwise);
                await UniTask.Yield(PlayerLoopTiming.Update, token);
            }
        }
        catch (System.OperationCanceledException) { }
        finally
        {
            fireCts?.Cancel();
            fireCts?.Dispose();
            if (gameObject != null && gameObject.activeInHierarchy)
            {
                ObjectPoolManager.Instance.Release(gameObject);
            }
        }
    }

    private void RotateVisual(bool isClockwise)
    {
        float rotSpeed = isClockwise ? -1000f : 1000f;
        if (sawVisual != null)
            sawVisual.Rotate(0, 0, rotSpeed * Time.deltaTime);
        else
            transform.Rotate(0, 0, rotSpeed * Time.deltaTime);
    }
    
    private async UniTaskVoid FireContinuousSparksLoop(GameObject sparkPrefab, float interval, int count, float power, float angle, float speed, int damage, CancellationToken token)
    {
        try
        {
            while (!token.IsCancellationRequested)
            {
                if (sparkPrefab != null)
                {
                    if (sparkSpawnPoints != null && sparkSpawnPoints.Count > 0)
                    {
                        foreach (var spawnPoint in sparkSpawnPoints)
                        {
                            if (spawnPoint == null) continue;
                            
                            Vector2 dir = (spawnPoint.position - transform.position).normalized;
                            BulletPattern.FireGravitySpread(
                                sparkPrefab, spawnPoint.position, dir, count, power, angle, speed, damage,
                                (obj) =>
                                {
                                    var b = obj.GetComponent<BulletBase>();
                                    if (b != null)
                                    {
                                        b.useGravity = true;
                                        b.ApplyPhysicsSetting();
                                    }
                                }
                            );
                        }
                    }
                    else
                    {
                        // Fallback
                        Vector2 backDir = -_currentMoveDir;
                        Vector3 origin = transform.position + (Vector3)backDir * sparkSpawnOffset;
                        
                        BulletPattern.FireGravitySpread(
                            sparkPrefab, origin, backDir, count, power, angle, speed, damage,
                            (obj) =>
                            {
                                var b = obj.GetComponent<BulletBase>();
                                if (b != null)
                                {
                                    b.useGravity = true;
                                    b.ApplyPhysicsSetting();
                                }
                            }
                        );
                    }
                }
                await UniTask.Delay(System.TimeSpan.FromSeconds(interval), cancellationToken: token);
            }
        }
        catch (System.OperationCanceledException) { }
    }
}
