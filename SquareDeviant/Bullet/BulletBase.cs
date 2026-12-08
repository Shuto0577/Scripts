using UnityEngine;
using System.Collections;
using System.Collections.Generic;

public class BulletBase : MonoBehaviour
{
    protected EnemyStatus enemy;
    private bool isReflected = false;
    public bool IsReflected => isReflected;

    [SerializeField] protected int damage;
    private int _initialDamage;

    [Header("弾の物理設定")]
    [Tooltip("trueなら重力を使用")]
    public bool useGravity = false;
    [Tooltip("trueなら反射を使用")]
    public bool useReflection = false;
    [Tooltip("trueなら貫通弾。（当たっても弾が消えない）")]
    public bool usePenetration = false;
    public int maxBounceCount = 3;
    protected int bounceCount = 0;

    [Header("弾の演出設定")]
    [SerializeField] private EffectDataSO hitEff;
    public TrailRenderer trail;
    private bool canReflect = true;

    protected Rigidbody2D rb;
    private Vector3 direction;
    private Vector3 normal;

    protected Collider2D coll;

    private bool defaultUseGravity;
    private bool defaultUseReflection;
    private bool defaultUsePenetration;
    private int defaultMaxBounceCount;
    private Color defaultTrailStartColor;
    private Color defaultTrailEndColor;
    public enum ReflectType
    {
        Normal,
        BounceOnly,
        Resist,
        Destroy,
        None
    }

    [Header("反射時の挙動")]
    public ReflectType reflectType = ReflectType.Normal;

    // GetComponentによる負荷を回避するため、静的変数でレイヤーのIDをキャッシュする。
    protected static int LayerEnemyBullet = -1;
    protected static int LayerPlayerBullet = -1;
    protected static int LayerDefault = -1;

    protected virtual void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        coll = GetComponent<Collider2D>();
        _initialDamage = damage;

        if (LayerEnemyBullet == -1)
        {
            LayerEnemyBullet = LayerMask.NameToLayer("EnemyBullet");
            LayerPlayerBullet = LayerMask.NameToLayer("PlayerBullet");
            LayerDefault = LayerMask.NameToLayer("Default");
        }

        defaultUseGravity = useGravity;
        defaultUseReflection = useReflection;
        defaultUsePenetration = usePenetration;
        defaultMaxBounceCount = maxBounceCount;
        if (trail != null)
        {
            defaultTrailStartColor = trail.startColor;
            defaultTrailEndColor = trail.endColor;
        }

