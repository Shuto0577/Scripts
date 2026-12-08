using UnityEngine;
using Cysharp.Threading.Tasks;
using System;

public class EnemySharpController : S_EnemyBaseController
{
    [Header("Sharp 設定")]
    public float normalMoveSpeed = 3.0f;
    public float fastMoveSpeed = 6.0f;
    public float fastMoveRange = 8.0f;
    [SerializeField] private float phase2Threshold = 0.5f;
    public float specialAbilityChance = 0.1f;
    public TrailRenderer trail;

    [Header("Sharp ダッシュ攻撃設定")]
    public float dashAttackDuration = 0.4f;
    public float beforeFreezeDuration = 0.1f;
    public float dashAttackSpeed = 20f;
    public float dashCoolDown = 5.0f;
    public bool CanDashAttack { get; set; } = true;
    public float freezeDuration = 0.5f;

    [Header("回避設定")]
    public float evasionCooldown = 2.0f;
    public float evasionDistance = 3.0f;
    public float evasionInterval = 0.075f;
    public bool CanEvasion { get; set; } = true;
    [Range(0, 100)] public int evasionRate = 100;

    [Header("WideShot 反射設定")]
    [Range(0, 100)] public int reflectChance = 50;
    public float reflectDetectRadius = 4.0f;
    public float reflectCooldown = 1.5f;
    [HideInInspector] public float currentReflectCooldown = 0f;
    [SerializeField] public EffectDataSO parryEffect;

    [Header("攻撃前回避 (Phase 2)")]
    public float preAttackEvasionChance = 0.5f;
    public float preAttackEvasionDuration = 0.25f;
    public float preAttackEvasionDistance = 4.0f;

    [Header("攻撃設定")]
    public float normalAttackRange = 5.0f;
    public float dashAttackRange = 10.0f;
    public int slashDamage = 15;

    [Header("クールダウン")]
    public float[] abilityCooldowns = new float[] { 5.0f, 5.0f, 8.0f };
    private float[] _currentCooldowns = new float[3];
    private float _globalCooldown = 2.0f;
    private float _lastAbilityTime = -10f;

    [Header("プレファブ")]
    public GameObject slashWarningPrefab;
    public GameObject slashPrefab;
    public GameObject dashEffectPrefab;

    [Header("SE")]
    public AudioClip meleeAttackSound;
    public AudioClip dashSound;
    public AudioClip warningSound;
    public AudioClip slashSound;
    public AudioClip evasionSound;

    [Header("斬撃設定")]
    public float fadeDashSpeed = 30f;
    public float fadeDashDuration = 0.3f;
    public float fadeReturnDuration = 1.0f;

    [Header("特殊攻撃1 設定")]
    public int executeCount = 10;
    public float executeInterval = 0.1f;

    [Header("必殺技 設定")]
    public int phase1Waves = 10;
    public int phase2Waves = 30;
    public int simultaneousCount = 7;
    public float preWarningTime = 1.0f;
    public float phase1WaveInterval = 0.75f;
    public float phase2WaveInterval = 0.25f;

    public int CurrentPhase { get; private set; } = 1;
    public SpriteRenderer Sprite { get; private set; }
    private Collider2D _playerCol;
    private SpriteRenderer[] _allRenderers;

    protected override void Awake()
    {
        base.Awake();
        if (Anim == null) Anim = GetComponentInChildren<Animator>();
        Sprite = GetComponent<SpriteRenderer>();
        if (Sprite == null) Sprite = GetComponentInChildren<SpriteRenderer>();
    }

    protected override void Start()
    {
        base.Start();
        _allRenderers = GetComponentsInChildren<SpriteRenderer>();
        trail.enabled = false;
    }

    protected override void SetInitialState()
    {
        ChangeState(new EnemySharpIdleState(this));
    }

    protected override void Update()
    {
        base.Update();
        UpdateCooldowns();
        UpdatePhase();
        UpdateDashAttackCoolDown();

        if (currentReflectCooldown > 0f)
        {
            currentReflectCooldown -= Time.deltaTime;
        }
    }

    public override void OnParried(Vector2 knockbackForce)
    {
        if (Rb != null)
        {
            Rb.linearVelocity = Vector2.zero;
            Rb.AddForce(knockbackForce, ForceMode2D.Impulse);
        }
        ChangeState(new EnemySharpStunState(this, 2.0f));
    }

    private void UpdatePhase()
    {
        float hpRatio = (float)Status.CurrentLife / Status.Data.maxLife;
        if (hpRatio < phase2Threshold) CurrentPhase = 2;
        else CurrentPhase = 1;
    }

