using UnityEngine;


[RequireComponent(typeof(Rigidbody2D))]
public class BulletTrailMarker : MonoBehaviour
{
    private Rigidbody2D _rb;
    private int _damage;
    private bool _scattered = false;

    void Awake()
    {
        _rb = GetComponent<Rigidbody2D>();
    }

    public void Initialize(int damage)
    {
        _damage = damage;
        _scattered = false;
        _rb.linearVelocity = Vector2.zero;
        _rb.bodyType = RigidbodyType2D.Kinematic;

        var col = GetComponent<Collider2D>();
        if (col != null) col.enabled = false;
    }


    public void Scatter(float minSpeed = 2f, float maxSpeed = 8f)
    {
        if (_scattered) return;
        _scattered = true;

        _rb.bodyType = RigidbodyType2D.Dynamic;
        Vector2 dir = Random.insideUnitCircle.normalized;
        float speed = Random.Range(minSpeed, maxSpeed);
        _rb.linearVelocity = dir * speed;

        var col = GetComponent<Collider2D>();
        if (col != null) col.enabled = true;

        ObjectPoolManager.Instance.Release(gameObject, 4f);
    }

    private void OnEnable()
    {
        _scattered = false;
        if (_rb == null) _rb = GetComponent<Rigidbody2D>();
        if (_rb != null)
        {
            _rb.bodyType = RigidbodyType2D.Kinematic;
            _rb.linearVelocity = Vector2.zero;
        }
        var col = GetComponent<Collider2D>();
        if (col != null) col.enabled = false;
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (!_scattered) return;
        if (other.CompareTag("Player"))
        {
            other.GetComponent<IDamageable>()?.TakeDamage(_damage);
        }
    }
}