        if (!canReflect && reflectType != ReflectType.None)
        {
            reflectType = ReflectType.None;
        }
    }

    protected virtual void OnEnable()
    {
        bounceCount = 0;
        damage = _initialDamage;
        useGravity = defaultUseGravity;
        useReflection = defaultUseReflection;
        usePenetration = defaultUsePenetration;
        maxBounceCount = defaultMaxBounceCount;

        // オブジェクトプールの再利用時に、以前のパリィ状態やレイヤーが残存し誤った判定を引き起こすことを防ぐため初期化する。
        isReflected = false;
        if (LayerEnemyBullet != -1) gameObject.layer = LayerEnemyBullet;
        else gameObject.layer = LayerMask.NameToLayer("EnemyBullet");
        if (trail != null)
        {
            trail.startColor = defaultTrailStartColor;
            trail.endColor = defaultTrailEndColor;
        }

        if (enemy == null) enemy = FindFirstObjectByType<EnemyStatus>();

        if (trail != null)
        {
            trail.Clear(); // オブジェクトプール再利用時、以前の座標から現在の座標への意図しない軌跡が描画されるのを防ぐ。
            trail.enabled = true;
        }

        ApplyPhysicsSetting();
    }

    protected virtual void OnDisable()
    {
        // オブジェクトプール回収時、物理演算の慣性が残存して次回の生成直後に暴走することを防ぐ。
        if (rb != null) rb.linearVelocity = Vector2.zero;
        CancelInvoke();
        if (trail != null) trail.enabled = false;
    }

    protected virtual void Update()
    {
        direction = rb.linearVelocity;
    }

    protected void Deactivate()
    {
        ObjectPoolManager.Instance.Release(gameObject);
    }

    public virtual void Initialize(Vector2 direction, float speed, int damage)
    {
        if (rb == null) rb = GetComponent<Rigidbody2D>();

        rb.linearVelocity = direction * speed;

        float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
        transform.rotation = Quaternion.AngleAxis(angle - 90f, Vector3.forward);

        // 難易度に応じた動的なダメージスケーリングを適用するため、0以下の場合は初期値を基準に補正計算を行う。
        if (damage > 0)
        {
            this.damage = damage;
        }
        else
        {
            float multiplier = DifficultyManager.Instance != null ? DifficultyManager.Instance.GetEnemyDamageMultiplier() : 1.0f;
            this.damage = Mathf.RoundToInt(_initialDamage * multiplier);
        }

        if (LayerEnemyBullet != -1) gameObject.layer = LayerEnemyBullet;
        else gameObject.layer = LayerMask.NameToLayer("EnemyBullet");

        isReflected = false;
        if (trail != null)
        {
            trail.startColor = defaultTrailStartColor;
            trail.endColor = defaultTrailEndColor;
        }
    }

    public virtual void ApplyPhysicsSetting()
    {
        if (rb == null) return;

        // 重力の影響を物理エンジンに委ねるためDynamicに設定する。
        if (useGravity)
        {
            rb.bodyType = RigidbodyType2D.Dynamic;
            rb.gravityScale = 1f;
        }
        else
        {
            rb.bodyType = RigidbodyType2D.Kinematic;
            rb.gravityScale = 0f;
        }

        coll.isTrigger = true;

        rb.freezeRotation = true;
    }

    private bool CheckParryAndInvincible(GameObject playerObj)
    {
        SharpController sharp = playerObj.GetComponentInParent<SharpController>();
        CharacterStatus status = playerObj.GetComponentInParent<CharacterStatus>();

        if (sharp != null && sharp.IsParryWindowActive)
        {
            // 弾がキャラクターのコライダーに深くめり込んだ状態で判定されると反射ベクトルが逆転する問題があるため、速度ベクトルから衝突直前の位置を逆算して渡す。
            Vector3 simulatedAttackerPos = transform.position - (Vector3)rb.linearVelocity.normalized * 5f;

            bool parried = sharp.TryParry(simulatedAttackerPos, this.gameObject, true);
            if (parried)
            {
                isReflected = true;
                return true;
            }
        }

        if (status != null && status.IsInvincible)
        {
            return true;
        }

        return false;
    }

    public void Reflect()
    {
        isReflected = true;
        if (reflectType == ReflectType.Destroy) Deactivate();
        if (reflectType == ReflectType.None) return;

        if (reflectType == ReflectType.Resist)
        {
            return;
        }

        isReflected = true;

        if (reflectType == ReflectType.Normal)
        {
            if (LayerPlayerBullet != -1)
            {
                gameObject.layer = LayerPlayerBullet;
            }
            else
            {
                gameObject.layer = LayerDefault;
            }

            if (trail != null)
            {
                trail.startColor = Color.cyan;
                trail.endColor = Color.blue;
            }
        }
        else if (reflectType == ReflectType.BounceOnly)
        {
        }
    }

    protected virtual void OnTriggerEnter2D(Collider2D other)
    {
        if (other.CompareTag("Player"))
        {
            if (isReflected) return;

            if (CheckParryAndInvincible(other.gameObject)) return;

            var target = other.GetComponent<IDamageable>();
            if (target != null)
            {
                target.TakeDamage(damage);
            }

            if (enemy != null) enemy.AddSpecialGauge(10);

            if (hitEff != null) EffectManager.Instance.PlayEffect(hitEff, other.transform.position, 1f);
            if (!usePenetration) Deactivate();
        }
        else if (isReflected && other.CompareTag("Enemy"))
        {
            IDamageable target = other.GetComponent<IDamageable>();
            if (target != null)
            {
                if (hitEff != null) EffectManager.Instance.PlayEffect(hitEff, other.transform.position, 1f);
                target.TakeDamage(damage);
            }
            if (!usePenetration) Deactivate();
        }
        else if (other.CompareTag("EdgeWall") || other.CompareTag("Wall") || other.CompareTag("DestructiveObject"))
        {
            if (!useReflection) return;

            Vector2 closest = other.ClosestPoint(transform.position);
            Vector2 normal = ((Vector2)transform.position - closest).normalized;

            // 入射角が極端に浅い場合、float精度の限界によって法線ベクトルがゼロベクトルとなり反射計算が破綻することを防ぐための安全策。
            if (normal == Vector2.zero) normal = -direction.normalized;

            Vector3 result = Vector3.Reflect(direction, normal);

            rb.linearVelocity = result.normalized * rb.linearVelocity.magnitude;
            direction = rb.linearVelocity;

            float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
            transform.rotation = Quaternion.AngleAxis(angle - 90f, Vector3.forward);

            bounceCount++;
            if (bounceCount >= maxBounceCount) useReflection = false;

        }
        else if (other.CompareTag("Destroy"))
        {
            Deactivate();
        }
    }

    protected virtual void OnCollisionEnter2D(Collision2D other)
    {
        if (other.gameObject.CompareTag("EdgeWall") || other.gameObject.CompareTag("Wall") || other.gameObject.CompareTag("DestructiveObject"))
        {
            if (!useReflection) return;

            normal = other.contacts[0].normal;
            Vector3 result = Vector3.Reflect(direction, normal);
            rb.linearVelocity = result;
            direction = rb.linearVelocity;

            bounceCount++;
            if (bounceCount >= maxBounceCount) useReflection = false;
        }
        else if (other.gameObject.CompareTag("Player"))
        {
            if (isReflected) return;
            if (CheckParryAndInvincible(other.gameObject)) return;
            IDamageable target = other.gameObject.GetComponent<IDamageable>();
            if (target != null)
            {
                if (hitEff != null) EffectManager.Instance.PlayEffect(hitEff, other.transform.position, 1f);
                target.TakeDamage(damage);
                if (enemy != null) enemy.AddSpecialGauge(10);
                if (!usePenetration) Deactivate();
            }
        }
        else if (other.gameObject.CompareTag("Destroy"))
        {
            Deactivate();
        }
    }
}
