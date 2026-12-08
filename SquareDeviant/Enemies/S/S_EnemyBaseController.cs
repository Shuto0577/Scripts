using UnityEngine;
using Cysharp.Threading.Tasks;
using System;

// TODO : リファクタリング対象（すべてのステートマシン使用キャラ共通）。ステートをキャッシュ化する処理を追加する。
[RequireComponent(typeof(Rigidbody2D))]
[RequireComponent(typeof(EnemyStatus))]
public abstract class S_EnemyBaseController : MonoBehaviour
{
    public enum Facing { Down, Up, Right, Left }

    [HideInInspector] public Transform target;
    [SerializeField] private WeaponHitbox _weaponHitBox;
    public SpriteRenderer _weaponSprite;
    [SerializeField] protected Transform _weaponPivot;

    [Header("必殺技発動演出(BOSS限定)")]
    [SerializeField] private EffectDataSO specialStartEffect;
    [Tooltip("発動時に時間を止める（ヒットストップ）か")]
    [SerializeField] private bool useTimeStop = true;
    [Tooltip("演出の待機時間（秒）")]
    [SerializeField] private float startEffectWaitTime = 0.5f;

    [Tooltip("画面を暗くするためのオブジェクト（SpriteRenderer等）")]
    [SerializeField] private GameObject darkOverlayObject;

    [Header("AI知能設定（壁避けセンサー）")]
    [Tooltip("壁避けを有効にするか")]
    public bool useObstacleAvoidance = true;
    [Tooltip("EdgeWallや破壊対象物が含まれるレイヤー")]
    public LayerMask obstacleLayer;
    [Tooltip("どれくらい先の壁まで検知するか")]
    public float avoidanceLookAhead = 1.5f;
    [Header("ノックバック連鎖設定")]
    public EffectDataSO chainHitEffect;
    public EffectDataSO wallBounceEffect;

    [Header("アイテムドロップ設定")]
    [Tooltip("回復アイテムのプレハブ")]
    [SerializeField] protected GameObject healthPotionPrefab;
    [Tooltip("回復アイテムをドロップするかどうか（カーチェイス系などはfalse）")]
    [SerializeField] protected bool canDropHealthPotion = true;

    [Header("コンポーネント")]
    public Rigidbody2D Rb { get; private set; }
    public EnemyStatus Status { get; private set; }
    public Animator Anim { get; protected set; }
    private S_EnemyState _currentState;
    public S_EnemyState CurrentState => _currentState;

    public bool IsStunned 
    { 
        get 
        { 
            return _currentState != null && _currentState.GetType().Name.Contains("StunState"); 
        } 
    }

    public bool ShouldAutoFacing { get; set; } = true;

    private RaycastHit2D[] _rayResults = new RaycastHit2D[10];
    private ContactFilter2D _wallFilter;

    private int _avoidanceDirection = 0;
    private float _avoidanceResetTimer = 0f;

    public float minScreenX { get; private set; }
    public float maxScreenX { get; private set; }
    public float minScreenY { get; private set; }
    public float maxScreenY { get; private set; }

    private int _playerLayer;
    private int _enemyLayer;

    public Facing FacingDirection { get; private set; }

    protected virtual void Awake()
    {
        Rb = GetComponent<Rigidbody2D>();
        Status = GetComponent<EnemyStatus>();
        Anim = GetComponentInChildren<Animator>();

        _wallFilter = new ContactFilter2D();
        _wallFilter.useTriggers = false;
    }

    protected virtual void OnEnable()
    {
        if (Status == null) Status = GetComponent<EnemyStatus>();
        if (Rb == null) Rb = GetComponent<Rigidbody2D>();
        if (Anim == null) Anim = GetComponentInChildren<Animator>();

        if (Status != null)
        {
            Status.ResetHp();
            Status.manualDeath = false;
            Status.OnDeath += OnEnemyDeath;
        }

        if (target == null)
        {
            var player = GameObject.FindGameObjectWithTag("Player");
            if (player != null) target = player.transform;
        }

        IgnoreWallCollision = false;
        ShouldAutoFacing = true;
        ApplyDifficultySettings();

        // オブジェクトプールから再利用されたときのためにノックバックをリセット
        _knockbackTimer = 0f;
        _knockbackVelocity = Vector2.zero;

        // 派生クラスで初期ステートを設定するためのメソッドを呼ぶ
        SetInitialState();
    }

