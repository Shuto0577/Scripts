using UnityEngine;
using System.Collections.Generic;


public class ClockHand : MonoBehaviour
{
    public enum HandType { Hour, Minute, Second }

    [SerializeField] private LineRenderer _lineRenderer;
    [SerializeField] private PolygonCollider2D _polygonCollider;

    void Awake()
    {
        if (_lineRenderer == null)
            _lineRenderer = GetComponent<LineRenderer>() ?? gameObject.AddComponent<LineRenderer>();
        if (_polygonCollider == null)
            _polygonCollider = GetComponent<PolygonCollider2D>() ?? gameObject.AddComponent<PolygonCollider2D>();
    }

    private HandType _type;
    private float _angularSpeed;
    private float _currentAngle;
    private float _length;
    private int _damage;
    private bool _isReversed = false;

    private readonly List<Transform> _secondBullets = new List<Transform>();
    private float _secondBulletSpacing = 0.25f;
    private int _secondBulletCount = 12;

    public bool IsFrozen { get; private set; } = false;

    public void Initialize(HandType type, float startAngle, float angularSpeed,
        float length, int damage, float bulletSpacing = 0.25f, int bulletCount = 12)
    {
        _type = type;
        _currentAngle = startAngle;
        _angularSpeed = angularSpeed;
        _length = length;
        _damage = damage;
        _secondBulletSpacing = bulletSpacing;
        _secondBulletCount = bulletCount;
        _isReversed = false;
        IsFrozen = false;

        if (_type == HandType.Second)
        {
            if (_lineRenderer != null) _lineRenderer.enabled = false;
            if (_polygonCollider != null) _polygonCollider.enabled = false;
        }
        else
        {
            SetupLine();
            SetupCollider();
        }
    }

    private void SetupLine()
    {
        if (_lineRenderer == null) return;
        _lineRenderer.enabled = true;
        _lineRenderer.positionCount = 2;
        _lineRenderer.startWidth = _type == HandType.Hour ? 0.25f : 0.15f;
        _lineRenderer.endWidth = 0.05f;
        _lineRenderer.material = new Material(Shader.Find("Sprites/Default"));
        _lineRenderer.startColor = Color.white;
        _lineRenderer.endColor = Color.white;
        UpdateLinePositions();
    }

    private void SetupCollider()
    {
        if (_polygonCollider == null) return;
        _polygonCollider.isTrigger = true;
        UpdateColliderShape();
    }

    public void RegisterSecondBullet(Transform t) => _secondBullets.Add(t);

    public void Reverse()
    {
        _isReversed = !_isReversed;
        _angularSpeed = -_angularSpeed;
    }

    public void Freeze() => IsFrozen = true;
    public void Unfreeze() => IsFrozen = false;

    void Update()
    {
        if (IsFrozen) return;

        _currentAngle += _angularSpeed * Time.deltaTime;

        if (_type == HandType.Second)
            UpdateSecondBullets();
        else
        {
            UpdateLinePositions();
            UpdateColliderShape();
        }
    }

    private Vector3 GetTipLocal()
    {
        float rad = _currentAngle * Mathf.Deg2Rad;
        return new Vector3(Mathf.Cos(rad), Mathf.Sin(rad), 0f) * _length;
    }

    private void UpdateLinePositions()
    {
        if (_lineRenderer == null) return;
        _lineRenderer.SetPosition(0, transform.position);
        _lineRenderer.SetPosition(1, transform.position + GetTipLocal());
    }

    private void UpdateColliderShape()
    {
        if (_polygonCollider == null) return;
        Vector3 tip = GetTipLocal();
        float halfW = (_type == HandType.Hour ? 0.15f : 0.09f);
        float rad = _currentAngle * Mathf.Deg2Rad;
        Vector2 perp = new Vector2(-Mathf.Sin(rad), Mathf.Cos(rad)) * halfW;
        Vector2 tipV2 = (Vector2)tip;

        _polygonCollider.SetPath(0, new Vector2[]
        {
            -perp, perp, tipV2 + perp * 0.3f, tipV2 - perp * 0.3f
        });
    }

    private void UpdateSecondBullets()
    {
        float rad = _currentAngle * Mathf.Deg2Rad;
        Vector2 dir = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad));
        Vector3 origin = transform.position;

        for (int i = 0; i < _secondBullets.Count; i++)
        {
            if (_secondBullets[i] == null) continue;
            float gapOffset = i < _secondBullets.Count / 3 ? _secondBulletSpacing * 0.5f : 0f;
            float dist = (i + 1) * (_secondBulletSpacing + (i % 3 == 0 ? gapOffset : 0f));
            _secondBullets[i].position = origin + (Vector3)(dir * dist);
        }
    }

    private void OnTriggerStay2D(Collider2D other)
    {
        if (!other.CompareTag("Player")) return;
        other.GetComponent<IDamageable>()?.TakeDamage(_damage);
    }

    private void OnDisable()
    {
        _secondBullets.Clear();
    }
}
