using UnityEngine;
using Cysharp.Threading.Tasks;
using System.Threading;

[RequireComponent(typeof(Rigidbody2D), typeof(BoxCollider2D), typeof(SpriteRenderer))]
public class BuilderPlank : MonoBehaviour
{
    [Header("ランダムサイズ設定")]
    [SerializeField] private Vector2 minSize = new Vector2(0.8f, 2.0f);
    [SerializeField] private Vector2 maxSize = new Vector2(1.2f, 4.0f);

    [Header("落下・物理設定")]
    [SerializeField] private float fallGravityScale = 1.0f;
    [SerializeField] private float swingForce = 15f;

    [Header("振り子設定")]
    [SerializeField] private float pendulumDuration = 1.5f;

    [Header("放射設定")]
    [SerializeField] private float launchSpeed = 15f;
    [SerializeField] private int contactDamage = 20;

    [Header("自動釘打ち設定")]
    [Tooltip("自動的に釘が打たれる確率（0.0〜1.0）")]
    [SerializeField, Range(0f, 1f)] private float autoNailProbability = 0.5f;
    [Tooltip("落下開始から釘が打たれるまでの最小時間（秒）")]
    [SerializeField] private float autoNailDelayMin = 0.5f;
    [Tooltip("落下開始から釘が打たれるまでの最大時間（秒）")]
    [SerializeField] private float autoNailDelayMax = 1.5f;

    [Header("釘ビジュアル")]
    [SerializeField] private GameObject nailVisual;

    [Header("エフェクト")]
    [SerializeField] private EffectDataSO nailHitEffect;
    [SerializeField] private EffectDataSO plankHitEffect;

    private Rigidbody2D _rb;
    private SpriteRenderer _spriteRenderer;
    private BoxCollider2D _boxCollider;

    private bool _isNailed = false;
    private bool _isLaunched = false;
    private Transform _player;
    private CancellationTokenSource _cts;

    public bool IsNailedOrLaunched()
    {
        return _isNailed || _isLaunched;
    }

    private void Awake()
    {
        _rb = GetComponent<Rigidbody2D>();
        _spriteRenderer = GetComponent<SpriteRenderer>();
        _boxCollider = GetComponent<BoxCollider2D>();

        _rb.bodyType = RigidbodyType2D.Dynamic;
    }

    private void OnEnable()
    {
        _isNailed = false;
        _isLaunched = false;

        // 常にすり抜けるようにし、画面端の壁（EdgeWall等）に引っかからないようにする
        if (_boxCollider != null) _boxCollider.isTrigger = true;

        _cts?.Cancel();
        _cts?.Dispose();
        _cts = new CancellationTokenSource();

        if (nailVisual != null) nailVisual.SetActive(false);

        var playerObj = GameObject.FindGameObjectWithTag("Player");
        if (playerObj != null) _player = playerObj.transform;

        float width = Random.Range(minSize.x, maxSize.x);
        float height = Random.Range(minSize.y, maxSize.y);
        _spriteRenderer.size = new Vector2(width, height);
        _boxCollider.size = new Vector2(width, height);

        if (nailVisual != null)
        {
            nailVisual.transform.localPosition = new Vector3(0, height / 2f, -0.1f);
        }

        var hinge = GetComponent<HingeJoint2D>();
        if (hinge != null) Destroy(hinge);

        _rb.gravityScale = fallGravityScale;
        _rb.linearVelocity = Vector2.zero;
        _rb.angularVelocity = 0f;
        transform.rotation = Quaternion.identity;

        AutoNailRoutine(_cts.Token).Forget();
    }

    private async UniTaskVoid AutoNailRoutine(CancellationToken token)
    {
        if (Random.value > autoNailProbability) return;

        float delay = Random.Range(autoNailDelayMin, autoNailDelayMax);
        await UniTask.Delay(System.TimeSpan.FromSeconds(delay), cancellationToken: token);

        if (token.IsCancellationRequested) return;

        if (gameObject.activeInHierarchy && !_isNailed && !_isLaunched)
        {
            OnNailed();
        }
    }

    private void OnDisable()
    {
        _cts?.Cancel();
        _cts?.Dispose();
        _cts = null;
    }

