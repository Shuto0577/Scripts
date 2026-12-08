using UnityEngine;
using Cysharp.Threading.Tasks;


[RequireComponent(typeof(Rigidbody2D))]
public class SlimeProjectile : MonoBehaviour
{
    private int _damage;
    private float _splatHoldDuration;
    private float _splatFadeOutDuration;
    private Color _color;
    private GameObject _splatPrefab;


    public void Initialize(Vector2 velocity, int damage, float splatHoldDuration, float splatFadeOutDuration, Color color, GameObject splatPrefab)
    {
        _damage = damage;
        _splatHoldDuration = splatHoldDuration;
        _splatFadeOutDuration = splatFadeOutDuration;
        _color = color;
        _splatPrefab = splatPrefab;

        var rb = GetComponent<Rigidbody2D>();
        if (rb != null) rb.linearVelocity = velocity;

        var renderer = GetComponent<SpriteRenderer>();
        if (renderer != null) renderer.color = color;

        foreach (var tr in GetComponentsInChildren<TrailRenderer>(true))
        {
            tr.startColor = color;
            tr.endColor = new Color(color.r, color.g, color.b, 0f);
        }

        float flyTime = Random.Range(0.5f, 1.5f);
        ExplodeSequence(flyTime).Forget();
    }

    private async UniTaskVoid ExplodeSequence(float flyTime)
    {
        var token = this.GetCancellationTokenOnDestroy();
        await UniTask.Delay(System.TimeSpan.FromSeconds(flyTime), cancellationToken: token);

        if (_splatPrefab != null)
        {
            var go = ObjectPoolManager.Instance.GetObject(_splatPrefab, transform.position, Quaternion.identity);
            var splat = go.GetComponent<SlimeSplat>();
            if (splat != null)
            {
                splat.Initialize(_damage, _splatHoldDuration, _splatFadeOutDuration, _color);
            }
        }

        ObjectPoolManager.Instance.Release(gameObject);
    }
}
