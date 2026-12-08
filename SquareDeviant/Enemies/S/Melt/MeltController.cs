using UnityEngine;

public class MeltController : S_EnemyBaseController
{
    [Header("Melt 設定")]
    public float baseMoveSpeed = 1.5f;
    public float baseWanderRadius = 5.0f;

    [HideInInspector] public float moveSpeed;
    [HideInInspector] public float wanderRadius;

    [Header("歩行トレイル設定")]
    public GameObject slimeTrailPrefab;
    public float trailSpawnInterval = 0.5f;
    public int trailDamage = 5;
    public float trailDuration = 5.0f;

    [Header("死亡時設定")]
    public GameObject slimeProjectilePrefab;
    public GameObject slimeSplatPrefab;
    public int baseDeathScatterCount = 5;

    [HideInInspector] public int deathScatterCount;

    [Tooltip("破裂後、ダメージエリアが有効な時間（秒）")]
    public float splatHoldDuration = 3.0f;
    [Tooltip("フェードアウトにかける時間（秒）")]
    public float splatFadeOutDuration = 1.0f;

    [Header("ビジュアル設定")]
    public TrailRenderer trailRenderer;
    public SpriteRenderer selfRenderer { get; private set; }

    // EnemyStatus.Start()より後に色を取得するため、初回Updateで適用するフラグ
    private bool _trailColorApplied = false;

    protected override void Start()
    {
        base.Start();

        selfRenderer = GetComponent<SpriteRenderer>();

        if (trailRenderer == null) trailRenderer = GetComponentInChildren<TrailRenderer>();

        if (Status != null)
        {
            Status.OnDeath += OnDeathHandler;
        }
    }

    protected override void SetInitialState()
    {
        ChangeState(new MeltWanderState(this));
    }

    protected override void Update()
    {
        // EnemyStatus.Start()の実行順が保証されないため、色が設定された後の初回Updateでコピーする
        if (!_trailColorApplied && selfRenderer != null)
        {
            _trailColorApplied = true;
            foreach (var tr in GetComponentsInChildren<TrailRenderer>(true))
            {
                tr.startColor = selfRenderer.color;
                tr.endColor = new Color(selfRenderer.color.r, selfRenderer.color.g, selfRenderer.color.b, 0f);
            }
        }

        base.Update();
    }

    private void OnDestroy()
    {
        if (Status != null) Status.OnDeath -= OnDeathHandler;
    }

    private void OnDeathHandler()
    {
        if (slimeProjectilePrefab == null || slimeSplatPrefab == null) return;

        int count = Random.Range(deathScatterCount - 1, deathScatterCount + 2);
        for (int i = 0; i < count; i++)
        {
            Vector2 randomDir = Random.insideUnitCircle.normalized;
            float speed = Random.Range(5.0f, 10.0f);

            var go = ObjectPoolManager.Instance.GetObject(slimeProjectilePrefab, transform.position, Quaternion.identity);
            var projectile = go.GetComponent<SlimeProjectile>();
            if (projectile != null && selfRenderer != null)
            {
                projectile.Initialize(
                    randomDir * speed,
                    Status.GetScaledDamage(trailDamage),
                    splatHoldDuration,
                    splatFadeOutDuration,
                    selfRenderer.color,
                    slimeSplatPrefab
                );
            }
        }
    }

    public override void OnParried(Vector2 knockbackForce)
    {
        base.OnParried(knockbackForce);
        ChangeState(new MeltIdleState(this));
    }

    protected override void ApplyDifficultySettings()
    {
        moveSpeed = baseMoveSpeed;
        wanderRadius = baseWanderRadius;
        deathScatterCount = baseDeathScatterCount;

        switch (DifficultyManager.Instance.CurrentDifficulty)
        {
            case DifficultyManager.DifficultyLevel.Easy:
                moveSpeed = baseMoveSpeed * 0.75f;
                wanderRadius = baseWanderRadius * 0.75f;
                deathScatterCount = baseDeathScatterCount - 2;
                break;
            case DifficultyManager.DifficultyLevel.Normal:
                break;
            case DifficultyManager.DifficultyLevel.Hard:
                moveSpeed = baseMoveSpeed * 2f;
                wanderRadius = baseWanderRadius * 1.25f;
                deathScatterCount = baseDeathScatterCount + 2;
                break;
        }
    }
}
