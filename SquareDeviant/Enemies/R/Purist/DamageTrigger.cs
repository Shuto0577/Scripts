using UnityEngine;


public class DamageTrigger : MonoBehaviour
{
    [Header("ダメージトリガー設定")]
    [SerializeField] private int damagePerTick = 5;
    [SerializeField] private float tickInterval = 0.5f;

    private float _tickTimer;

    public System.Collections.Generic.List<Collider2D> SafeZoneColliders { get; set; } = new System.Collections.Generic.List<Collider2D>();

    private void OnEnable()
    {
        _tickTimer = 0f;
    }

    private void Update()
    {
        _tickTimer += Time.deltaTime;
    }

    private void OnTriggerStay2D(Collider2D other)
    {
        if (!this.enabled || !isActiveAndEnabled) return;

        if (_tickTimer < tickInterval) return;

        if (other.CompareTag("Player"))
        {
            bool isSafe = false;
            foreach (var safeZone in SafeZoneColliders)
            {
                if (safeZone != null && safeZone.OverlapPoint(other.transform.position))
                {
                    isSafe = true;
                    break;
                }
            }
            if (isSafe) return;

            var damageable = other.GetComponent<IDamageable>();
            damageable?.TakeDamage(damagePerTick);
            _tickTimer = 0f;
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (!this.enabled || !isActiveAndEnabled) return;

        if (other.CompareTag("Player"))
        {
            bool isSafe = false;
            foreach (var safeZone in SafeZoneColliders)
            {
                if (safeZone != null && safeZone.OverlapPoint(other.transform.position))
                {
                    isSafe = true;
                    break;
                }
            }
            if (isSafe) return;

            var damageable = other.GetComponent<IDamageable>();
            damageable?.TakeDamage(damagePerTick);
            _tickTimer = 0f;
        }
    }
}
