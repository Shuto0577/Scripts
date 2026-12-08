using UnityEngine;

public class VacuumBullet : MonoBehaviour
{
    public float decelerateRate = 0.5f;
    public float minSpeed = 0.5f;

    private Rigidbody2D _rb;
    private bool _isVacuuming = false;
    private Transform _target;
    private float _vacuumSpeed = 20f;
    private System.Action _onCollected;

    private bool _isBursting = false;
    private float _burstInitialSpeed;
    private float _burstFinalSpeed;
    private float _burstDuration;
    private float _burstTimer;
    private Vector2 _burstDir;

    void Awake()
    {
        _rb = GetComponent<Rigidbody2D>();
    }

    void OnEnable()
    {
        _isVacuuming = false;
        _isBursting = false;
        _target = null;
        _onCollected = null;
    }

    void FixedUpdate()
    {
        if (_rb == null) return;

        if (_isVacuuming)
        {
            if (_target != null)
            {
                Vector2 dir = (_target.position - transform.position).normalized;
                _rb.linearVelocity = dir * _vacuumSpeed;

                _vacuumSpeed += 10f * Time.fixedDeltaTime;

                if (Vector2.Distance(transform.position, _target.position) < 1.0f)
                {
                    _onCollected?.Invoke();
                    ObjectPoolManager.Instance.Release(gameObject);
                }
            }
        }
        else if (_isBursting)
        {
            // 放出フェーズ: 初速から最終速度へLerpで減速
            _burstTimer += Time.fixedDeltaTime;
            float t = Mathf.Clamp01(_burstTimer / _burstDuration);
            float speed = Mathf.Lerp(_burstInitialSpeed, _burstFinalSpeed, t);
            _rb.linearVelocity = _burstDir * speed;

            if (t >= 1f)
            {
                _isBursting = false;
            }
        }
        else
        {
            if (_rb.linearVelocity.sqrMagnitude > minSpeed * minSpeed)
            {
                _rb.linearVelocity *= decelerateRate;
            }
        }
    }

    public void StartVacuum(Transform target, System.Action onCollected)
    {
        _isBursting = false;
        _isVacuuming = true;
        _target = target;
        _onCollected = onCollected;
        _vacuumSpeed = 5f;

        // 到達後に Destroyer でコライダーを無効にするため、ここでは何もしない
    }

    public void LaunchBurst(Vector2 direction, float initialSpeed, float finalSpeed, float duration)
    {
        _isVacuuming = false;
        _isBursting = true;
        _burstDir = direction.normalized;
        _burstInitialSpeed = initialSpeed;
        _burstFinalSpeed = finalSpeed;
        _burstDuration = duration;
        _burstTimer = 0f;
        _rb.linearVelocity = _burstDir * initialSpeed;

        var coll = GetComponent<Collider2D>();
        if (coll != null) coll.enabled = true;
    }
}
