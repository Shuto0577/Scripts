using UnityEngine;

public class BarrierBreakerController : MonoBehaviour
{
    private Rigidbody2D rb;
    private GameObject ownerObj;
    public bool isEnemy = false;
    private System.Action onDestroyedCallback;

    [Header("スピード")]
    [SerializeField] private float speed = 10f;
    [Header("初期発射方向")]
    [SerializeField] private Vector2 initialDirection = new Vector2(1f, 1f);
    [Header("ダメージ（敵衝突時）")]
    [SerializeField] private int damage = 50;
    [SerializeField] private EffectDataSO hitEffectData;
    [Header("回復量（敵衝突時）")]
    [SerializeField] private int healAmount = 30;

    [Header("ストライク状態")]
    [SerializeField] private EffectDataSO strikeEffectData;
    [SerializeField] private EffectDataSO strikeBarrierEffectData;
    [SerializeField] private EffectDataSO auraEffectData;
    [SerializeField] private float strikeDuration = 2f;
    [SerializeField] private float strikeSpeedMultiplier = 1.8f;
    [SerializeField] private float shakeDuration = 0.3f;
    [SerializeField] private float shakeMagnitude = 0.1f;
    [SerializeField] private float strikeBarrierShakeDuration = 0.15f;
    [SerializeField] private float strikeBarrierShakeMagnitude = 0.05f;
    [SerializeField] private TrailRenderer strikeTrail;

    private Vector2 currentVelocity;

    private float minX, maxX, minY, maxY;

    private bool _isStriking = false;
    private float _strikeEndTime = 0f;
    private GameObject _auraEffectObj;

    public void Initialize(GameObject ownerObj, bool isEnemy, System.Action onDestroyed = null)
    {
        this.ownerObj = ownerObj;
        this.isEnemy = isEnemy;
        this.onDestroyedCallback = onDestroyed;

        if (isEnemy)
        {
            gameObject.tag = "EnemyBullet";
            gameObject.layer = LayerMask.NameToLayer("EnemyBullet");
        }
        else
        {
            gameObject.tag = "BarrierBreaker";
            gameObject.layer = LayerMask.NameToLayer("BarrierBreaker");
        }

        rb = GetComponent<Rigidbody2D>();
        currentVelocity = CorrectAngle(initialDirection.normalized * speed);
        rb.linearVelocity = currentVelocity;

        HideTrail();
    }

    void Start()
    {
        Camera cam = Camera.main;
        if (cam != null)
        {
            float z = -cam.transform.position.z;
            float marginRatio = 350f / 1500f;

            Vector3 leftBottom = cam.ViewportToWorldPoint(new Vector3(marginRatio, 0f, z));
            Vector3 rightTop = cam.ViewportToWorldPoint(new Vector3(1f - marginRatio, 1f, z));

            minX = leftBottom.x;
            maxX = rightTop.x;
            minY = leftBottom.y;
            maxY = rightTop.y;
        }
    }

    void Update()
    {
        if (_isStriking && Time.time >= _strikeEndTime)
        {
            DeactivateStrike();
        }

        rb.linearVelocity = currentVelocity;
    }

