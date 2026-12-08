using UnityEngine;

[RequireComponent(typeof(LineRenderer))]
public class BeamWarning : MonoBehaviour
{
    [SerializeField] private LineRenderer _outlineRenderer;
    [Tooltip("発生までの時間経過を示す内部インジケータ")]
    [SerializeField] private Transform _fillQuad;
    [SerializeField] private SpriteRenderer _fillSprite;

    private float _timer;
    private float _duration;
    private float _maxWidth;
    private float _length;
    private bool _isActive;
    private Transform _followTarget;

    // 攻撃主体が移動・回転した際に、予測線と実際の照射位置がずれるのを防ぐための相対座標キャッシュ
    private Vector3 _startLocalOffset;
    private Vector3 _endLocalOffset;

    private void Awake()
    {
        if (_outlineRenderer == null) _outlineRenderer = GetComponent<LineRenderer>();

        _outlineRenderer.useWorldSpace = true;
        _outlineRenderer.loop = true;
        _outlineRenderer.positionCount = 4;
    }

    /// <summary>
    /// 予測線と実際の照射位置の乖離を防ぐため、始点と終点の相対位置関係を初期化時にキャッシュする。
    /// </summary>
    public void Initialize(Vector2 startPos, Vector2 endPos, float duration, float width, Transform followTarget = null)
    {
        _duration = duration;
        _maxWidth = width;
        _timer = 0f;
        _isActive = true;
        _followTarget = followTarget;

        if (_followTarget != null)
        {
            _startLocalOffset = _followTarget.InverseTransformPoint(startPos);
            _endLocalOffset = _followTarget.InverseTransformPoint(endPos);
        }

        UpdatePositions(startPos, endPos);

        if (_fillQuad != null)
        {
            _fillQuad.localScale = new Vector3(_length, 0f, 1f);
        }

        if (_fillSprite != null)
        {
            _fillSprite.color = new Color(1f, 0f, 0f, 0.5f);
        }
    }

    public void UpdatePositions(Vector2 startPos, Vector2 endPos)
    {
        Vector2 dir = (endPos - startPos);
        _length = dir.magnitude;

        // 始点と終点が同一座標にある場合、法線ベクトル計算でのゼロ除算やNaN伝播を防ぐため早期リターン
        if (_length <= 0.0001f) return;

        Vector2 normalizedDir = dir.normalized;
        Vector2 right = new Vector2(normalizedDir.y, -normalizedDir.x);

        Vector2 halfWidth = right * (_maxWidth * 0.5f);
        _outlineRenderer.SetPosition(0, startPos + halfWidth);
        _outlineRenderer.SetPosition(1, endPos + halfWidth);
        _outlineRenderer.SetPosition(2, endPos - halfWidth);
        _outlineRenderer.SetPosition(3, startPos - halfWidth);

        if (_fillQuad != null)
        {
            Vector2 center = (startPos + endPos) * 0.5f;
            _fillQuad.position = center;
            float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
            _fillQuad.rotation = Quaternion.Euler(0f, 0f, angle);
        }
    }

    private void Update()
    {
        if (!_isActive) return;

        if (_followTarget != null)
        {
            Vector2 currentStart = _followTarget.TransformPoint(_startLocalOffset);
            Vector2 currentEnd = _followTarget.TransformPoint(_endLocalOffset);
            UpdatePositions(currentStart, currentEnd);
        }

        _timer += Time.deltaTime;
        float progress = Mathf.Clamp01(_timer / _duration);

        if (_fillQuad != null)
        {
            float currentWidth = _maxWidth * progress;
            _fillQuad.localScale = new Vector3(_length, currentWidth, 1f);
        }

        if (progress >= 1.0f)
        {
            Finish();
        }
    }

    private void Finish()
    {
        _isActive = false;
        ObjectPoolManager.Instance.Release(gameObject);
    }
}
