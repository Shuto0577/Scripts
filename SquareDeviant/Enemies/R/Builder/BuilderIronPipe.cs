using UnityEngine;
using Cysharp.Threading.Tasks;
using System.Threading;

[RequireComponent(typeof(Rigidbody2D))]
public class BuilderIronPipe : MonoBehaviour
{
    [Header("移動設定")]
    [SerializeField] private float fallSpeed = 3.0f;

    [Header("ダメージ")]
    [SerializeField] private int playerDamage = 20;
    [SerializeField] private float hitCooldown = 0.6f;
    [SerializeField] private EffectDataSO hitEffect;

    private float _lastPlayerHitTime = -100f;
    private CancellationTokenSource _cts;

    private void Awake()
    {
        var rb = GetComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Kinematic;
        rb.simulated = true;
    }

    private void OnEnable()
    {
        _cts = new CancellationTokenSource();
        _lastPlayerHitTime = -100f;

        FallLoop(_cts.Token).Forget();
    }

    private void OnDisable()
    {
        _cts?.Cancel();
        _cts?.Dispose();
        _cts = null;
    }

    private async UniTaskVoid FallLoop(CancellationToken token)
    {
        float screenBottom = Camera.main != null
            ? Camera.main.ScreenToWorldPoint(new Vector3(0, 0, Camera.main.nearClipPlane)).y
            : -10f;

        while (!token.IsCancellationRequested)
        {
            transform.position += Vector3.down * fallSpeed * Time.deltaTime;

            if (transform.position.y < screenBottom - 2f)
            {
                ObjectPoolManager.Instance.Release(gameObject);
                return;
            }

            await UniTask.Yield(PlayerLoopTiming.Update, token);
        }
    }

    private void OnTriggerStay2D(Collider2D other)
    {
        if (!other.CompareTag("Player")) return;
        if (Time.time < _lastPlayerHitTime + hitCooldown) return;
        _lastPlayerHitTime = Time.time;

        EffectManager.Instance.PlayEffect(hitEffect, other.transform.position);
        var damageable = other.GetComponent<IDamageable>();
        if (damageable != null) damageable.TakeDamage(Mathf.RoundToInt(playerDamage * (DifficultyManager.Instance != null ? DifficultyManager.Instance.GetEnemyDamageMultiplier() : 1f)));
    }
}