    // 物理演算による予期せぬ挙動を避け、独自に反射処理を制御するため、すべての判定をTriggerに集約
    private void OnTriggerEnter2D(Collider2D other)
    {
        if (other.CompareTag("EdgeWall"))
        {
            Vector2 closestPoint = other.ClosestPoint(transform.position);
            Vector2 normal = ((Vector2)transform.position - closestPoint).normalized;

            // EdgeCollider等の継ぎ目で法線が取得できないケースを考慮したフォールバック
            if (normal == Vector2.zero) normal = -currentVelocity.normalized;

            float currentSpeed = _isStriking ? speed * strikeSpeedMultiplier : speed;
            currentVelocity = CorrectAngle(Vector2.Reflect(currentVelocity, normal).normalized * currentSpeed);
            rb.linearVelocity = currentVelocity;
        }
        else if (other.CompareTag("Reflector"))
        {
            Vector2 closestPoint = other.ClosestPoint(transform.position);
            Vector2 normal = ((Vector2)transform.position - closestPoint).normalized;

            // EdgeCollider等の継ぎ目で法線が取得できないケースを考慮したフォールバック
            if (normal == Vector2.zero) normal = -currentVelocity.normalized;

            // Reflectorに当たったら反射してストライク状態を発動
            currentVelocity = CorrectAngle(Vector2.Reflect(currentVelocity, normal).normalized * speed);
            rb.linearVelocity = currentVelocity;
            ActivateStrike();
        }
        else if (other.CompareTag("Barrier"))
        {
            var barrier = other.GetComponent<BarrierObject>();

            if (_isStriking)
            {
                // ストライク状態中はバリアを貫通（反射せず、ダメージのみ与える）
                // TakeDamage→OnBreak→Release→DeactivateAndPush(worldPositionStays:false)の順で呼ばれると
                // barrier.transform.positionが変わってしまうため、先に位置を保存してからエフェクトを再生する
                Vector3 barrierPos = barrier != null ? barrier.transform.position : transform.position;

                if (barrier != null) barrier.TakeDamage(1);

                if (strikeBarrierEffectData != null && EffectManager.Instance != null)
                    EffectManager.Instance.PlayEffect(strikeBarrierEffectData, barrierPos, 3f);

                // 貫通時の微小カメラシェイク
                if (CameraShake.Instance != null)
                    CameraShake.Instance.Shake(strikeBarrierShakeDuration, strikeBarrierShakeMagnitude);
            }
            else
            {
                // 通常時は反射してダメージを与える
                Vector2 closestPoint = other.ClosestPoint(transform.position);
                Vector2 normal = ((Vector2)transform.position - closestPoint).normalized;

                if (normal == Vector2.zero) normal = -currentVelocity.normalized;

                currentVelocity = CorrectAngle(Vector2.Reflect(currentVelocity, normal).normalized * speed);
                rb.linearVelocity = currentVelocity;

                if (barrier != null) barrier.TakeDamage(1);
            }
        }
        else if (other.CompareTag("Player") || other.CompareTag("Enemy"))
        {
            if (hitEffectData != null && EffectManager.Instance != null)
                EffectManager.Instance.PlayEffect(hitEffectData, other.transform.position);
            
            if (isEnemy)
            {
                if (other.CompareTag("Player"))
                {
                    var pStatus = other.GetComponent<IDamageable>();
                    if (pStatus != null) pStatus.TakeDamage(damage);
                    // Rifleist版と異なり自己ヒール機能は不要なため省略
                    Destroy(gameObject);
                }
            }
            else
            {
                if (other.CompareTag("Enemy"))
                {
                    var enemy = other.GetComponent<EnemyStatus>();
                    if (enemy != null) enemy.TakeDamage(damage);

                    if (ownerObj != null)
                    {
                        var playerCnt = ownerObj.GetComponent<RifleistController>();
                        if (playerCnt != null) playerCnt.HealPlayer(healAmount);
                    }
                    Destroy(gameObject);
                }
            }
        }
        else if (other.CompareTag("Destroy"))
        {
            Destroy(gameObject);
        }
    }

    /// <summary>
    /// ストライク状態を発動する。Reflector接触時に呼ばれる。
    /// 既にストライク中の場合は持続時間をリセット（延長）する。
    /// </summary>
    private void ActivateStrike()
    {
        _isStriking = true;
        _strikeEndTime = Time.time + strikeDuration;

        currentVelocity = currentVelocity.normalized * (speed * strikeSpeedMultiplier);
        rb.linearVelocity = currentVelocity;
        
        if (strikeEffectData != null && EffectManager.Instance != null)
            EffectManager.Instance.PlayEffect(strikeEffectData, transform.position);

        // オーラエフェクトをBBの子として直接生成して追従させる
        // EffectManagerに追加した親指定オーバーロードを使うことで、
        // SetActive前に親付けされ、AutoReturnToPoolがストライク中消えない状態を維持する
        if (auraEffectData != null && EffectManager.Instance != null)
        {
            DetachAuraEffect();
            _auraEffectObj = EffectManager.Instance.PlayEffect(auraEffectData, transform, Vector3.zero, 1.5f);
        }

        if (CameraShake.Instance != null)
            CameraShake.Instance.Shake(shakeDuration, shakeMagnitude);

        ShowTrail();
    }

