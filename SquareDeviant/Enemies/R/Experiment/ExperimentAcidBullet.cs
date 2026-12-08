using UnityEngine;

public class ExperimentAcidBullet : BulletBase
{
    [SerializeField] private GameObject acidAreaPrefab;

    private Vector2 _targetPos;
    private bool _hasTarget = false;
    private float _speed;
    private bool _exploded = false;

    // ターゲット地点を指定して初期化するため
    public void InitializeWithTarget(int damage, Vector2 targetPos, float speed)
    {
        this.damage = damage;
        _targetPos = targetPos;
        _speed = speed;
        _hasTarget = true;
        _exploded = false;

        Vector2 dir = (_targetPos - (Vector2)transform.position).normalized;

        base.Initialize(dir, speed, damage);

        // 重力や反射は使わないため
        useGravity = false;
        useReflection = false;
        ApplyPhysicsSetting();
    }

    protected override void Update()
    {
        base.Update();

        if (_hasTarget && !_exploded)
        {
            float dist = Vector2.Distance(transform.position, _targetPos);
            // 通り過ぎを防ぐため、1フレームでの移動量より近づいたら到着とみなす
            if (dist <= _speed * Time.deltaTime * 2f)
            {
                Explode();
            }
        }
    }

    // プレイヤーや壁に直接当たった場合も破裂させるため
    protected override void OnTriggerEnter2D(Collider2D other)
    {
        if (_exploded) return;

        if (other.CompareTag("Player") || other.gameObject.layer == LayerMask.NameToLayer("EdgeWall") || other.gameObject.layer == LayerMask.NameToLayer("Default"))
        {
            // BulletBase側のTriggerEnterでダメージが入るため
            base.OnTriggerEnter2D(other);
            Explode();
        }
    }

    private void Explode()
    {
        if (_exploded) return;
        _exploded = true;

        SpawnAcidArea();
        Deactivate();
    }

    private void SpawnAcidArea()
    {
        if (acidAreaPrefab != null)
        {
            Instantiate(acidAreaPrefab, transform.position, Quaternion.identity);
        }
    }

    protected void OnLifeTimeExpired()
    {
        Explode();
    }
}