    private void Update()
    {
        if (_isNailed || _isLaunched) return;

        Camera cam = Camera.main;
        if (cam != null)
        {
            float minY = cam.ViewportToWorldPoint(new Vector3(0, 0, cam.nearClipPlane)).y;
            if (transform.position.y < minY - 3f)
            {
                ObjectPoolManager.Instance.Release(gameObject);
            }
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        HandleCollision(other.gameObject);
    }

    private void OnCollisionEnter2D(Collision2D collision)
    {
        HandleCollision(collision.gameObject);
    }

    private void HandleCollision(GameObject otherObj)
    {
        if (otherObj.CompareTag("Destroy"))
        {
            ObjectPoolManager.Instance.Release(gameObject);
            return;
        }

        if (otherObj.CompareTag("Player"))
        {
            var damageable = otherObj.GetComponent<IDamageable>();
            if (damageable != null) damageable.TakeDamage(Mathf.RoundToInt(contactDamage * (DifficultyManager.Instance != null ? DifficultyManager.Instance.GetEnemyDamageMultiplier() : 1f)));
            if (plankHitEffect != null)
            {
                EffectManager.Instance.PlayEffect(plankHitEffect, otherObj.transform.position);
            }
            // 貫通させるため Release(gameObject) は呼ばない
        }
    }

    public void OnNailed()
    {
        if (_isNailed || _isLaunched) return;
        if (_cts == null || _cts.IsCancellationRequested) return;

        _isNailed = true;

        _rb.linearVelocity = Vector2.zero;
        _rb.angularVelocity = 0f;

        if (nailVisual != null) nailVisual.SetActive(true);

        if (nailHitEffect != null)
            EffectManager.Instance.PlayEffect(nailHitEffect, transform.position + Vector3.up * (_spriteRenderer.size.y / 2f), 1f);

        var hinge = gameObject.AddComponent<HingeJoint2D>();
        hinge.autoConfigureConnectedAnchor = false;
        hinge.anchor = new Vector2(0, _spriteRenderer.size.y / 2f);
        hinge.connectedAnchor = transform.TransformPoint(hinge.anchor);

        float pushDir = Random.value > 0.5f ? 1f : -1f;
        Vector2 pushPos = transform.TransformPoint(new Vector2(0, -_spriteRenderer.size.y / 2f));
        _rb.AddForceAtPosition(Vector2.right * (swingForce * pushDir), pushPos, ForceMode2D.Impulse);

        PendulumWaitAndLaunch(_cts.Token).Forget();
    }

    private async UniTaskVoid PendulumWaitAndLaunch(CancellationToken token)
    {
        await UniTask.Delay(System.TimeSpan.FromSeconds(pendulumDuration), cancellationToken: token);

        if (token.IsCancellationRequested) return;

        LaunchTowardsPlayer(token).Forget();
    }

    private async UniTaskVoid LaunchTowardsPlayer(CancellationToken token)
    {
        _isLaunched = true;

        float currentAngularVelocity = _rb.angularVelocity;

        var hinge = GetComponent<HingeJoint2D>();
        if (hinge != null)
        {
            hinge.enabled = false;
            Destroy(hinge);
        }

        await UniTask.Yield(PlayerLoopTiming.FixedUpdate, token);
        if (token.IsCancellationRequested) return;

        Vector2 launchDir = Vector2.down;
        if (_player != null)
        {
            launchDir = ((Vector2)_player.position - (Vector2)transform.position).normalized;
        }


        float spinForce = currentAngularVelocity * 1.5f;

        if (Mathf.Abs(spinForce) < 100f)
        {
            spinForce = (launchDir.x > 0 ? -200f : 200f);
        }

        _rb.angularVelocity = spinForce;
        _rb.linearVelocity = launchDir * launchSpeed;

        float timeout = 8f;
        float timer = 0f;
        while (timer < timeout && !token.IsCancellationRequested)
        {
            timer += Time.deltaTime;
            await UniTask.Yield(PlayerLoopTiming.Update, token);

            Camera cam = Camera.main;
            if (cam != null)
            {
                float minY = cam.ViewportToWorldPoint(new Vector3(0, 0, cam.nearClipPlane)).y;
                float maxY = cam.ViewportToWorldPoint(new Vector3(0, 1, cam.nearClipPlane)).y;
                float minX = cam.ViewportToWorldPoint(new Vector3(0, 0, cam.nearClipPlane)).x;
                float maxX = cam.ViewportToWorldPoint(new Vector3(1, 0, cam.nearClipPlane)).x;

                Vector3 p = transform.position;
                if (p.y < minY - 3f || p.y > maxY + 3f || p.x < minX - 3f || p.x > maxX + 3f)
                {
                    break;
                }
            }
        }

        if (!token.IsCancellationRequested && gameObject.activeInHierarchy)
        {
            ObjectPoolManager.Instance.Release(gameObject);
        }
    }
}