    /// <summary>
    /// ストライク状態を解除する。strikeDuration経過後に呼ばれる。
    /// </summary>
    private void DeactivateStrike()
    {
        _isStriking = false;

        currentVelocity = currentVelocity.normalized * speed;
        rb.linearVelocity = currentVelocity;

        DetachAuraEffect();
        HideTrail();
    }

    void LateUpdate()
    {
        Vector3 pos = transform.position;
        bool bounced = false;

        if (pos.x <= minX && currentVelocity.x < 0)
        {
            pos.x = minX;
            currentVelocity.x *= -1;
            bounced = true;
        }
        else if (pos.x >= maxX && currentVelocity.x > 0)
        {
            pos.x = maxX;
            currentVelocity.x *= -1;
            bounced = true;
        }

        if (pos.y <= minY && currentVelocity.y < 0)
        {
            pos.y = minY;
            currentVelocity.y *= -1;
            bounced = true;
        }
        else if (pos.y >= maxY && currentVelocity.y > 0)
        {
            pos.y = maxY;
            currentVelocity.y *= -1;
            bounced = true;
        }

        if (bounced)
        {
            currentVelocity = CorrectAngle(currentVelocity);
        }

        transform.position = pos;
        rb.linearVelocity = currentVelocity;
    }

    private void OnDestroy()
    {
        DetachAuraEffect();
        onDestroyedCallback?.Invoke();
        if (!isEnemy && ownerObj != null)
        {
            var playerCnt = ownerObj.GetComponent<RifleistController>();
            if (playerCnt != null) playerCnt.OnBarrierBreakerDestroyed();
        }
    }

    /// <summary>
    /// オーラエフェクトをBBから切り離す。
    /// DeactivateAndPushがpoolParentへ戻すため、再利用時に前の親を引き継がない。
    /// </summary>
    private void DetachAuraEffect()
    {
        if (_auraEffectObj == null) return;

        // BBの子から切り離してワールド空間に戻す
        _auraEffectObj.transform.SetParent(null, worldPositionStays: true);

        // SoftReturn()でPS放出停止→パーティクルフェードアウト→プール返却を一括処理
        var autoReturn = _auraEffectObj.GetComponent<AutoReturnToPool>();
        if (autoReturn != null)
            autoReturn.SoftReturn();
        else
            ObjectPoolManager.Instance.Release(_auraEffectObj);

        _auraEffectObj = null;
    }

    private void ShowTrail()
    {
        if (strikeTrail == null) return;
        strikeTrail.Clear();
        strikeTrail.enabled = true;
    }

    private void HideTrail()
    {
        if (strikeTrail == null) return;
        // ここでClearすると、不自然にTrailが消えるので使わない
        strikeTrail.enabled = false;
    }

    /// <summary>
    /// 反射後のベクトルが水平・垂直になりすぎないよう角度を補正する。
    /// （最小角度の閾値を20度程度に設定し、斜め方向のベクトルを担保する）
    /// </summary>
    private Vector2 CorrectAngle(Vector2 velocity)
    {
        float currentSpd = velocity.magnitude;
        if (currentSpd <= 0.01f) return velocity;

        float angle = Mathf.Atan2(velocity.y, velocity.x) * Mathf.Rad2Deg;
        float minAngle = 20f; // X軸/Y軸から最低でも20度は離す
        
        // 角度を0～360に正規化
        if (angle < 0) angle += 360f;

        float mod90 = angle % 90f;
        
        if (mod90 < minAngle)
        {
            angle += (minAngle - mod90);
        }
        else if (mod90 > 90f - minAngle)
        {
            angle -= (mod90 - (90f - minAngle));
        }

        float rad = angle * Mathf.Deg2Rad;
        return new Vector2(Mathf.Cos(rad), Mathf.Sin(rad)) * currentSpd;
    }
}
