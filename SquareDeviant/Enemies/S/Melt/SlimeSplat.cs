using UnityEngine;
using System.Collections;
using System.Collections.Generic;

[RequireComponent(typeof(Collider2D))]
public class SlimeSplat : MonoBehaviour
{
    private int _damage;
    private float _damageInterval = 0.5f;
    private Dictionary<Collider2D, float> _hitTimes = new Dictionary<Collider2D, float>();

    [SerializeField] private SpriteRenderer _renderer;
    private Collider2D _col;

    public void Initialize(int damage, float holdDuration, float fadeOutDuration, Color color)
    {
        _damage = damage;

        if (_col == null) _col = GetComponent<Collider2D>();
        if (_renderer == null) _renderer = GetComponent<SpriteRenderer>();

        if (_col != null) _col.enabled = true;
        if (_renderer != null)
        {
            // 確実に表示するためアルファを1に設定
            _renderer.color = new Color(color.r, color.g, color.b, 1f);
            _renderer.enabled = true;
        }

        StopAllCoroutines();
        CancelInvoke();
        StartCoroutine(LifecycleRoutine(holdDuration, fadeOutDuration));
    }

    private IEnumerator LifecycleRoutine(float holdDuration, float fadeOutDuration)
    {
        yield return new WaitForSeconds(holdDuration);

        // 見た目と判定を合わせるため、フェードアウト開始と同時に当たり判定を消す
        if (_col != null) _col.enabled = false;
        _hitTimes.Clear();

        if (_renderer != null && fadeOutDuration > 0f)
        {
            Color startColor = _renderer.color;
            float elapsed = 0f;
            while (elapsed < fadeOutDuration)
            {
                elapsed += Time.deltaTime;
                float alpha = Mathf.Lerp(1f, 0f, elapsed / fadeOutDuration);
                _renderer.color = new Color(startColor.r, startColor.g, startColor.b, alpha);
                yield return null;
            }
        }

        ObjectPoolManager.Instance.Release(gameObject);
    }

    private void OnEnable()
    {
        StopAllCoroutines();
        CancelInvoke();
        _hitTimes.Clear();
        if (_col == null) _col = GetComponent<Collider2D>();
        if (_renderer == null) _renderer = GetComponent<SpriteRenderer>();
        if (_col != null) _col.enabled = true;
        if (_renderer != null) _renderer.enabled = false;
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
