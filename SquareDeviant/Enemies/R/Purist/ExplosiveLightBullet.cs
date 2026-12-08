using UnityEngine;
using Cysharp.Threading.Tasks;


public class ExplosiveLightBullet : BulletBase
{
    [Header("爆発光弾設定")]
    [SerializeField] private float fuseTime = 2.0f;
    [SerializeField] private float explosionRadius = 1.5f;
    [SerializeField] private int explosionDamage = 10;
    [SerializeField] private GameObject explosionEffectPrefab;
    [SerializeField] private LayerMask playerLayer;

    protected override void Awake()
    {
        base.Awake();
    }

    protected override void OnEnable()
    {
        ScheduleExplosion().Forget();
    }

    private async UniTaskVoid ScheduleExplosion()
    {
        await UniTask.Delay(System.TimeSpan.FromSeconds(fuseTime),
            cancellationToken: this.GetCancellationTokenOnDestroy());
        Explode();
    }

    private void Explode()
    {
        if (explosionEffectPrefab != null)
        {
            var eff = ObjectPoolManager.Instance.GetObject(
                explosionEffectPrefab, transform.position, Quaternion.identity);
            ObjectPoolManager.Instance.Release(eff, 1.5f);
        }

        var hits = Physics2D.OverlapCircleAll(transform.position, explosionRadius, playerLayer);
        foreach (var hit in hits)
        {
            var damageable = hit.GetComponent<IDamageable>();
            damageable?.TakeDamage(explosionDamage);
        }

        ObjectPoolManager.Instance.Release(gameObject);
    }
}