    protected virtual void SetInitialState()
    {
        // 派生クラスでオーバーライドし、ChangeState(new InitialState(this)) を実装する
    }

    public void ResetToInitialState()
    {
        SetInitialState();
    }

    protected virtual void OnDisable()
    {
        if (Status != null)
        {
            Status.OnDeath -= OnEnemyDeath;
        }
    }

    public void StopAction()
    {
        _currentState?.Exit();
        _currentState = null;
        if (Rb != null)
        {
            Rb.linearVelocity = Vector2.zero;
            Rb.angularVelocity = 0f;
        }
    }

    protected virtual void Start()
    {
        var player = GameObject.FindGameObjectWithTag("Player");
        if (player != null) target = player.transform;
        ApplyDifficultySettings();

        if (_weaponHitBox != null) _weaponHitBox.gameObject.SetActive(false);
        if (darkOverlayObject != null) darkOverlayObject.SetActive(false);

        if (Camera.main != null)
        {
            minScreenX = Camera.main.ViewportToWorldPoint(new Vector3(1f / 4.2f, 0, Camera.main.nearClipPlane)).x;
            maxScreenX = Camera.main.ViewportToWorldPoint(new Vector3(1f - (1f / 4.2f), 0, Camera.main.nearClipPlane)).x;
            minScreenY = Camera.main.ViewportToWorldPoint(new Vector3(0, 0, Camera.main.nearClipPlane)).y;
            maxScreenY = Camera.main.ViewportToWorldPoint(new Vector3(0, 1, Camera.main.nearClipPlane)).y;
        }

        _playerLayer = LayerMask.NameToLayer("Player");
        _enemyLayer = LayerMask.NameToLayer("Enemy");
    }

    protected virtual void Update()
    {
        if (GameMaster.Instance != null && GameMaster.Instance.CurrentState != GameMaster.GameState.Gameplay)
        {
            if (Rb != null) Rb.linearVelocity = Vector2.zero;
            return;
        }

        _currentState?.Update();
        if (ShouldAutoFacing) HandleFacing();
    }

    private float _knockbackTimer = 0f;
    private Vector2 _knockbackVelocity = Vector2.zero;

    public virtual void ApplyKnockback(Vector2 force, float duration)
    {
        _knockbackVelocity = force;
        _knockbackTimer = duration;
    }

    protected virtual void FixedUpdate()
    {
        if (GameMaster.Instance != null && GameMaster.Instance.CurrentState != GameMaster.GameState.Gameplay)
        {
            if (Rb != null) Rb.linearVelocity = Vector2.zero;
            return;
        }

        if (_knockbackTimer > 0f)
        {
            _knockbackTimer -= Time.fixedDeltaTime;
            Rb.linearVelocity = _knockbackVelocity;
            _knockbackVelocity = Vector2.Lerp(_knockbackVelocity, Vector2.zero, Time.fixedDeltaTime * 5f);
            
            if (_knockbackVelocity.magnitude < 5.0f)
            {
                _knockbackVelocity = Vector2.zero;
                _knockbackTimer = 0f;
                if (Rb != null) Rb.linearVelocity = Vector2.zero;
            }
            else
            {
                CheckKnockbackCollisions(_knockbackVelocity * Time.fixedDeltaTime);
            }
        }
        else
        {
            _currentState?.FixedUpdate();
        }
        CheckWallCollision();
    }

