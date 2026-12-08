using System.Collections.Generic;
using UnityEngine;
using Cysharp.Threading.Tasks;

[RequireComponent(typeof(Collider2D))]
public class BuilderDamageArea : MonoBehaviour
{
    [Header("ダメージ設定")]
    public float duration = 4f;
    public float damageInterval = 0.5f;
    public int damageAmount = 5;

    [SerializeField] private EffectDataSO hitEffect;

    [Header("フェードアウト設定")]
    [SerializeField] private float fadeStartRatio = 0.5f;

    private Dictionary<IDamageable, float> _damageTimers = new Dictionary<IDamageable, float>();
    private Collider2D _collider;
    private SpriteRenderer _sprite;
    private Color _originalColor;
    private float _elapsedTime;
    private bool _isActive;
    private bool _isFadeOut;

    private void Awake()
    {
        _collider = GetComponent<Collider2D>();
        _collider.isTrigger = true;
        _sprite = GetComponent<SpriteRenderer>();
        if (_sprite == null) _sprite = GetComponentInChildren<SpriteRenderer>();

        if (_sprite != null) _originalColor = _sprite.color;
    }

    private void OnEnable()
    {
        _isActive = true;
        _isFadeOut = false;
        _elapsedTime = 0f;
        _damageTimers.Clear();

        if (_sprite != null) _sprite.color = _originalColor;

        // 見た目を不規則にするため、ランダムな角度とスケールを適用
        transform.rotation = Quaternion.Euler(0, 0, Random.Range(0f, 360f));

        float randomScale = Random.Range(0.1f, 0.05f);
        transform.localScale = new Vector3(randomScale, randomScale, 1f);
    }

    private void Update()
    {
        if (!_isActive) return;

        _elapsedTime += Time.deltaTime;

        if (_sprite != null)
        {
            float fadeStart = duration * fadeStartRatio;
            if (_elapsedTime >= fadeStart)
            {
                _isFadeOut = true;
                float fadeProgress = (_elapsedTime - fadeStart) / (duration - fadeStart);
                float alpha = Mathf.Lerp(_originalColor.a, 0f, fadeProgress);
                Color c = _sprite.color;
                c.a = alpha;
                _sprite.color = c;
            }
        }

        if (_elapsedTime >= duration)
        {
            _isActive = false;
            ObjectPoolManager.Instance.Release(gameObject);
        }
    }

    private void OnTriggerStay2D(Collider2D other)
    {
        if (!_isActive || _isFadeOut) return;

        var damageable = other.GetComponent<IDamageable>();
        if (damageable != null && other.CompareTag("Player"))
        {
            if (!_damageTimers.ContainsKey(damageable))
                _damageTimers[damageable] = 0f;

            _damageTimers[damageable] -= Time.deltaTime;
            if (_damageTimers[damageable] <= 0f)
            {
                damageable.TakeDamage(Mathf.RoundToInt(damageAmount * (DifficultyManager.Instance != null ? DifficultyManager.Instance.GetEnemyDamageMultiplier() : 1f)));
                _damageTimers[damageable] = damageInterval;
                if (hitEffect != null)
                {
                    EffectManager.Instance.PlayEffect(hitEffect, other.transform.position);
                }
            }
        }
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        var damageable = other.GetComponent<IDamageable>();
        if (damageable != null && _damageTimers.ContainsKey(damageable))
            _damageTimers.Remove(damageable);
    }
}