    private void UpdateCooldowns()
    {
        for (int i = 0; i < _currentCooldowns.Length; i++)
        {
            if (_currentCooldowns[i] > 0) _currentCooldowns[i] -= Time.deltaTime;
        }
    }

    public void UpdateDashAttackCoolDown()
    {
        if (dashCoolDown > 0)
        {
            dashCoolDown -= Time.deltaTime;
        }
        else
        {
            CanDashAttack = true;
        }
    }

    public bool CheckAbilityAvailable(int skillIndex)
    {
        if (Time.time - _lastAbilityTime < _globalCooldown) return false;
        if (skillIndex < 0 || skillIndex >= _currentCooldowns.Length) return false;
        return _currentCooldowns[skillIndex] <= 0;
    }

    public void UseAbility(int skillIndex)
    {
        if (skillIndex >= 0 && skillIndex < _currentCooldowns.Length)
        {
            _currentCooldowns[skillIndex] = abilityCooldowns[skillIndex];
        }
        _lastAbilityTime = Time.time;
    }

    public bool CanUseUltimate()
    {
        if (Status.rank == EnemyRank.Elite) return false;
        return Status.IsSpecialReady;
    }

    public void SetCanEvasion(bool canEvasion)
    {
        CanEvasion = canEvasion;
    }

    public async UniTask SpawnSlash(Vector3 position, Quaternion rotation, Vector3 scale)
    {
        var token = this.GetCancellationTokenOnDestroy();

        GameObject warning = null;
        try
        {
            if (slashWarningPrefab != null)
            {
                warning = ObjectPoolManager.Instance.GetObject(slashWarningPrefab, position, rotation);
                warning.transform.localScale = Vector3.Scale(slashWarningPrefab.transform.localScale, scale);
                AudioManager.Instance.PlaySE(warningSound, 0.6f);
            }

            await UniTask.Delay(TimeSpan.FromSeconds(preWarningTime), cancellationToken: token);
        }
        finally
        {
            if (warning != null && warning.activeInHierarchy)
            {
                ObjectPoolManager.Instance.Release(warning);
            }
        }

        GameObject slash = ObjectPoolManager.Instance.GetObject(slashPrefab, position, rotation);
        slash.transform.localScale = scale;

        AudioManager.Instance.PlaySE(slashSound, 0.6f);
        var slashEffect = slash.GetComponent<SlashEffect>();
        if (slashEffect != null)
        {
            slashEffect.SetDamage(Mathf.RoundToInt(slashDamage * (DifficultyManager.Instance != null ? DifficultyManager.Instance.GetEnemyDamageMultiplier() : 1f)));
        }
    }

    public void SetInvincible(bool isInvincible)
    {
        if (Status != null)
        {
            var col = GetComponent<Collider2D>();
            if (col != null) col.enabled = !isInvincible;
        }
    }

    public async UniTask FadeOutSequence()
    {
        SetInvincible(true);

        float timer = 0f;
        Vector2 dashDir = (target.transform.position - transform.position).normalized;

        FadeAlpha(1f, 0f, fadeDashDuration).Forget();

        while (timer < fadeDashDuration)
        {
            Rb.linearVelocity = dashDir * fadeDashSpeed;
            timer += Time.deltaTime;
            await UniTask.Yield(this.GetCancellationTokenOnDestroy());
        }

        Rb.linearVelocity = Vector2.zero;
        SetAlpha(0f);

        await UniTask.Delay(TimeSpan.FromSeconds(1.0f), cancellationToken: this.GetCancellationTokenOnDestroy());
    }

    public async UniTask FadeInSequence(Vector3 startPos)
    {
        FadeAlpha(0f, 1f, fadeReturnDuration).Forget();

        Vector3 currentPos = transform.position;
        float moveTimer = 0f;

        while (moveTimer < fadeReturnDuration)
        {
            float t = moveTimer / fadeReturnDuration;
            t = t * t * (3f - 2f * t);

            transform.position = Vector3.Lerp(currentPos, startPos, t);

            moveTimer += Time.deltaTime;
            await UniTask.Yield(this.GetCancellationTokenOnDestroy());
        }
        transform.position = startPos;

        SetAlpha(1f);
        SetInvincible(false);
    }

    public async UniTask FadeAlpha(float startAlpha, float endAlpha, float duration)
    {
        float elapsed = 0f;
        while (elapsed < duration)
        {
            float t = elapsed / duration;
            float currentAlpha = Mathf.Lerp(startAlpha, endAlpha, t);
            SetAlpha(currentAlpha);
            elapsed += Time.deltaTime;
            await UniTask.Yield(this.GetCancellationTokenOnDestroy());
        }
        SetAlpha(endAlpha);
    }

