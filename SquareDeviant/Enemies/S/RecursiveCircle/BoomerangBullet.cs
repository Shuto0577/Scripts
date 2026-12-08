using UnityEngine;

public class BoomerangBullet : BulletBase
{
    [Header("軌道設定")]
    [SerializeField] private float orbitSpeed = 180f;

    private float _currentAngle;
    private Transform _owner;
    private Vector2 _initialDirection;
    private float _totalAngle;

    public void InitializeBoomerang(Vector2 direction, float speed, int damage, Transform owner)
    {
        base.Initialize(direction, speed, damage);
        _owner = owner;

        _currentAngle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
        _initialDirection = direction.normalized;
        _totalAngle = 0f;

        if (rb != null)
        {
            rb.bodyType = RigidbodyType2D.Dynamic;
            rb.linearVelocity = direction.normalized * speed;
        }
    }


    /*
     * 360度回って戻ってくる挙動:
     * - 円軌道 (Constant Turn)
     * - 速度ベクトルを一定角速度で回転させれば円を描く
     * - 一周すれば元の位置に戻る
     * - 「投げた場所に戻る」＝中心が固定
     * - 「投げた人に戻る」＝中心がOwner
     * - 単純な円軌道:
     *   - 前進しつつ一定率で旋回
     *   - 速度V、旋回率W(rad/s)、半径R = V/W
     *   - 一周にかかる時間T = 2pi / W
     */
    protected void FixedUpdate()
    {
        if (rb == null) return;

        // 円軌道を描くため速度ベクトルを回転させる
        float turnRate = orbitSpeed;
        float angle = turnRate * Time.fixedDeltaTime;

        Vector2 currentVel = rb.linearVelocity;
        if (currentVel == Vector2.zero) currentVel = Vector2.right;

        Vector2 newVel = Quaternion.Euler(0, 0, angle) * currentVel;
        rb.linearVelocity = newVel;

        float rotAngle = Mathf.Atan2(newVel.y, newVel.x) * Mathf.Rad2Deg;
        transform.rotation = Quaternion.Euler(0, 0, rotAngle - 90f);

        // 一周したら消滅させるため回転角で判定
        _totalAngle += Mathf.Abs(angle);
        if (_totalAngle >= 360f)
        {
            ObjectPoolManager.Instance.Release(this.gameObject);
        }
    }
}
