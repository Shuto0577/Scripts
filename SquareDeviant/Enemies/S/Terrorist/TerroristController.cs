using UnityEngine;
using Cysharp.Threading.Tasks;

public class TerroristController : S_EnemyBaseController
{
    [Header("Terrorist 設定")]
    public float chaseDuration = 3.0f;
    public float warningDuration = 1.0f;
    public float baseExplosionRadius = 5.0f;
    [HideInInspector] public float explosionRadius;
    public float moveSpeed = 5.0f;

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
        _bodySprite = GetComponent<SpriteRenderer>();
    }

    protected override void SetInitialState()
    {
        ChangeState(new TerroristChaseState(this));
    }

    protected override void OnEnable()
    {
        base.OnEnable();
        SetColor(Status.OriginalColor);
    }

    protected override void OnDisable()
    {
        base.OnDisable();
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
        ChangeState(new TerroristStunState(this, 1.0f));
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
                    damageable.TakeDamage(Status.AdjustedAttackPower);
                }
            }
        }

        CameraShake.Instance.Shake(0.5f, 0.5f);

        gameObject.SetActive(false);
    }

    protected override void ApplyDifficultySettings()
    {
        explosionRadius = baseExplosionRadius;

        switch (DifficultyManager.Instance.CurrentDifficulty)
        {
            case DifficultyManager.DifficultyLevel.Easy:
                explosionRadius *= 0.65f;
                break;
            case DifficultyManager.DifficultyLevel.Normal:
                break;
            case DifficultyManager.DifficultyLevel.Hard:
                explosionRadius *= 1.5f;
                break;
        }
    }
}
