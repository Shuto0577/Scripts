using UnityEngine;
using Cysharp.Threading.Tasks;


public class LightRingBullet : BulletBase
{
    public enum ExpandMode
    {
        Expand,
        RotateExpand,
        Bulge
    }

    [Header("光リング弾設定")]
    public ExpandMode mode = ExpandMode.Expand;
    public float expandSpeed = 4.0f;
    public float rotateSpeed = 120.0f;
    public float bulgeFactor = 1.5f;

    private Vector2 _center;
    private Vector2 _localPos;
    private float _halfSize;
    private float _time;
    private float _currentAngle;

    private Rigidbody2D _rb;
    private SpriteRenderer _sr;
    private bool _expanding = false;

    protected override void Awake()
    {
        base.Awake();
        _rb = GetComponent<Rigidbody2D>();
        _sr = GetComponent<SpriteRenderer>();
    }

    public void SetupRing(ExpandMode expandMode, Vector2 center, Vector2 localPos, float halfSize, float speed)
    {
        mode = expandMode;
        _center = center;
        _localPos = localPos;
        _halfSize = halfSize;
        expandSpeed = speed;
        _time = 0f;
        _currentAngle = 0f;
        _expanding = false;

        // 角の弾と辺の弾で速度が変わるのを防ぎ、円形にするための方向。
        Vector2 _initDir = localPos.normalized;

        if (_sr != null)
        {
            var c = _sr.color;
            c.a = 0f;
            _sr.color = c;
        }
    }

    protected override void OnEnable()
    {
        _currentAngle = 0f;
        _time = 0f;
        _expanding = false;
        if (_rb != null)
            _rb.linearVelocity = Vector2.zero;
    }

    public async UniTask FadeInThenExpand(float fadeDuration, System.Threading.CancellationToken token)
    {
        float elapsed = 0f;
        while (elapsed < fadeDuration)
        {
            if (this == null || !gameObject.activeInHierarchy) return;
            elapsed += Time.deltaTime;
            if (_sr != null)
            {
                var c = _sr.color;
                c.a = Mathf.Clamp01(elapsed / fadeDuration);
                _sr.color = c;
            }
            await UniTask.Yield(PlayerLoopTiming.Update, token);
        }
        if (_sr != null)
        {
            var c = _sr.color;
            c.a = 1f;
            _sr.color = c;
        }
        _expanding = true;
    }

    private void FixedUpdate()
    {
        if (!_expanding) return;

        _time += Time.fixedDeltaTime;

        if (mode == ExpandMode.Bulge)
        {
            float bulge = Mathf.Lerp(1f, bulgeFactor, Mathf.Clamp01(_time * 0.5f));
            _rb.linearVelocity = _localPos.normalized * expandSpeed * bulge;
        }
        else
        {
            // 正方形の形を維持するため、中心からの距離（スケール）を比例計算する。
            // 辺の広がる速度を一定に保つためスケール比を計算。
            float scale = 1f + (expandSpeed * _time) / _halfSize;
            Vector2 scaledLocal = _localPos * scale;

            if (mode == ExpandMode.RotateExpand)
            {
                _currentAngle += rotateSpeed * Time.fixedDeltaTime;
                scaledLocal = (Vector2)(Quaternion.Euler(0, 0, _currentAngle) * (Vector3)scaledLocal);
            }

            Vector2 newPos = _center + scaledLocal;

            // 位置を直接更新し、Trail等のために速度ベクトルも設定
            _rb.MovePosition(newPos);
            _rb.linearVelocity = (newPos - _rb.position) / Time.fixedDeltaTime;
        }
    }
}
