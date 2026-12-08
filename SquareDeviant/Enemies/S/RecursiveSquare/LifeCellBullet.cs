using UnityEngine;

public class LifeCellBullet : BulletBase
{
    private float _lifeTime;
    private float _timer;

    public void InitializeCell(float lifeTime, int damage)
    {
        // その場に固定するため物理挙動を無効化する
        if (rb != null)
        {
            rb.bodyType = RigidbodyType2D.Kinematic;
            rb.linearVelocity = Vector2.zero;
        }

        this.damage = damage;
        this._lifeTime = lifeTime;
        _timer = 0f;
    }

    public override void Initialize(Vector2 direction, float speed, int damage)
    {
        InitializeCell(0.5f, damage);
    }

    protected override void Update()
    {
        _timer += Time.deltaTime;
        
        if (_lifeTime > 0 && _timer >= _lifeTime)
        {
            Deactivate();
        }
    }
}