    public void SetAlpha(float alpha)
    {
        if (_allRenderers != null)
        {
            foreach (var sr in _allRenderers)
            {
                if (sr != null)
                {
                    Color c = sr.color;
                    c.a = alpha;
                    sr.color = c;
                }
            }
        }
    }

    public Collider2D GetIncomingProjectile(float searchRadius)
    {
        Collider2D[] hits = Physics2D.OverlapCircleAll(transform.position, searchRadius);

        float myHitboxSize = 0.5f;
        var myCol = GetComponent<Collider2D>();
        if (myCol != null) myHitboxSize = myCol.bounds.extents.x;

        foreach (var hit in hits)
        {
            if (hit.CompareTag("PlayerBullet"))
            {
                // WideShotの場合は「通常の回避システム」では無視する（跳ね返しに専念させるため）
                PlayerBullet pBullet = hit.GetComponent<PlayerBullet>();
                if (pBullet != null && pBullet.isWideShot) continue;

                Rigidbody2D bulletRb = hit.GetComponent<Rigidbody2D>();
                if (bulletRb == null) continue;

                Vector2 bulletVel = bulletRb.linearVelocity;
                if (bulletVel.sqrMagnitude < 0.1f) continue;

                Vector2 toSelf = transform.position - hit.transform.position;

                if (Vector2.Dot(bulletVel.normalized, toSelf.normalized) < 0.5f) continue;

                bool isThreat = false;

                if (Mathf.Abs(bulletVel.y) > Mathf.Abs(bulletVel.x))
                {
                    float xDiff = Mathf.Abs(transform.position.x - hit.transform.position.x);
                    float bulletWidth = hit.bounds.extents.x;

                    if (xDiff < (myHitboxSize + bulletWidth))
                    {
                        isThreat = true;
                    }
                }
                else
                {
                    float yDiff = Mathf.Abs(transform.position.y - hit.transform.position.y);
                    float bulletHeight = hit.bounds.extents.y;

                    if (yDiff < (myHitboxSize + bulletHeight))
                    {
                        isThreat = true;
                    }
                }

                if (isThreat)
                {
                    return hit;
                }
            }
        }
        return null;
    }

    public Collider2D GetIncomingWideShot(float searchRadius)
    {
        Collider2D[] hits = Physics2D.OverlapCircleAll(transform.position, searchRadius);

        float myHitboxSize = 0.5f;
        var myCol = GetComponent<Collider2D>();
        if (myCol != null) myHitboxSize = myCol.bounds.extents.x;

        foreach (var hit in hits)
        {
            if (hit.CompareTag("PlayerBullet"))
            {
                PlayerBullet pBullet = hit.GetComponent<PlayerBullet>();
                if (pBullet == null || !pBullet.isWideShot) continue;

                Rigidbody2D bulletRb = hit.GetComponent<Rigidbody2D>();
                if (bulletRb == null) continue;

                Vector2 bulletVel = bulletRb.linearVelocity;
                if (bulletVel.sqrMagnitude < 0.1f) continue;

                Vector2 toSelf = transform.position - hit.transform.position;
                if (Vector2.Dot(bulletVel.normalized, toSelf.normalized) < 0.5f) continue;

                bool isThreat = false;

                if (Mathf.Abs(bulletVel.y) > Mathf.Abs(bulletVel.x))
                {
                    float xDiff = Mathf.Abs(transform.position.x - hit.transform.position.x);
                    float bulletWidth = hit.bounds.extents.x;
                    if (xDiff < (myHitboxSize + bulletWidth)) isThreat = true;
                }
                else
                {
                    float yDiff = Mathf.Abs(transform.position.y - hit.transform.position.y);
                    float bulletHeight = hit.bounds.extents.y;
                    if (yDiff < (myHitboxSize + bulletHeight)) isThreat = true;
                }

                if (isThreat) return hit;
            }
        }
        return null;
    }

    public void AnimEvent_HitboxStart()
    {
        if (CurrentState is EnemySharpState state)
        {
            state.OnHitboxStart();
        }
    }

    public void AnimEvent_HitboxEnd()
    {
        if (CurrentState is EnemySharpState state)
        {
            state.OnHitboxEnd();
        }
    }

    public void AnimEvent_AttackFinished()
    {
        if (CurrentState is EnemySharpState state)
        {
            state.OnAttackFinished();
        }
    }
}
