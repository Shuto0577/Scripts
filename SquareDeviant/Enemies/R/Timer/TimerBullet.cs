using UnityEngine;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;


[RequireComponent(typeof(Rigidbody2D))]
public class TimerBullet : MonoBehaviour
{
    private List<Vector3> _posHistory = new List<Vector3>();
    private const float RecordInterval = 0.016f;
    private float _recordTimer = 0f;

    private Rigidbody2D _rb;
    private bool _isRecording = false;
    private bool _isPlayback = false;
    private bool _frozen = false;
    private int _playbackIndex;

    private int _damage;
    private Vector2 _initialVelocity;

    private const float BorderOutside = 0.12f;

    public int OwnerId { get; private set; }

    void Awake()
    {
        _rb = GetComponent<Rigidbody2D>();
    }

    public void Initialize(Vector2 velocity, int damage, int ownerId,
        float minX, float maxX, float minY, float maxY)
    {
        _damage = damage;
        _initialVelocity = velocity;
        OwnerId = ownerId;

        _posHistory.Clear();
        _isRecording = true;
        _isPlayback = false;
        _frozen = false;
        _recordTimer = 0f;
        _posHistory.Add(transform.position);

        _rb.linearVelocity = velocity;

        var sr = GetComponent<SpriteRenderer>();
        if (sr != null) sr.enabled = true;

        var col = GetComponent<Collider2D>();
        if (col != null) col.enabled = true;
    }

    public void InitializeFrozen(int damage, int ownerId, Vector2 releaseVelocity,
        float minX, float maxX, float minY, float maxY)
    {
        _damage = damage;
        _initialVelocity = releaseVelocity;
        OwnerId = ownerId;

        _posHistory.Clear();
        _isRecording = false;
        _isPlayback = false;
        _frozen = true;
        _rb.linearVelocity = Vector2.zero;

        var col = GetComponent<Collider2D>();
        if (col != null) col.enabled = false;
    }

    public void Unfreeze()
    {
        if (!_frozen) return;
        _frozen = false;
        _isRecording = true;
        _posHistory.Add(transform.position);
        _rb.linearVelocity = _initialVelocity;

        var col = GetComponent<Collider2D>();
        if (col != null) col.enabled = true;
    }

    public void StartPlayback()
    {
        if (_isPlayback) return;
        _isRecording = false;
        _isPlayback = true;
        _rb.linearVelocity = Vector2.zero;
        _playbackIndex = _posHistory.Count - 1;
    }

    void Update()
    {
        if (_frozen || _isPlayback) return;
        if (!_isRecording) return;

        if (Camera.main != null)
        {
            Vector3 vp = Camera.main.WorldToViewportPoint(transform.position);
            bool hitBorder =
                vp.x < -BorderOutside || vp.x > 1f + BorderOutside ||
                vp.y < -BorderOutside || vp.y > 1f + BorderOutside;

            if (hitBorder)
            {
                _rb.linearVelocity = Vector2.zero;
                _isRecording = false;
                return;
            }
        }

        _recordTimer += Time.deltaTime;
        if (_recordTimer >= RecordInterval)
        {
            _recordTimer = 0f;
            _posHistory.Add(transform.position);
        }
    }

    void FixedUpdate()
    {
        if (!_isPlayback) return;

        if (_playbackIndex < 0)
        {
            _rb.linearVelocity = Vector2.zero;
            _isPlayback = false;
            ObjectPoolManager.Instance.Release(gameObject);
            return;
        }

        Vector3 target = _posHistory[_playbackIndex];
        float dist = Vector3.Distance(transform.position, target);
        if (dist < 0.08f)
        {
            transform.position = target;
            _playbackIndex--;
        }
        else
        {
            Vector2 dir = ((Vector2)target - _rb.position).normalized;
            float playbackSpeed = Mathf.Max(Mathf.Abs(_initialVelocity.magnitude) * 1.5f, 5f);
            _rb.linearVelocity = dir * playbackSpeed;
        }
    }

    private void OnEnable()
    {
        _posHistory?.Clear();
        _isRecording = false;
        _isPlayback = false;
        _frozen = false;
        if (_rb == null) _rb = GetComponent<Rigidbody2D>();
        if (_rb != null) _rb.linearVelocity = Vector2.zero;
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (_frozen || _isPlayback) return;
        if (other.CompareTag("Player"))
        {
            var dmg = other.GetComponent<IDamageable>();
            dmg?.TakeDamage(_damage);
        }
    }
}
