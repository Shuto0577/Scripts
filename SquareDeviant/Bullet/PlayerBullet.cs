using UnityEngine;
using Cysharp.Threading.Tasks;
using System;

[RequireComponent(typeof(Rigidbody2D))]
public class PlayerBullet : MonoBehaviour
{
    [Header("デフォルト設定")]
    [SerializeField] private int _debugDamage = 1;
    [SerializeField] private float _lifeTime = 3.0f; // パフォーマンス低下を防ぐため、画面外判定から漏れた弾も一定時間で強制回収する。
    [SerializeField] private EffectDataSO _hitEnemyEff;
    [SerializeField] private EffectDataSO _hitBarrierEff;

    [Header("弾の種類")]
    public bool isWideShot = false;

    public bool isEnemy = false;

    private int _currentDamage;
    private Rigidbody2D _rb;
    private PlayerSpecialSystem _specialSystem;
    private System.Threading.CancellationTokenSource _cts;

    void Awake()
    {
        _rb = GetComponent<Rigidbody2D>();
    }

    void OnEnable()
    {
        _currentDamage = _debugDamage;

        SetOwner(false);

        _cts = new System.Threading.CancellationTokenSource();
        AutoDeactivateSequence(_cts.Token).Forget();

        if (_specialSystem == null)
        {
            _specialSystem = FindFirstObjectByType<PlayerSpecialSystem>();
        }
    }

    void OnDisable()
    {
        _cts?.Cancel();
        _cts?.Dispose();
        _cts = null;

        if (_rb != null) _rb.linearVelocity = Vector2.zero;
    }

    private async UniTask AutoDeactivateSequence(System.Threading.CancellationToken token)
    {
        bool isCanceled = await UniTask.Delay(TimeSpan.FromSeconds(_lifeTime), cancellationToken: token).SuppressCancellationThrow();
        if (isCanceled) return;
        Deactivate();
    }

    void OnBecameInvisible()
    {
        Deactivate();
    }

    public void Initialize(Vector2 direction, float speed, int damage)
    {
        _currentDamage = damage;
        _rb.linearVelocity = direction * speed;

        float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
        transform.rotation = Quaternion.AngleAxis(angle - 90f, Vector3.forward);
    }

    public void SetOwner(bool isEnemy)
    {
        this.isEnemy = isEnemy;
        // UnityのPhysics2Dのマトリックスを用いたレイヤーベースの衝突判定に最適化するため、LayerとTagを動的に切り替える。
        if (isEnemy)
        {
            gameObject.tag = "EnemyBullet";
            gameObject.layer = LayerMask.NameToLayer("EnemyBullet");
        }
        else
        {
            gameObject.tag = "PlayerBullet";
            gameObject.layer = LayerMask.NameToLayer("PlayerBullet");
        }
    }

    public void Reflect(Vector2 newVelocity)
    {
        _rb.linearVelocity = newVelocity;

        SetOwner(true);

        float angle = Mathf.Atan2(newVelocity.y, newVelocity.x) * Mathf.Rad2Deg;
        transform.rotation = Quaternion.AngleAxis(angle - 90f, Vector3.forward);
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (other.CompareTag("Destroy"))
        {
            Deactivate();
            return;
        }

        if (other.GetComponent<BarrierObject>() != null)
        {
            EffectManager.Instance.PlayEffect(_hitBarrierEff, transform.position, 1f);
            Deactivate();
            return;
        }

        IDamageable target = other.GetComponent<IDamageable>();
        if (target != null)
        {
            if (isEnemy)
            {
                if (other.CompareTag("Player"))
                {
                    target.TakeDamage(_currentDamage);
                    EffectManager.Instance.PlayEffect(_hitEnemyEff, transform.position, 1f);
                    Deactivate();
                }
            }
            else
            {
                if (!other.CompareTag("Player"))
                {
                    target.TakeDamage(_currentDamage);
                    EffectManager.Instance.PlayEffect(_hitEnemyEff, other.transform.position, 1f);
                    if (_specialSystem != null)
                    {
                        _specialSystem.AddGauge(_specialSystem.gainOnHit);
                    }
                    Deactivate();
                }
            }
        }
    }

    private void Deactivate()
    {
        ObjectPoolManager.Instance.Release(gameObject);
    }
}
