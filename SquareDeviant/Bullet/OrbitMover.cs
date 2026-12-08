using UnityEngine;

public class OrbitMover : MonoBehaviour
{
    private Vector3 _center;
    private float _angle;
    private float _radius;
    private float _expandSpeed;
    private float _rotateSpeed;
    private Rigidbody2D _rb;
    private bool _initialized = false;

    public void Initialize(Vector3 center, float initialAngle, float initialRadius, float expandSpeed, float rotateSpeed)
    {
        _center = center;
        _angle = initialAngle;
        _radius = initialRadius;
        _expandSpeed = expandSpeed;
        _rotateSpeed = rotateSpeed;
        _rb = GetComponent<Rigidbody2D>();
        _initialized = true;
        enabled = true;
    }

    void FixedUpdate()
    {
        if (!_initialized) return;

        float dt = Time.fixedDeltaTime;
        _radius += _expandSpeed * dt;
        _angle += _rotateSpeed * dt;

        Vector3 offset = Quaternion.Euler(0, 0, _angle) * Vector3.up * _radius;
        Vector3 targetPos = _center + offset;

        if (_rb != null)
        {
            _rb.MovePosition(targetPos);
            _rb.linearVelocity = Vector2.zero; // ジッター（カクつき）防止のため、MovePositionによる手動座標更新を採用し、物理エンジン側の速度計算を無効化する。
            _rb.SetRotation(_angle);
        }
        else
        {
            transform.position = targetPos;
            transform.rotation = Quaternion.Euler(0, 0, _angle);
        }
    }

    void OnDisable()
    {
        // オブジェクトプールからの再利用時における誤作動を防ぐため、Initializeが呼ばれるまで意図しない更新処理を停止させる。
        _initialized = false;
    }
}
