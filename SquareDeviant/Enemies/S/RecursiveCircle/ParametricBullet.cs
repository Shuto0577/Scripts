using UnityEngine;

public class ParametricBullet : BulletBase
{
    public enum CurveType { Cycloid, SineWave, Epicycloid, Hypocycloid, Lemniscate }

    [Header("Curve Settings")]
    public CurveType curveType = CurveType.Cycloid;
    [SerializeField] private float cycloidRadius = 1.0f;

    [Header("Sine Wave Settings")]
    public float sineAmplitude = 2.0f;
    public float sineFrequency = 5.0f;

    private float _t = 0f;
    private float _currentSpeed = 5.0f; // InitializeParametricで渡された速度を保持するため
    private Vector3 _origin;
    private Quaternion _rotation;

    public void InitializeParametric(Vector2 forwardDir, float speed, int damage)
    {
        base.Initialize(forwardDir, speed, damage);

        _origin = transform.position;
        _t = 0f;
        _currentSpeed = speed;

        float angle = Mathf.Atan2(forwardDir.y, forwardDir.x) * Mathf.Rad2Deg;
        _rotation = Quaternion.Euler(0, 0, angle);

        if (rb != null)
        {
            rb.bodyType = RigidbodyType2D.Kinematic;
            // 速度による物理移動はさせないため
            rb.linearVelocity = Vector2.zero;
        }
    }

    private Vector2 GetLocalPosition(float t)
    {
        switch (curveType)
        {
            case CurveType.Cycloid:
                float rCyc = cycloidRadius;
                return new Vector2(rCyc * (t - Mathf.Sin(t)), rCyc * (1 - Mathf.Cos(t)));

            case CurveType.SineWave:
                return new Vector2(t, sineAmplitude * Mathf.Sin(sineFrequency * t));

            case CurveType.Epicycloid:
                // R=3r, 中心からの距離が変動しながら回る
                float rEpi = cycloidRadius * 0.5f;
                return new Vector2(
                    (t * cycloidRadius) + 4f * rEpi * Mathf.Cos(t) - rEpi * Mathf.Cos(4f * t),
                    4f * rEpi * Mathf.Sin(t) - rEpi * Mathf.Sin(4f * t)
                );

            case CurveType.Hypocycloid:
                float rHyp = cycloidRadius * 2f;
                return new Vector2(
                    (t * cycloidRadius) + rHyp * Mathf.Pow(Mathf.Cos(t), 3),
                    rHyp * Mathf.Pow(Mathf.Sin(t), 3)
                );

            case CurveType.Lemniscate:
                float a = cycloidRadius * 3f;
                float den = 1f + Mathf.Sin(t) * Mathf.Sin(t);
                return new Vector2(
                    (t * cycloidRadius) + (a * Mathf.Cos(t)) / den,
                    (a * Mathf.Sin(t) * Mathf.Cos(t)) / den
                );
        }
        return Vector2.zero;
    }

    protected void FixedUpdate()
    {
        if (rb == null) return;

        _t += Time.fixedDeltaTime * _currentSpeed;

        // 向きの計算のため、次の微小時間の位置を使って接線方向を求める
        Vector2 localPos = GetLocalPosition(_t);
        Vector2 nextLocalPos = GetLocalPosition(_t + 0.05f);

        float dx = nextLocalPos.x - localPos.x;
        float dy = nextLocalPos.y - localPos.y;

        Vector3 localPos3D = new Vector3(localPos.x, localPos.y, 0);
        Vector3 worldPos = _origin + _rotation * localPos3D;
        rb.MovePosition(worldPos);

        Vector3 localDir = new Vector3(dx, dy, 0);
        Vector3 worldDir = _rotation * localDir;

        if (worldDir.sqrMagnitude > 0.001f)
        {
            float angle = Mathf.Atan2(worldDir.y, worldDir.x) * Mathf.Rad2Deg;
            transform.rotation = Quaternion.Euler(0, 0, angle - 90f);
        }
    }
}
