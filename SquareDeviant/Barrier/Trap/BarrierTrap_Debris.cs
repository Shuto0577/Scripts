using UnityEngine;

[RequireComponent(typeof(Rigidbody2D), typeof(Collider2D))]
public class BarrierTrap_Debris : MonoBehaviour
{
    [SerializeField] private float speed = 10f;
    [SerializeField] private int damage = 10;
    [SerializeField] private EffectDataSO spritEffect;
    [SerializeField] private EffectDataSO hitEffect;

    [HideInInspector] public int generation = 0;
    private Rigidbody2D _rb;
    private Vector2 _dir;

    private void Awake()
    {
        _rb = GetComponent<Rigidbody2D>();
        _rb.gravityScale = 0f;
        // 弾速が速いため、Physics2DのCollisionイベントを待たずにOnTriggerEnterで即時貫通判定と反射計算を行うためのアーキテクチャ
        GetComponent<Collider2D>().isTrigger = true;
    }

    public void Initialize(Vector2 direction, int gen)
    {
        _dir = direction.normalized;
        generation = gen;
        _rb.linearVelocity = _dir * speed;

        _rb.linearVelocity = _dir * speed;

        float scale = 0.5f - (gen * 0.1f);
        transform.localScale = new Vector3(scale, scale, 1f);
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (other.CompareTag("Player"))
        {
            other.GetComponent<IDamageable>()?.TakeDamage(damage);
            EffectManager.Instance.PlayEffect(hitEffect, other.transform.position);
            return;
        }

        if (other.CompareTag("EdgeWall") || other.GetComponent<BarrierObject>() != null)
        {
            if (generation < 1)
            {
                Vector2 normal = ((Vector2)transform.position - other.ClosestPoint(transform.position)).normalized;

                if (normal == Vector2.zero) normal = -_dir;
                Vector2 reflectDir = Vector2.Reflect(_dir, normal).normalized;

                SpawnSplitDebris(reflectDir);
                SpawnSplitDebris(Quaternion.Euler(0, 0, -30f) * reflectDir);
                SpawnSplitDebris(Quaternion.Euler(0, 0, 30f) * reflectDir);

                EffectManager.Instance.PlayEffect(spritEffect, transform.position);
            }

            ObjectPoolManager.Instance.Release(gameObject);
        }
    }

    private void SpawnSplitDebris(Vector2 dir)
    {
        GameObject obj = ObjectPoolManager.Instance.GetObject(gameObject, transform.position, Quaternion.identity);
        obj.GetComponent<BarrierTrap_Debris>().Initialize(dir, generation + 1);
    }
}