    private void CheckKnockbackCollisions(Vector2 displacement)
    {
        // 1. 壁反射（Kinematic/Dynamic両対応）
        if (Rb.bodyType == RigidbodyType2D.Kinematic)
        {
            // Kinematic: Rb.Cast()で正確な接触法線を使用
            float distance = displacement.magnitude + 0.1f;
            int count = Rb.Cast(displacement.normalized, _wallFilter, _rayResults, distance);
            for (int i = 0; i < count; i++)
            {
                var col = _rayResults[i].collider;
                bool isWall = col.CompareTag("Wall") || col.CompareTag("EdgeWall") || col.CompareTag("DestructiveObject");
                int layer = col.gameObject.layer;
                if (!isWall) isWall = layer == LayerMask.NameToLayer("Wall") || layer == LayerMask.NameToLayer("EdgeWall") || layer == LayerMask.NameToLayer("Obstacle");

                if (isWall)
                {
                    Vector2 normal = _rayResults[i].normal;
                    _knockbackVelocity = Vector2.Reflect(_knockbackVelocity, normal) * 0.8f;
                    if (Status != null) Status.TakeDamage(10);
                    if (wallBounceEffect != null)
                        EffectManager.Instance.PlayEffect(wallBounceEffect, _rayResults[i].point);
                    break;
                }
            }
        }
        else
        {
            // Dynamic: OverlapBox + 最近接壁から法線を推定して反射
            int wallMask = LayerMask.GetMask("Wall", "EdgeWall", "DestructiveObject");
            Collider2D[] walls = Physics2D.OverlapBoxAll(transform.position, Vector2.one * 1.2f, 0f, wallMask);
            foreach (var wallCol in walls)
            {
                bool isWall = wallCol.CompareTag("Wall") || wallCol.CompareTag("EdgeWall") || wallCol.CompareTag("Obstacle");
                int layer = wallCol.gameObject.layer;
                if (!isWall) isWall = layer == LayerMask.NameToLayer("Wall") || layer == LayerMask.NameToLayer("EdgeWall") || layer == LayerMask.NameToLayer("DestructiveObject");

                if (!isWall) continue;

                // 壁の最近傍点から法線を近似
                Vector2 closest = wallCol.ClosestPoint(transform.position);
                Vector2 normal = ((Vector2)transform.position - closest);
                if (normal.sqrMagnitude < 0.0001f) normal = -displacement.normalized;
                else normal = normal.normalized;
                _knockbackVelocity = Vector2.Reflect(_knockbackVelocity, normal) * 0.8f;
                Rb.linearVelocity = _knockbackVelocity;
                if (Status != null) Status.TakeDamage(10);
                if (wallBounceEffect != null)
                    EffectManager.Instance.PlayEffect(wallBounceEffect, closest);
                break;
            }
        }

        // 2. 敵との連鎖ヒット（Kinematic/Dynamic共通）
        int mask = LayerMask.GetMask("Enemy");
        Collider2D[] cols = Physics2D.OverlapCircleAll(transform.position, 1.0f, mask);
        foreach (var col in cols)
        {
            if (col.gameObject == this.gameObject) continue;

            var otherEnemy = col.GetComponentInParent<S_EnemyBaseController>();
            if (otherEnemy != null && otherEnemy.gameObject.activeInHierarchy)
            {
                // すでにノックバック中の敵とは連鎖しない（無限連鎖防止）
                if (otherEnemy._knockbackTimer > 0f) continue;

                float speed = _knockbackVelocity.magnitude;
                int dmg = Mathf.RoundToInt(speed * 2f); // スピードに応じたダメージ
                
                if (otherEnemy.Status != null)
                    otherEnemy.Status.TakeDamage(dmg);

                // ノックバックを伝播（少し減速）
                otherEnemy.ApplyKnockback(_knockbackVelocity.normalized * (speed * 0.8f), 0.5f);
                otherEnemy.ChangeState(new S_EnemyExecutionDownState(otherEnemy, 3.0f));

                if (chainHitEffect != null)
                {
                    EffectManager.Instance.PlayEffect(chainHitEffect, otherEnemy.transform.position);
                }
            }
        }
    }

    public Vector2 GetAvoidanceVelocity(Vector2 desiredDirection, float speed)
    {
        if (!useObstacleAvoidance || desiredDirection == Vector2.zero)
            return desiredDirection.normalized * speed;

        Vector2 pos = transform.position;
        Vector2 dir = desiredDirection.normalized;

        // 引っかかりを防ぐため、点ではなく円（CircleCast）で壁を検知する
        float radius = 0.4f; 
        RaycastHit2D hit = Physics2D.CircleCast(pos, radius, dir, avoidanceLookAhead, obstacleLayer);

        if (hit.collider != null)
        {
            // 壁に接触している間はタイマーを維持して同じ回避方向を保つ
            _avoidanceResetTimer = 0.5f;

            if (_avoidanceDirection == 0)
            {
                _avoidanceDirection = DetermineAvoidanceDirection(pos, dir, hit.normal);
            }

            Vector2 rightDir = new Vector2(hit.normal.y, -hit.normal.x);
            Vector2 leftDir = new Vector2(-hit.normal.y, hit.normal.x);
            Vector2 slideDir = _avoidanceDirection == 1 ? rightDir : leftDir;

            // 壁から少し押し返す力を加えることで、張り付きと連続衝突を防止する
            slideDir = (slideDir.normalized + hit.normal * 0.2f).normalized;

            return slideDir * speed;
        }
        else
        {
            if (_avoidanceResetTimer > 0f)
            {
                _avoidanceResetTimer -= Time.fixedDeltaTime;
                if (_avoidanceResetTimer <= 0f)
                {
                    _avoidanceDirection = 0;
                }
            }
        }

        return dir * speed;
    }

