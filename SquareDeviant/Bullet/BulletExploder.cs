using UnityEngine;
using Cysharp.Threading.Tasks;
using System;

public class BulletExploder : BulletBase
{
    [Header("爆発設定")]

    [SerializeField] protected bool useAutoExplode = true;
    [SerializeField] protected float autoExplodeDelay = 2f;

    [SerializeField] protected bool useExplodeDamage = true;

    [SerializeField] protected float warningDuration = 0.5f;
    [SerializeField] protected bool useCameraShake = true;

    [Header("爆発エフェクト（+Hitbox）")]
    [SerializeField] protected float baseExplosionRadius = 7.5f;
    [SerializeField] protected int baseExplosionDamage = 100;
    protected float explosionRadius;
    protected int explosionDamage;
    [SerializeField] protected EffectDataSO explosionEffect;
    [SerializeField] protected EffectDataSO warningEffect;


    [SerializeField] protected bool stopMovementOnWarning = false;

    [Header("小弾の設定（オプション）")]
    [SerializeField] protected GameObject smallBulletPrefab;
    [SerializeField] protected int smallCount = 8;
    [SerializeField] protected float smallSpeed = 5f;
    [SerializeField] protected int smallDamage = 10;

    protected int defaultSmallCount;
    protected float defaultSmallSpeed;
    protected int defaultSmallDamage;

    protected System.Collections.Generic.List<Collider2D> _hitList = new System.Collections.Generic.List<Collider2D>(16);
    protected ContactFilter2D _filter = new ContactFilter2D();

    protected System.Threading.CancellationTokenSource cts;
    public bool HasExploded { get; protected set; } = false;

    protected override void Awake()
    {
        base.Awake();
        defaultSmallCount = smallCount;
        defaultSmallSpeed = smallSpeed;
        defaultSmallDamage = smallDamage;

        _filter.useTriggers = true;
        _filter.useLayerMask = false;
    }

    protected void Start()
    {
        ApplyDifficultySettings();
    }

    protected override void OnEnable()
    {
        smallCount = defaultSmallCount;
        smallSpeed = defaultSmallSpeed;
        smallDamage = defaultSmallDamage;
        HasExploded = false;

        base.OnEnable();

        // プールによる再利用時に、前の非同期処理が予期せず実行されるのを防ぐための初期化
        cts?.Cancel();
        cts?.Dispose();
        cts = new System.Threading.CancellationTokenSource();

        if (useAutoExplode && autoExplodeDelay > 0)
        {
            AutoExplodeSequence(cts.Token).Forget();
        }
        ApplyDifficultySettings();
    }

    protected override void OnDisable()
    {
        cts?.Cancel();
        cts?.Dispose();
        cts = null;
        base.OnDisable();
    }

    private async UniTaskVoid AutoExplodeSequence(System.Threading.CancellationToken token)
    {

        bool isCanceled = await UniTask.Delay(TimeSpan.FromSeconds(autoExplodeDelay), cancellationToken: token).SuppressCancellationThrow();
        if (isCanceled) return;

        Explode();
    }


    public virtual void Explode()
    {
        if (HasExploded) return;
        HasExploded = true;

        // 破棄処理中に呼ばれた場合のエラーを防ぐため、安全なトークンを生成してフォールバックする
        var token = cts != null ? cts.Token : new System.Threading.CancellationToken(true);
        ExplodeSequenceAsync(token).Forget();
    }


    private async UniTaskVoid ExplodeSequenceAsync(System.Threading.CancellationToken token)
    {
        // プレイヤーに爆発範囲を正確に視認させるため、警告中は位置を固定する
        if (stopMovementOnWarning && rb != null) rb.linearVelocity = Vector2.zero;

        if (useExplodeDamage)
        {
            if (warningEffect != null)
            {
                EffectManager.Instance.PlayWarning(warningEffect, transform.position, warningDuration, explosionRadius, transform);
            }

            bool isCanceled = await UniTask.Delay(TimeSpan.FromSeconds(warningDuration), cancellationToken: token).SuppressCancellationThrow();
            if (isCanceled) return;

            ExecuteExplosionDamageAndEffect();
        }

        if (smallBulletPrefab != null && smallCount > 0)
        {
            BulletPattern.FireCircle(smallBulletPrefab, transform.position, smallCount, smallSpeed, smallDamage);
        }

        Deactivate();
    }


    protected void ExecuteExplosionDamageAndEffect()
    {
        if (explosionEffect != null)
        {
            EffectManager.Instance.PlayEffect(explosionEffect, transform.position, explosionRadius);
        }

        int hitCount = Physics2D.OverlapCircle(transform.position, explosionRadius, _filter, _hitList);
        for (int i = 0; i < hitCount; i++)
        {
            var hit = _hitList[i];
            if (hit == null) continue;

            if (hit.CompareTag("Player"))
            {
                var damageable = hit.GetComponent<IDamageable>();
                damageable?.TakeDamage(explosionDamage);
            }
        }

        if (CameraShake.Instance != null && useCameraShake)
        {
            CameraShake.Instance.Shake(0.3f, 0.3f);
        }
    }

    protected override void OnCollisionEnter2D(Collision2D other)
    {
        base.OnCollisionEnter2D(other);
        if (other.gameObject.CompareTag("EdgeWall") || other.gameObject.CompareTag("Wall") || other.gameObject.CompareTag("DestructiveObject"))
        {
            if (!useReflection || bounceCount >= maxBounceCount) Explode();
        }
    }

    protected override void OnTriggerEnter2D(Collider2D other)
    {
        base.OnTriggerEnter2D(other);
        if (other.CompareTag("EdgeWall") || other.CompareTag("Wall") || other.CompareTag("DestructiveObject"))
        {
            if (!useReflection || bounceCount >= maxBounceCount) Explode();
        }
    }

    public void Setting(int amount, float speed, bool gravity, bool reflection, bool penetration, int bounceAmount)
    {
        smallCount = amount;
        smallSpeed = speed;
        useGravity = gravity;
        useReflection = reflection;
        usePenetration = penetration;
        maxBounceCount = bounceAmount;
        ApplyPhysicsSetting();
        ApplyDifficultySettings();
    }

    protected virtual void ApplyDifficultySettings()
    {
        explosionRadius = baseExplosionRadius;
        explosionDamage = baseExplosionDamage;

        if (DifficultyManager.Instance == null) return;

        switch (DifficultyManager.Instance.CurrentDifficulty)
        {
            case DifficultyManager.DifficultyLevel.Easy:
                explosionRadius = baseExplosionRadius * 0.75f;
                explosionDamage = (int)(baseExplosionDamage * 0.5f);
                break;
            case DifficultyManager.DifficultyLevel.Normal:
                break;
            case DifficultyManager.DifficultyLevel.Hard:
                explosionRadius = baseExplosionRadius * 1.25f;
                explosionDamage = (int)(baseExplosionDamage * 1.5f);
                break;
        }
    }
}
