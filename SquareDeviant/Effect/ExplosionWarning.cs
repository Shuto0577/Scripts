using UnityEngine;

[RequireComponent(typeof(LineRenderer))]
public class ExplosionWarning : MonoBehaviour
{
    [SerializeField] private LineRenderer _lineRenderer;
    [SerializeField] private Transform _fillCircle;
    [SerializeField] private SpriteRenderer _fillSprite;

    private float _timer;
    private float _duration;
    private float _maxRadius;
    private System.Action _onComplete;
    private bool _isActive;
    private Transform _followTarget;

    private void Awake()
    {
        if (_lineRenderer == null) _lineRenderer = GetComponent<LineRenderer>();
        
        _lineRenderer.useWorldSpace = false;
        _lineRenderer.loop = true;
        // 円を十分な滑らかさで描画しつつ頂点計算の負荷を抑えるための分割数（50分割 + 始点ループ分）
        _lineRenderer.positionCount = 51;
    }

    public void Initialize(float duration, float radius, Transform followTarget = null, System.Action onComplete = null)
    {
        _duration = duration;
        _maxRadius = radius;
        _followTarget = followTarget;
        _onComplete = onComplete;
        _timer = 0f;
        _isActive = true;

        DrawCircle(radius);

        if (_fillCircle != null)
        {
            _fillCircle.localScale = Vector3.zero;
        }
        
        if (_fillSprite != null)
        {
            _fillSprite.color = new Color(1f, 0f, 0f, 0.5f);
        }
    }

    private void Update()
    {
        if (!_isActive) return;

        if (_followTarget != null)
        {
            transform.position = _followTarget.position;
        }

        _timer += Time.deltaTime;

        float progress = Mathf.Clamp01(_timer / _duration);

        if (_fillCircle != null)
        {
            // Transform.localScaleは直径を表すため、半径の2倍をスケール値として適用し、正確な判定サイズと視覚表現を一致させる
            float currentScale = (_maxRadius * 2f) * progress;
            _fillCircle.localScale = Vector3.one * currentScale;
        }

        if (progress >= 1.0f)
        {
            Finish();
        }
    }

    private void Finish()
    {
        _isActive = false;
        _onComplete?.Invoke();
        
        // 頻繁に発生する警告エフェクトによるGC Allocationを防ぐため、Destroyではなくオブジェクトプールへ返却して再利用する
        ObjectPoolManager.Instance.Release(gameObject);
    }

    private void DrawCircle(float radius)
    {
        float angleStep = 360f / (_lineRenderer.positionCount - 1);
        for (int i = 0; i < _lineRenderer.positionCount; i++)
        {
            float checkAngle = i * angleStep * Mathf.Deg2Rad;
            float x = Mathf.Cos(checkAngle) * radius;
            float y = Mathf.Sin(checkAngle) * radius;
            _lineRenderer.SetPosition(i, new Vector3(x, y, 0));
        }
    }
}