    private int DetermineAvoidanceDirection(Vector2 pos, Vector2 dir, Vector2 normal)
    {
        Vector2 rightDir = new Vector2(normal.y, -normal.x);
        Vector2 leftDir = new Vector2(-normal.y, normal.x);

        float checkDistance = 10.0f;
        float step = 0.5f;

        for (float d = step; d <= checkDistance; d += step)
        {
            Vector2 rightPos = pos + rightDir * d;
            Vector2 leftPos = pos + leftDir * d;

            RaycastHit2D rightHit = Physics2D.Raycast(rightPos, dir, avoidanceLookAhead + 1f, obstacleLayer);
            RaycastHit2D leftHit = Physics2D.Raycast(leftPos, dir, avoidanceLookAhead + 1f, obstacleLayer);

            bool rightClear = rightHit.collider == null;
            bool leftClear = leftHit.collider == null;

            if (rightClear && !leftClear) return 1;
            if (leftClear && !rightClear) return -1;

            if (rightClear && leftClear) break;
        }

        if (target != null)
        {
            Vector2 toTarget = ((Vector2)target.position - pos).normalized;
            float rightDot = Vector2.Dot(rightDir, toTarget);
            float leftDot = Vector2.Dot(leftDir, toTarget);
            
            // 一直線で差がない場合はランダムで決定して振動を防ぐ
            if (Mathf.Abs(rightDot - leftDot) < 0.05f)
            {
                return UnityEngine.Random.value > 0.5f ? 1 : -1;
            }
            
            return rightDot > leftDot ? 1 : -1;
        }

        return 1;
    }

    public bool HasLineOfSight(Transform targetObj)
    {
        if (targetObj == null) return false;

        Vector2 pos = transform.position;
        Vector2 targetPos = targetObj.position;
        Vector2 dir = targetPos - pos;
        float distance = dir.magnitude;

        RaycastHit2D hit = Physics2D.Raycast(pos, dir.normalized, distance, obstacleLayer);

        return hit.collider == null;
    }

    public virtual void OnDamageDealt()
    {
        Status.OnDamageDealt();
    }

    public virtual void OnParried(Vector2 knockbackForce)
    {
        float mass = Rb.mass > 0 ? Rb.mass : 1.0f;
        Rb.linearVelocity = knockbackForce / mass;
    }

    private void CheckWallCollision()
    {
        if (Rb.bodyType != RigidbodyType2D.Kinematic) return;

        Vector2 velocity = Rb.linearVelocity;
        if (velocity == Vector2.zero) return;

        // わずかに長めに判定して、壁めり込みを防ぐ
        float distance = velocity.magnitude * Time.fixedDeltaTime + 0.1f;
        int count = Rb.Cast(velocity.normalized, _wallFilter, _rayResults, distance);

        for (int i = 0; i < count; i++)
        {
            Collider2D col = _rayResults[i].collider;
            if (col != null && (col.CompareTag("EdgeWall") || col.CompareTag("Wall") || col.CompareTag("DestructiveObject")))
            {
                Vector2 normal = _rayResults[i].normal;
                if (Vector2.Dot(velocity, normal) < 0)
                {
                    Vector2 projection = Vector2.Dot(velocity, normal) * normal;
                    Rb.linearVelocity = velocity - projection;
                    velocity = Rb.linearVelocity; // 複数ヒットに対応するため速度を更新
                }
            }
        }
    }

