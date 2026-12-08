using UnityEngine;
using System.Collections.Generic;

[RequireComponent(typeof(BoxCollider2D))]
public class SwordHitbox : MonoBehaviour
{
    [SerializeField] private EffectDataSO _hitEff;
    [SerializeField] private EffectDataSO _hitObjEff;
    private int _currentDamage;
    [SerializeField] private SharpController controller;

    public void SetDamage(int damage)
    {
        _currentDamage = damage;
    }

    private BoxCollider2D _collider;
    
    // 同じフレームで複数のコライダー（腕と胴体など）を持つ敵に対して、1回のスイングで多段ヒットしてしまうバグを防ぐためのID記録用
    private HashSet<int> _hitTargets = new HashSet<int>();
    [SerializeField] private LayerMask _hitLayers;

    private int _enemyLayer;
    private int _enemyBulletLayer;
    private int _enemyMeleeLayer;
    private int _destructiveObjectLayer;

    void Awake()
    {
        _collider = GetComponent<BoxCollider2D>();

        _enemyLayer = LayerMask.NameToLayer("Enemy");
        _enemyBulletLayer = LayerMask.NameToLayer("EnemyBullet");
        _enemyMeleeLayer = LayerMask.NameToLayer("EnemyMelee");
        _destructiveObjectLayer = LayerMask.NameToLayer("DestructiveObject");
    }

    void OnEnable()
    {
        _hitTargets.Clear();
    }

    void Update()
    {
        if (_collider == null) return;

        Vector2 center = transform.TransformPoint(_collider.offset);
        Vector2 size = _collider.size;
        float angle = transform.eulerAngles.z;

        // OnTriggerEnterのような物理エンジンのイベント駆動では、高速で振られる剣の判定がフレーム間で敵をすり抜ける（いわゆるトンネル効果）可能性があるため、毎フレームOverlapBoxAllで明示的に空間内をチェックする
        Collider2D[] results = Physics2D.OverlapBoxAll(center, size, angle, _hitLayers);

        foreach (var col in results)
        {
            if (col.gameObject == gameObject) continue;

            int id = col.GetInstanceID();
            if (_hitTargets.Contains(id)) continue;

            int layer = col.gameObject.layer;
            bool isHit = false;

            if (layer == _enemyLayer)
            {
                IDamageable target = col.GetComponent<IDamageable>();
                if (target != null)
                {
                    target.TakeDamage(_currentDamage);
                    if (_hitEff != null) EffectManager.Instance.PlayEffect(_hitEff, col.transform.position);
                    controller.OnDamageDealt();
                    Debug.Log($"Hit Enemy! Given {_currentDamage} damage.");
                    isHit = true;
                }
            }
            else if (layer == _enemyBulletLayer)
            {
                BulletBase bullet = col.GetComponent<BulletBase>();
                if (bullet != null)
                {
                    // 反射した弾がさらに剣の判定に触れて二重に反射処理が行われると、進行方向が逆転してプレイヤーに向かってくるバグを防ぐため
                    if (bullet.IsReflected) continue;

                    Rigidbody2D rb = col.GetComponent<Rigidbody2D>();
                    if (rb != null) rb.linearVelocity = -rb.linearVelocity;
                    bullet.Reflect();
                }

                controller.OnReflect(col.gameObject);
                isHit = true;
            }
            else if (layer == _enemyMeleeLayer)
            {
                controller.OnParry(col.gameObject);
                isHit = true;
            }
            else if (layer == _destructiveObjectLayer)
            {
                IDamageable target = col.GetComponent<IDamageable>();
                if (target != null)
                {
                    target.TakeDamage(_currentDamage);
                    if (_hitEff != null) EffectManager.Instance.PlayEffect(_hitObjEff, col.transform.position);
                    controller.OnDamageDealt();
                    Debug.Log($"Hit DestructiveObject! Given {_currentDamage} damage.");
                    isHit = true;
                }
            }

            if (isHit)
            {
                _hitTargets.Add(id);
            }
        }
    }
}
