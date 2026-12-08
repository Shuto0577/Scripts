using UnityEngine;

[RequireComponent(typeof(Rigidbody2D))]
public class BubbleMover : MonoBehaviour
{
    [Header("揺らぎ設定")]
    [SerializeField] private float frequency = 5.0f;
    [SerializeField] private float amplitude = 10.0f;
    [SerializeField] private float minSize = 0.5f;
    [SerializeField] private float maxSize = 1.5f;

    private Rigidbody2D _rb;
    private float _timer;
    private float _seed;
    private float _initialSpeed;
    private bool _initialized = false;

    void Awake()
    {
        _rb = GetComponent<Rigidbody2D>();
    }

    void OnEnable()
    {
        _timer = Random.Range(0f, 100f);
        _seed = Random.Range(0f, 100f);

        if (_rb != null)
        {
            _rb.bodyType = RigidbodyType2D.Dynamic;
        }

        _initialized = false;
        SetSizeRoutine().Forget();
    }

    private async Cysharp.Threading.Tasks.UniTaskVoid SetSizeRoutine()
    {
        // ObjectPoolManagerが初回生成時に直後にlocalScaleをリセットする仕様を回避するため、
        // 少しだけ待機（1フレーム）してからサイズを適用する
        await Cysharp.Threading.Tasks.UniTask.Yield();
        if (this != null)
        {
            transform.localScale = Vector3.one * Random.Range(minSize, maxSize);
        }
    }

    void OnDisable()
    {
        transform.localScale = Vector3.one;
    }

    void FixedUpdate()
    {
        if (_rb == null) return;

        if (_rb.bodyType != RigidbodyType2D.Dynamic)
        {
            _rb.bodyType = RigidbodyType2D.Dynamic;
        }

        // 初速を保存（減速防止のため）
        if (!_initialized && _rb.linearVelocity.sqrMagnitude > 0.01f)
        {
            _initialSpeed = _rb.linearVelocity.magnitude;
            _initialized = true;
        }

        if (!_initialized) return;

        _timer += Time.fixedDeltaTime;

        Vector2 velocity = _rb.linearVelocity;
        if (velocity.sqrMagnitude < 0.001f) return;

        Vector2 dir = velocity.normalized;

        Vector2 right = new Vector2(dir.y, -dir.x);

        float noise = Mathf.PerlinNoise(_timer * frequency, _seed) * 2f - 1f;
        float forceMagnitude = noise * amplitude;

        _rb.AddForce(right * forceMagnitude, ForceMode2D.Force);

        if (_rb.linearVelocity.sqrMagnitude > 0.1f)
        {
            _rb.linearVelocity = _rb.linearVelocity.normalized * _initialSpeed;
        }
    }
}
