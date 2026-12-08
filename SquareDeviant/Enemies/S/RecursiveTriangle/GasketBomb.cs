using UnityEngine;
using Cysharp.Threading.Tasks;

[RequireComponent(typeof(Rigidbody2D))]
public class GasketBomb : MonoBehaviour
{
    [Header("設定")]
    [SerializeField] private SpriteRenderer myRenderer;
    [SerializeField] private float explodeTime = 2.0f;
    [SerializeField] private float splitSpeed = 5.0f;
    [SerializeField] private float childScale = 0.5f;
    [SerializeField] private float childOffset = 0.5f;

    [Header("エフェクトデータ")]
    [SerializeField] private EffectDataSO explosionEffect;
    [SerializeField] private EffectDataSO warningEffect;

    private int _currentOrder;
    private int _damage;
    private GameObject _selfPrefab;
    private Transform _visualRoot;
    private Rigidbody2D _rb;

    private void Awake()
    {
        _rb = GetComponent<Rigidbody2D>();
    }


    public void Initialize(int order, int damage, GameObject prefab, Vector2 velocity)
    {
        _currentOrder = order;
        _damage = damage;
        _selfPrefab = prefab;

        // 生成直後の初速を減速処理の基準とするため、初期化の最初に速度を確定させる
        if (_rb != null)
        {
            _rb.linearVelocity = velocity;
        }

        if (myRenderer != null) myRenderer.enabled = false;

        if (_visualRoot != null) Destroy(_visualRoot.gameObject);
        _visualRoot = new GameObject("VisualRoot").transform;
        _visualRoot.SetParent(transform, false);

        BuildVisualsRecursive(_visualRoot, Vector3.zero, 1.0f, order);

        CountdownSequence().Forget();
    }

    private void BuildVisualsRecursive(Transform parent, Vector3 localPos, float scale, int order)
    {
        if (order == 0)
        {
            GameObject visual = new GameObject("TrianglePart");
            visual.transform.SetParent(parent, false);
            visual.transform.localPosition = localPos;
            visual.transform.localScale = Vector3.one * scale;

            var sr = visual.AddComponent<SpriteRenderer>();
            if (myRenderer != null)
            {
                sr.sprite = myRenderer.sprite;
                sr.color = myRenderer.color;
                sr.sortingOrder = myRenderer.sortingOrder;
            }
            return;
        }

        float nextScale = scale * childScale;

        float r = childOffset * scale / 2.0f;

        Vector3 top = new Vector3(0, r, 0);
        Vector3 rightBottom = Quaternion.Euler(0, 0, -120f) * new Vector3(0, r, 0);
        Vector3 leftBottom = Quaternion.Euler(0, 0, 120f) * new Vector3(0, r, 0);

        BuildVisualsRecursive(parent, localPos + top, nextScale, order - 1);
        BuildVisualsRecursive(parent, localPos + rightBottom, nextScale, order - 1);
        BuildVisualsRecursive(parent, localPos + leftBottom, nextScale, order - 1);
    }

    private async UniTaskVoid CountdownSequence()
    {
        var token = this.GetCancellationTokenOnDestroy();

        float elapsed = 0f;
        Vector2 startVel = _rb != null ? _rb.linearVelocity : Vector2.zero;

        float decelerationDuration = explodeTime * 0.8f;

        float radius = 1.0f * transform.localScale.x;
        EffectManager.Instance.PlayWarning(warningEffect, transform.position, explodeTime, radius, transform);

        while (elapsed < explodeTime)
        {
            elapsed += Time.deltaTime;

            if (_rb != null)
            {
                // 分裂地点に留まらせて爆発範囲を固定するため、徐々に停止させる
                float t = Mathf.Clamp01(elapsed / decelerationDuration);
                _rb.linearVelocity = Vector2.Lerp(startVel, Vector2.zero, t);
            }

            await UniTask.Yield(PlayerLoopTiming.FixedUpdate, token);
        }

        if (_rb != null) _rb.linearVelocity = Vector2.zero;



        ExplodeAndSplit();
    }

    private void OnDisable()
    {
    }

    private void ExplodeAndSplit()
    {
        float radius = 1.0f * transform.localScale.x;
        EffectManager.Instance.PlayEffect(explosionEffect, transform.position, radius);

        Collider2D[] hits = Physics2D.OverlapCircleAll(transform.position, radius);
        foreach (var hit in hits)
        {
            if (hit.CompareTag("Player"))
            {
                hit.GetComponent<IDamageable>()?.TakeDamage(_damage);
            }
        }

        if (_currentOrder > 0)
        {
            SpawnNextGeneration();
        }

        CleanupAndRelease();
    }

    private void CleanupAndRelease()
    {
        // 階層が変わる可能性があるため、Initializeで再構築するのが安全。

        ObjectPoolManager.Instance.Release(gameObject);
    }

    private void SpawnNextGeneration()
    {
        if (_selfPrefab == null) return;

        int nextOrder = _currentOrder - 1;

        float currentScale = transform.localScale.x;
        float r = childOffset * currentScale / 2.0f;

        Vector3[] directions = new Vector3[]
        {
            Vector3.up,
            Quaternion.Euler(0, 0, -120f) * Vector3.up,
            Quaternion.Euler(0, 0, 120f) * Vector3.up
        };

        foreach (var dir in directions)
        {
            Vector3 worldDir = transform.rotation * dir;
            Vector3 spawnPos = transform.position + (worldDir * r);

            GameObject childObj = ObjectPoolManager.Instance.GetObject(_selfPrefab, spawnPos, transform.rotation);
            childObj.transform.localScale = transform.localScale * childScale;

            var childBomb = childObj.GetComponent<GasketBomb>();
            if (childBomb != null)
            {
                Vector2 initialVelocity = worldDir * splitSpeed;

                childBomb.Initialize(nextOrder, _damage, _selfPrefab, initialVelocity);
            }
        }
    }
}