    public void IgnorePlayerCollision(bool ignore)
    {
        if (_playerLayer != -1 && _enemyLayer != -1)
        {
            Physics2D.IgnoreLayerCollision(_playerLayer, _enemyLayer, ignore);
        }
    }

    public bool IgnoreWallCollision { get; set; } = false;

    public void ChangeState(S_EnemyState newState)
    {
        _currentState?.Exit();
        _currentState = newState;
        _currentState?.Enter();
    }

    public void SetWeaponActive(bool isActive, int damage)
    {
        if (_weaponHitBox != null)
        {
            _weaponHitBox.SetDamage(damage);
            _weaponHitBox.gameObject.SetActive(isActive);
        }
    }

    public void HandleFacing()
    {
        Vector2 velocity = Rb.linearVelocity;

        if (velocity.sqrMagnitude < 0.1f) return;

        UpdateFacingFromVector(velocity);
    }

    public void ForceFacing(Vector2 dir)
    {
        if (dir.sqrMagnitude < 0.001f) return;
        UpdateFacingFromVector(dir);
    }

    private void UpdateFacingFromVector(Vector2 dir)
    {
        if (Mathf.Abs(dir.x) > Mathf.Abs(dir.y))
        {
            if (dir.x > 0) FacingDirection = Facing.Right;
            else FacingDirection = Facing.Left;
        }
        else
        {
            if (dir.y > 0) FacingDirection = Facing.Up;
            else FacingDirection = Facing.Down;
        }

        ApplyRotation(dir);
    }

    private void ApplyRotation(Vector2 dir)
    {
        if (_weaponPivot == null) return;
        // Right=0度基準のAtan2をDown=0度基準に合わせるため90度補正する
        float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
        transform.rotation = Quaternion.Euler(0f, 0f, angle + 90f);
    }

    public Vector2 GetFacingVector()
    {
        switch (FacingDirection)
        {
            case Facing.Down: return Vector2.down;
            case Facing.Up: return Vector2.up;
            case Facing.Right: return Vector2.right;
            case Facing.Left: return Vector2.left;
            default: return Vector2.down;
        }
    }

    public async UniTask PlaySpecialReadySequence()
    {
        float effectRadius = 7f;
        if (specialStartEffect != null)
        {
            EffectManager.Instance.PlayEffect(specialStartEffect, transform.position, effectRadius);
        }

        if (startEffectWaitTime > 0f)
        {
            if (useTimeStop)
            {
                if (darkOverlayObject != null) darkOverlayObject.SetActive(true);

                float originalTimeScale = Time.timeScale;
                Time.timeScale = 0f;

                await UniTask.Delay(TimeSpan.FromSeconds(startEffectWaitTime), ignoreTimeScale: true, cancellationToken: this.GetCancellationTokenOnDestroy());

                Time.timeScale = originalTimeScale;

                if (darkOverlayObject != null) darkOverlayObject.SetActive(false);
            }
            else
            {
                await UniTask.Delay(TimeSpan.FromSeconds(startEffectWaitTime), cancellationToken: this.GetCancellationTokenOnDestroy());
            }
        }
    }

    protected virtual void OnEnemyDeath()
    {
        TryDropHealthPotion();
    }

    protected virtual void TryDropHealthPotion()
    {
        if (!canDropHealthPotion || healthPotionPrefab == null || Status == null) return;

        var playerObj = GameObject.FindGameObjectWithTag("Player");
        if (playerObj == null) return;
        var sharp = playerObj.GetComponent<SharpController>();
        if (sharp == null || sharp.healthPotionCount >= 2) return;
        var status = playerObj.GetComponent<CharacterStatus>();
        if (status == null) return;

        bool shouldDrop = false;
        if (Status.rank == EnemyRank.Elite || Status.rank == EnemyRank.Boss)
        {
            shouldDrop = true;
        }
        else if (Status.rank == EnemyRank.Mob)
        {
            float hpRatio = (float)status.CurrentLife / status.Data.maxLife;
            float dropChance = Mathf.Lerp(0.8f, 0.1f, hpRatio);
            if (UnityEngine.Random.value <= dropChance)
            {
                shouldDrop = true;
            }
        }

        if (shouldDrop)
        {
            Instantiate(healthPotionPrefab, transform.position, Quaternion.identity);
        }
    }

    protected virtual void ApplyDifficultySettings() { }
}
