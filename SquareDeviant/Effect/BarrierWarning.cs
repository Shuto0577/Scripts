using UnityEngine;
using System;

/// <summary>
/// 防御領域の視認性を確保するため、最終サイズを示す外枠と、発生までの時間経過を示す内部のスケールアニメーションを分離して描画する。
/// </summary>
[RequireComponent(typeof(LineRenderer))]
public class BarrierWarning : MonoBehaviour
{
    [SerializeField] private LineRenderer _outlineRenderer;
    [SerializeField] private SpriteRenderer _fillSprite;

    private float _timer;
    private float _duration;
    private float _targetWidth;
    private float _targetHeight;
    private float _angle;
    private Transform _target;
    private bool _isActive;

    private void Awake()
    {
        if (_outlineRenderer == null) _outlineRenderer = GetComponent<LineRenderer>();
        _outlineRenderer.useWorldSpace = false;
        _outlineRenderer.loop = true;
        _outlineRenderer.positionCount = 4;
    }

    /// <summary>
    /// 予測領域と実際の判定領域の乖離を防ぐため、ワールドスケールを加味した実サイズを受け取る。
    /// </summary>
    public void Initialize(float duration, float width, float height, float angleDeg, Transform target = null)
    {
        _duration = duration;
        // スケール0による行列計算の破綻および不可視化を防止するための最小値保証
        _targetWidth = Mathf.Max(width, 0.1f);
        _targetHeight = Mathf.Max(height, 0.1f);
        _angle = angleDeg;
        _target = target;
        _timer = 0f;
        _isActive = true;

        if (_fillSprite != null)
        {
            _fillSprite.transform.localScale = Vector3.zero;
        }

        // プレイヤーが最終的な被弾領域を即座に認識できるよう、外枠は初期状態から最大サイズで固定する
        DrawStaticRect();
    }

    /// <summary>
    /// 既存の円形ベースの警告システムからの移行措置として、旧来のradius指定を正方形として解釈する。
    /// </summary>
    public void Initialize(float duration, float radius, Transform target = null)
    {
        Initialize(duration, radius * 2f, radius * 2f, 0f, target);
    }

    private void DrawStaticRect()
    {
        transform.rotation = Quaternion.Euler(0f, 0f, _angle);

        float w = _targetWidth;
        float h = _targetHeight;

        _outlineRenderer.SetPosition(0, new Vector3(-w * 0.5f, h * 0.5f, 0f));
        _outlineRenderer.SetPosition(1, new Vector3(w * 0.5f, h * 0.5f, 0f));
        _outlineRenderer.SetPosition(2, new Vector3(w * 0.5f, -h * 0.5f, 0f));
        _outlineRenderer.SetPosition(3, new Vector3(-w * 0.5f, -h * 0.5f, 0f));
    }

    private void Update()
    {
        if (!_isActive) return;

        if (_target != null)
        {
            transform.position = _target.position;
        }

        _timer += Time.deltaTime;
        float progress = Mathf.Clamp01(_timer / _duration);

        if (_fillSprite != null)
        {
            float w = _targetWidth * progress;
            float h = _targetHeight * progress;
            _fillSprite.transform.localScale = new Vector3(w, h, 1f);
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