using UnityEngine;
using Cysharp.Threading.Tasks;
using System.Threading;
using System.Collections.Generic;

/// <summary>
/// Builder S3 巨大丸ノコオブジェクト。
/// 指定された画面の四隅から出現し、壁に沿って周回しながら火花（弾）を散らして去っていく。
/// </summary>
[RequireComponent(typeof(Rigidbody2D), typeof(Collider2D))]
public class BuilderBuzzsaw : MonoBehaviour
{
    [Header("ダメージ設定")]
    [SerializeField] private int contactDamage = 30;
    [SerializeField] private float hitCooldown = 0.5f;
    [SerializeField] private EffectDataSO HitEffect;

    [Header("ビジュアル")]
    [Tooltip("回転させるノコギリの画像オブジェクト（未指定なら親ごと回す）")]
    [SerializeField] private Transform sawVisual;

    [Tooltip("丸ノコの中心から、どれくらい『後ろ』から火花を出すかの距離")]
    [SerializeField] private float sparkSpawnOffset = 1.8f;

    [Header("SE")]
    [SerializeField] private AudioClip buzzsawSound;

    private float _lastHitTime = -100f;
    private Vector2 _currentMoveDir;

    private AudioSource _audioSource;
    private static HashSet<BuilderBuzzsaw> _activeSaws = new HashSet<BuilderBuzzsaw>();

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
        bool isAnyPlaying = false;
        BuilderBuzzsaw firstSaw = null;

        foreach (var saw in _activeSaws)
        {
            if (firstSaw == null) firstSaw = saw;

            if (saw._audioSource != null && saw._audioSource.isPlaying)
            {
                isAnyPlaying = true;
                break;
            }
        }

        if (!isAnyPlaying && firstSaw != null)
        {
            if (firstSaw._audioSource != null && firstSaw.buzzsawSound != null)
            {
                firstSaw._audioSource.clip = firstSaw.buzzsawSound;
                firstSaw._audioSource.Play();
            }
        }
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

    public async UniTask RunBuzzsaw(
        float minX, float maxX, float minY, float maxY,
        int startCorner, bool isClockwise, float duration,
        GameObject sparkPrefab, float speed, float fireInterval,
        int sparkCount, float spreadPower, float spreadAngle, float sparkSpeed, int sparkDamage,
        CancellationToken token)
    {
        CancellationTokenSource fireCts = null;

        try
        {
            Vector2 center = new Vector2((minX + maxX) / 2f, (minY + maxY) / 2f);

            Vector2[] corners = new Vector2[4] {
                new Vector2(minX, maxY),
                new Vector2(maxX, maxY),
                new Vector2(maxX, minY),
                new Vector2(minX, minY)
            };

            Vector2[] offsets = new Vector2[4] {
                new Vector2(-3, 3),
                new Vector2(3, 3),
                new Vector2(3, -3),
                new Vector2(-3, -3)
            };

            Vector2 startPos = corners[startCorner] + offsets[startCorner];
            Vector2 endPos = corners[startCorner];
            transform.position = startPos;

            _currentMoveDir = (endPos - startPos).normalized;

            float appearTime = 0.5f;
            float elapsed = 0f;
            while (elapsed < appearTime && !token.IsCancellationRequested)
            {
                elapsed += Time.deltaTime;
                transform.position = Vector2.Lerp(startPos, endPos, elapsed / appearTime);
                RotateVisual(isClockwise);
                await UniTask.Yield(PlayerLoopTiming.Update, token);
            }
            transform.position = endPos;

            fireCts = new CancellationTokenSource();
            var combinedCts = CancellationTokenSource.CreateLinkedTokenSource(token, fireCts.Token);

            FireSparksLoop(sparkPrefab, fireInterval, sparkCount, spreadPower, spreadAngle, sparkSpeed, sparkDamage, center, combinedCts.Token).Forget();

            int currentCorner = startCorner;
            int dir = isClockwise ? 1 : -1;
            float phaseTimer = appearTime;

            while (phaseTimer < duration && !token.IsCancellationRequested)
            {
                int nextCorner = (currentCorner + dir + 4) % 4;
                Vector2 moveStart = corners[currentCorner];
                Vector2 moveTarget = corners[nextCorner];

                _currentMoveDir = (moveTarget - moveStart).normalized;

                float dist = Vector2.Distance(moveStart, moveTarget);
                float timeToMove = dist / speed;
                float moveTimer = 0f;

                while (moveTimer < timeToMove && phaseTimer < duration && !token.IsCancellationRequested)
                {
                    moveTimer += Time.deltaTime;
                    phaseTimer += Time.deltaTime;
                    transform.position = Vector2.Lerp(moveStart, moveTarget, moveTimer / timeToMove);
                    RotateVisual(isClockwise);
                    await UniTask.Yield(PlayerLoopTiming.Update, token);
                }

                transform.position = moveTarget;
                currentCorner = nextCorner;
            }

            fireCts.Cancel();

            Vector2 currentP = transform.position;
            Vector2 outwardDir = (currentP - center).normalized;
            Vector2 exitTarget = currentP + outwardDir * 5f;

            _currentMoveDir = (exitTarget - currentP).normalized;

            float exitElapsed = 0f;
            float exitTime = 0.5f;
            while (exitElapsed < exitTime && !token.IsCancellationRequested)
            {
                exitElapsed += Time.deltaTime;
                transform.position = Vector2.Lerp(currentP, exitTarget, exitElapsed / exitTime);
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

    private async UniTaskVoid FireSparksLoop(GameObject sparkPrefab, float interval, int count, float power, float angle, float speed, int damage, Vector2 center, CancellationToken token)
    {
        try
        {
            while (!token.IsCancellationRequested)
            {
                if (sparkPrefab != null)
                {
                    Vector2 backDir = -_currentMoveDir;
                    Vector3 origin = transform.position + (Vector3)backDir * sparkSpawnOffset;
                    Vector2 inwardDir = (center - (Vector2)origin).normalized;

                    BulletPattern.FireGravitySpread(
                        sparkPrefab, origin, inwardDir, count, power, angle, speed, damage,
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
                await UniTask.Delay(System.TimeSpan.FromSeconds(interval), cancellationToken: token);
            }
        }
        catch (System.OperationCanceledException) { }
    }
}

