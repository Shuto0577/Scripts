using UnityEngine;

[RequireComponent(typeof(Rigidbody2D))]
[RequireComponent(typeof(EnemyStatus))]
public class SaberController : S_EnemyBaseController
{
    [Header("基本設定")]
    public float detectRange = 12f;
    public float meleeRange = 2f;
    public float baseChaseSpeed = 20f;
    public float ChaseSpeed { get; private set; }
    public float stunRatio = 0.3f;
    public float stunRatioGrowRate = 0.1f;
    private float _currentStunRatio;
    private bool noStun = false;


    [Header("フェーズ設定")]
    [Tooltip("フェーズ2解禁 HP割合（N2・S2使用可能になる）")]
    public float phase2Threshold = 0.6f;

    public int CurrentPhase { get; private set; } = 1;

    [Header("SE")]
    public AudioClip meleeAttackSound;
    public AudioClip dashAttackSound;
    public AudioClip slashWaveFireSound;
    public AudioClip stepSound;

    [Header("様子見設定")]
    public float baseObserveMinTime = 2.0f;
    public float ObserveMinTime { get; private set; }
    public float baseObserveMaxTime = 2.25f;
    public float ObserveMaxTime { get; private set; }
    public float backStepRange = 5.0f;
    public float orbitMaxRange = 9.0f;

    [Header("ダッシュ攻撃 S1")]
    public float dashAttackRange = 8f;
    public float dashChargeTime = 0.3f;
    public float baseDashSpeed = 20f;
    public float DashSpeed { get; private set; }
    public float dashMaxDistance = 8f;
    public float dashBaseCooldown = 5f;
    public float dashAttackedWaitDuration = 0.5f;
    public int baseDashBonusDamage = 50;
    public int DashBonusDamage { get; private set; }
    [Tooltip("Hardのとき、ダッシュ中にプレイヤーを追従する強さ")]
    public float dashTrackingStrength = 3f;

    [HideInInspector] public Color weaponColor = Color.white;

    [Header("スラッシュウェーブ S2（Phase2解禁）")]
    public GameObject slashWavePrefab;
    [SerializeField] public EffectDataSO slashWaveChargeEffect;
    public float slashWaveFireRange = 14f;
    public float slashWaveMinRange = 6f;
    public float slashWaveBaseCooldown = 7f;
    public float slashWaveChargeTime = 0.5f;
    public float baseSlashWaveSpeed = 12f;
    public float SlashWaveSpeed { get; private set; }
    public float baseSlashWaveHomingStrength = 3f;
    public float SlashWaveHomingStrength { get; private set; }

    [Header("ステップ接近 N2（Phase2解禁）")]
    public TrailRenderer trail;
    public float stepDistance = 3f;
    public float stepDuration = 0.2f;
    public int maxStepCount = 3;
    public float stepAngleOffset = 45f;

    private float _dashCooldownTimer = 0f;
    private float _slashWaveCooldownTimer = 0f;

    public bool CanDashAttack => _dashCooldownTimer <= 0f;
    public bool CanSlashWave => CurrentPhase >= 2 && _slashWaveCooldownTimer <= 0f;
    public bool CanStepApproach => CurrentPhase >= 2;

    public void StartDashCooldown() { _dashCooldownTimer = dashBaseCooldown; }
    public void StartSlashWaveCooldown() { _slashWaveCooldownTimer = slashWaveBaseCooldown; }

    [HideInInspector] public bool hardDashTracking = false;

    protected override void OnEnable()
    {
        base.OnEnable();
        CurrentPhase = 1;
        SetWeaponActive(false, 0);
        if (Anim != null)
        {
            Anim.SetInteger("comboIndex", 0);
            Anim.Rebind();
            Anim.Update(0f);
        }
        _dashCooldownTimer = 0f;
        _slashWaveCooldownTimer = 0f;
    }

    protected override void Start()
    {
        base.Start();
        if (trail != null) trail.enabled = false;
    }

    protected override void SetInitialState()
    {
        ChangeState(new SaberIdleState(this));
    }

    protected override void Update()
    {
        base.Update();
        UpdateCooldowns();
        UpdatePhase();
    }

    private void UpdateCooldowns()
    {
        if (_dashCooldownTimer > 0f) _dashCooldownTimer -= Time.deltaTime;
        if (_slashWaveCooldownTimer > 0f) _slashWaveCooldownTimer -= Time.deltaTime;
    }

    private void UpdatePhase()
    {
        if (Status == null) return;
        float hpRatio = (float)Status.CurrentLife / Status.AdjustedMaxLife;
        if (CurrentPhase == 1 && hpRatio <= phase2Threshold)
        {
            CurrentPhase = 2;
        }
    }

    public override void OnParried(Vector2 knockbackForce)
    {
        if (noStun) return;
        int stunOdds = Random.Range(0, 100);
        if (stunOdds < _currentStunRatio * 100)
        {
            ChangeState(new SaberStunState(this, 2.0f));
            base.OnParried(knockbackForce);
            _currentStunRatio = stunRatio;
        }
        else
        {
            _currentStunRatio += stunRatioGrowRate;
        }
    }

    public void SetStunRatio(float ratio)
    {
        _currentStunRatio = ratio;
    }

    public void SetNoStun(bool noStun)
    {
        this.noStun = noStun;
    }

    protected override void ApplyDifficultySettings()
    {
        ObserveMinTime = baseObserveMinTime;
        ObserveMaxTime = baseObserveMaxTime;
        ChaseSpeed = baseChaseSpeed;
        DashSpeed = baseDashSpeed;
        DashBonusDamage = baseDashBonusDamage;
        SlashWaveSpeed = baseSlashWaveSpeed;
        SlashWaveHomingStrength = baseSlashWaveHomingStrength;

        switch (DifficultyManager.Instance.CurrentDifficulty)
        {
            case DifficultyManager.DifficultyLevel.Easy:
                ObserveMinTime *= 1.25f;
                ObserveMaxTime *= 1.25f;
                ChaseSpeed *= 0.75f;
                DashSpeed *= 0.75f;
                DashBonusDamage = 5;
                SlashWaveSpeed *= 0.75f;
                SlashWaveHomingStrength *= 0.75f;
                hardDashTracking = false;
                break;
            case DifficultyManager.DifficultyLevel.Normal:
                hardDashTracking = false;
                break;
            case DifficultyManager.DifficultyLevel.Hard:
                ObserveMinTime *= 0.5f;
                ObserveMaxTime *= 0.5f;
                ChaseSpeed *= 1.25f;
                DashSpeed *= 1.5f;
                DashBonusDamage = 15;
                SlashWaveSpeed *= 1.5f;
                SlashWaveHomingStrength *= 1.5f;
                hardDashTracking = true;
                break;
        }
    }
}
