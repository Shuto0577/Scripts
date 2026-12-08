using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(BoxCollider2D))]
public class ExperimentAcidArea : MonoBehaviour
{
    public float duration = 5f;
    public float damageInterval = 0.5f;
    public int damageAmount = 1;
    private Dictionary<IDamageable, float> _damageTimers = new Dictionary<IDamageable, float>();
    private BoxCollider2D _collider;

    private void Awake()
    {
        _collider = GetComponent<BoxCollider2D>();
        _collider.isTrigger = true;
    }

    private void Start()
    {
        Destroy(gameObject, duration);
    }

    private void OnTriggerStay2D(Collider2D other)
    {
        var damageable = other.GetComponent<IDamageable>();
        if (damageable != null && other.CompareTag("Player"))
        {
            if (!_damageTimers.ContainsKey(damageable))
            {
                _damageTimers[damageable] = 0f;
            }

            _damageTimers[damageable] -= Time.deltaTime;
            if (_damageTimers[damageable] <= 0f)
            {
                damageable.TakeDamage(damageAmount);
                _damageTimers[damageable] = damageInterval;
            }
        }
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        var damageable = other.GetComponent<IDamageable>();
        if (damageable != null && _damageTimers.ContainsKey(damageable))
        {
            _damageTimers.Remove(damageable);
        }
    }
}
