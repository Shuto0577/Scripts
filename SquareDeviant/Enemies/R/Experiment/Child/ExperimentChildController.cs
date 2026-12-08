using UnityEngine;
using Cysharp.Threading.Tasks;

public class ExperimentChildController : S_EnemyBaseController
{
    [Header("ExperimentChild 設定")]
    public float lifetimeDuration = 3.0f;
    public float warningDuration = 1.0f;
    public float explosionRadius = 3.0f;
    public int explosionDamage = 30;
    public float moveSpeed = 3.5f;
    [HideInInspector] public float currentMoveSpeed;
    public float fireInterval = 1f;
    [SerializeField] public GameObject bulletPrefab;

    [Header("エフェクトデータ")]
    [SerializeField] public EffectDataSO explosionEffect;
    [SerializeField] public EffectDataSO warningEffect;

    [SerializeField] private SpriteRenderer _bodySprite;

    private System.Collections.Generic.List<Collider2D> _hitList = new System.Collections.Generic.List<Collider2D>(16);
    private ContactFilter2D _filter = new ContactFilter2D();

    protected override void Awake()
    {
        base.Awake();

        _filter.useTriggers = true;
        _filter.useLayerMask = false;
    }

    protected override void Start()
    {
        base.Start();
        currentMoveSpeed = moveSpeed;
        _bodySprite = GetComponent<SpriteRenderer>();
    }

    protected override void OnEnable()
    {
        base.OnEnable();
    }

    protected override void SetInitialState()
    {
        ChangeState(new EChildChaseState(this));
    }

    public void SetColor(Color color)
    {
        if (_bodySprite != null)
        {
            _bodySprite.color = color;
        }
    }

    public override void OnParried(Vector2 knockbackForce)
    {
        ChangeState(new EChildStunState(this, 1.0f));
        base.OnParried(knockbackForce);
    }

    public void Explode()
    {
        EffectManager.Instance.PlayEffect(explosionEffect, transform.position, explosionRadius);

        // NonAlloc化のため
        int hitCount = Physics2D.OverlapCircle(transform.position, explosionRadius, _filter, _hitList);
        for (int i = 0; i < hitCount; i++)
        {
            var hit = _hitList[i];
            if (hit == null) continue;

            if (hit.CompareTag("Player"))
            {
                var damageable = hit.GetComponent<IDamageable>();
                if (damageable != null)
                {
                    damageable.TakeDamage(explosionDamage);
                }
            }
        }

        CameraShake.Instance.Shake(0.5f, 0.5f);

        if (bulletPrefab != null)
        {
            int bulletCount = Random.Range(8, 17);
            BulletPattern.FireCircle(bulletPrefab, transform.position, bulletCount, 8f, 15, null);
        }

        // 爆発がエフェクト代わりのため直接非アクティブ化
        gameObject.SetActive(false);
    }

    public void StartFormation(int formationType, int index, int totalCount, float formationSpeed, float param1 = 0f, float param2 = 0f)
    {
        currentMoveSpeed = formationSpeed;
        ChangeState(new EChildFormationState(this, formationType, index, totalCount, param1, param2));
    }

    public void TriggerCharge()
    {
        ChangeState(new EChildChargeExplodeState(this));
    }
}

