using UnityEngine;
using System.Collections.Generic;


[RequireComponent(typeof(Collider2D))]
public class SpeedZone : MonoBehaviour
{
    [SerializeField] private SpriteRenderer _renderer;

    private float _speedMultiplier;
    private bool _isAccelerator;

    private CharacterStatus _playerStatus;
    private readonly Dictionary<Rigidbody2D, Vector2> _affectedBodies = new Dictionary<Rigidbody2D, Vector2>();

    private static readonly Color AcceleColor = new Color(0.2f, 0.6f, 1.0f, 0.4f);
    private static readonly Color DecelColor = new Color(1.0f, 0.3f, 0.2f, 0.4f);

    public void Initialize(float speedMultiplier, bool isAccelerator)
    {
        _speedMultiplier = speedMultiplier;
        _isAccelerator = isAccelerator;

        if (_renderer == null) _renderer = GetComponent<SpriteRenderer>();
        if (_renderer != null)
            _renderer.color = isAccelerator ? AcceleColor : DecelColor;

        _affectedBodies.Clear();
    }

    private void OnEnable()
    {
        _affectedBodies.Clear();
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (other.CompareTag("Player"))
        {
            if (_playerStatus == null)
                _playerStatus = other.GetComponent<CharacterStatus>();
            if (_playerStatus != null)
                _playerStatus.ApplySpeedModifier(_speedMultiplier, 9999f);
            return;
        }

        var rb = other.GetComponent<Rigidbody2D>();
        if (rb != null && !_affectedBodies.ContainsKey(rb))
        {
            _affectedBodies[rb] = rb.linearVelocity;
            rb.linearVelocity = rb.linearVelocity * _speedMultiplier;
        }
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        if (other.CompareTag("Player"))
        {
            if (_playerStatus != null)
                _playerStatus.ApplySpeedModifier(1.0f, 0.01f);
            return;
        }

        var rb = other.GetComponent<Rigidbody2D>();
        if (rb != null && _affectedBodies.TryGetValue(rb, out var originalVel))
        {
            // スピードゾーンを抜けた後も進行方向を維持するため、元の速度ベクトルではなく、現在の向きに対して元の速さを適用する
            if (rb.linearVelocity.sqrMagnitude > 0.01f)
                rb.linearVelocity = rb.linearVelocity.normalized * originalVel.magnitude;
            _affectedBodies.Remove(rb);
        }
    }
}
