using UnityEngine;
using Cysharp.Threading.Tasks;

[RequireComponent(typeof(Collider2D))]
public class BarrierTrap_Poison : MonoBehaviour
{
    [SerializeField] private float duration = 4.0f;
    [SerializeField] private int damagePerTick = 5;
    [SerializeField] private float damageInterval = 0.5f;

    [Header("演出設定")]
    [Tooltip("ガス発生終了後、パーティクルが完全に消え去るまでの猶予時間")]
    [SerializeField] private float fadeOutTime = 2.0f;

    private float _lastHitTime = 0f;
    private Collider2D _collider;
    private ParticleSystem _particle;

    private void Awake()
    {
        _collider = GetComponent<Collider2D>();
        _particle = GetComponentInChildren<ParticleSystem>();
    }

    private System.Threading.CancellationTokenSource _cts;

    private void OnDisable()
    {
        _cts?.Cancel();
        _cts?.Dispose();
        _cts = null;
        if (_collider != null) _collider.enabled = false;
        if (_particle != null) _particle.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
    }

    private void OnEnable()
    {
        _cts?.Cancel();
        _cts?.Dispose();
        _cts = new System.Threading.CancellationTokenSource();

        // オブジェクトプールの再利用時、前回のフェードアウト状態（コライダー無効・エミッタ停止）を引き継いで無効化されるのを防ぐための状態リセット
        _collider.enabled = true;
        if (_particle != null)
        {
            _particle.Play(true);
        }

        AutoDestroySequence(_cts.Token).Forget();
    }

    private async UniTaskVoid AutoDestroySequence(System.Threading.CancellationToken token)
    {
        try
        {
            await UniTask.Delay(System.TimeSpan.FromSeconds(duration), cancellationToken: token);

            _collider.enabled = false;
            if (_particle != null)
            {
                // 視覚的なガスの消失と実際のダメージ判定の消失を同期させるため、ParticleSystem全体を破棄するのではなく新規放出のみを停止する
                _particle.Stop(true, ParticleSystemStopBehavior.StopEmitting);

                await UniTask.Delay(System.TimeSpan.FromSeconds(fadeOutTime), cancellationToken: token);
            }

            ObjectPoolManager.Instance.Release(gameObject);
        }
        catch (System.OperationCanceledException)
        {
        }
    }

    private void OnTriggerStay2D(Collider2D other)
    {
        if (other.CompareTag("Player") && Time.time > _lastHitTime + damageInterval)
        {
            _lastHitTime = Time.time;
            other.GetComponent<IDamageable>()?.TakeDamage(damagePerTick);
        }
    }
}