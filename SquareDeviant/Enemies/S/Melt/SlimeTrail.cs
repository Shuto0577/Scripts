using UnityEngine;
using System.Collections.Generic;

[RequireComponent(typeof(Collider2D))]
public class SlimeTrail : MonoBehaviour
{
    private int _damage;
    private float _damageInterval = 0.5f;
    private Dictionary<Collider2D, float> _hitTimes = new Dictionary<Collider2D, float>();

    private Collider2D _col;

    public void Initialize(int damage, float duration, Color color)
    {
        _damage = damage;
        if (_col == null) _col = GetComponent<Collider2D>();
        if (_col != null) _col.enabled = true;

        CancelInvoke(nameof(ReleaseSelf));
        Invoke(nameof(ReleaseSelf), duration);
    }

    private void OnEnable()
    {
        CancelInvoke(nameof(ReleaseSelf));
        _hitTimes.Clear();
        if (_col == null) _col = GetComponent<Collider2D>();
        if (_col != null) _col.enabled = true;
    }

    private void ReleaseSelf()
    {
        _hitTimes.Clear();
        ObjectPoolManager.Instance.Release(gameObject);
    }

    private void OnTriggerStay2D(Collider2D other)
    {
        if (!other.CompareTag("Player")) return;

        if (!_hitTimes.TryGetValue(other, out float lastHit))
            lastHit = -999f;

        if (Time.time - lastHit >= _damageInterval)
        {
            var dmg = other.GetComponent<IDamageable>();
            if (dmg != null)
            {
                dmg.TakeDamage(_damage);
                _hitTimes[other] = Time.time;
            }
        }
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        _hitTimes.Remove(other);
    }
}
