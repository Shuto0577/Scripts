using UnityEngine;
using Cysharp.Threading.Tasks;

public class BarrierTrap_Bomb : MonoBehaviour
{
    [SerializeField] private EffectDataSO warningEffect;
    [SerializeField] private EffectDataSO explosionEffect;
    [SerializeField] private float explosionDelay = 2.0f;
    [SerializeField] private float explosionRadius = 3.0f;
    [SerializeField] private int damage = 30;

    private System.Threading.CancellationTokenSource _cts;

    private void OnDisable()
    {
        _cts?.Cancel();
        _cts?.Dispose();
        _cts = null;
    }

    private void OnEnable()
    {
        _cts?.Cancel();
        _cts?.Dispose();
        _cts = new System.Threading.CancellationTokenSource();
        ExplosionSequence(_cts.Token).Forget();
    }

    private async UniTaskVoid ExplosionSequence(System.Threading.CancellationToken token)
    {
        try
        {
            // オブジェクトプールからのインスタンス化直後、Transformへの座標同期が完了していない状態での早期エフェクト再生による表示位置ズレを防ぐための待機フレーム
            await UniTask.Yield(PlayerLoopTiming.Update, token);

            if (warningEffect != null)
            {
                EffectManager.Instance.PlayWarning(warningEffect, transform.position, explosionDelay, explosionRadius);
            }

            await UniTask.Delay(System.TimeSpan.FromSeconds(explosionDelay), cancellationToken: token);

            if (explosionEffect != null)
            {
                EffectManager.Instance.PlayEffect(explosionEffect, transform.position, explosionRadius);
            }

            Collider2D[] hits = Physics2D.OverlapCircleAll(transform.position, explosionRadius, LayerMask.GetMask("Player"));
            foreach (var hit in hits)
            {
                hit.GetComponent<IDamageable>()?.TakeDamage(damage);
            }

            ObjectPoolManager.Instance.Release(gameObject);
        }
        catch (System.OperationCanceledException)
        {
        }
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, explosionRadius);
    }
}