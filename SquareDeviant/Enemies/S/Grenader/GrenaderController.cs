using UnityEngine;
using Cysharp.Threading.Tasks;

public class GrenaderController : S_EnemyBaseController
{
    [Header("Grenader 設定")]
    public GameObject bombPrefab;
    public float throwIntervalMin = 2.0f;
    public float throwIntervalMax = 4.0f;
    public float throwForce = 15f;

    public float moveSpeed = 3.0f;
    public float changeDirInterval = 2.0f;

    [Header("死亡時拡散設定")]
    public int baseDeathScatterCount = 3;
    public float baseDeathScatterSpeed = 8f;

    private Collider2D[] _colliders;
    public float deathDelay = 0.5f;

    private int deathScatterCount;
    private float deathScatterSpeed;

    protected override void Awake()
    {
        base.Awake();
        _colliders = GetComponentsInChildren<Collider2D>();
    }

    protected override void Start()
    {
        base.Start();
    }

    protected override void OnEnable()
    {
        base.OnEnable();

        // 1. 死んだときに消したコライダーをすべて復活させる（ゾンビ化対策の最重要ポイント！）
        if (_colliders != null)
        {
            foreach (var col in _colliders)
            {
                if (col != null) col.enabled = true;
            }
        }

        if (Status != null)
        {
            Status.manualDeath = true;
            Status.OnDeath -= OnDeathScatter;
            Status.OnDeath += OnDeathScatter;
        }

        // 3. 思考ルーチンの開始（再利用時はSetInitialStateが親クラスから呼ばれる）
    }

    protected override void SetInitialState()
    {
        ChangeState(new GrenaderIdleState(this));
    }

    protected override void OnDisable()
    {
        base.OnDisable();
        if (Status != null)
        {
            Status.OnDeath -= OnDeathScatter;
        }
    }

    protected void OnDestroy()
    {
        if (Status != null) Status.OnDeath -= OnDeathScatter;
    }

    public override void OnParried(Vector2 knockbackForce)
    {
        ChangeState(new GrenaderStunState(this, 1.5f));
        base.OnParried(knockbackForce);
    }

    private void OnDeathScatter()
    {
        DeathSequence().Forget();
    }

    private async UniTaskVoid DeathSequence()
    {
        if (DifficultyManager.Instance != null && DifficultyManager.Instance.CurrentDifficulty == DifficultyManager.DifficultyLevel.Easy)
        {
            ObjectPoolManager.Instance.Release(gameObject);
            return;
        }

        Rb.linearVelocity = Vector2.zero;
        SetWeaponActive(false, 0);

        if (_colliders != null)
        {
            foreach (var col in _colliders)
            {
                if (col != null) col.enabled = false;
            }
        }

        await UniTask.Delay(System.TimeSpan.FromSeconds(deathDelay));

        if (bombPrefab != null)
        {
            BulletPattern.FireCircle(bombPrefab, transform.position, deathScatterCount, deathScatterSpeed, 10, (obj) =>
            {
                var b = obj.GetComponent<BulletExploder>();
                if (b != null)
                {
                    b.Setting(amount: 0, speed: 0f, gravity: false, reflection: true, penetration: true, bounceAmount: 5);
                }
            });
        }

        if (Status != null) Status.PlayDeathEffect();
        ObjectPoolManager.Instance.Release(gameObject);
    }

    protected override void ApplyDifficultySettings()
    {
        deathScatterCount = 3;
        deathScatterSpeed = 8f;

        if (DifficultyManager.Instance == null) return;

        switch (DifficultyManager.Instance.CurrentDifficulty)
        {
            case DifficultyManager.DifficultyLevel.Easy:
                deathScatterCount = 3;
                deathScatterSpeed = 5f;
                break;
            case DifficultyManager.DifficultyLevel.Normal:
                break;
            case DifficultyManager.DifficultyLevel.Hard:
                deathScatterCount = 5;
                deathScatterSpeed = 8f;
                break;
        }
    }
}
