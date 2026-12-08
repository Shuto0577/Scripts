using UnityEngine;
using System.Collections.Generic;

[RequireComponent(typeof(Rigidbody2D))]
[RequireComponent(typeof(EnemyStatus))]
public class CommandoController : S_EnemyBaseController
{
    [Header("基本設定")]
    public float stunRatio = 0.3f;
    public float stunRatioGrowRate = 0.1f;
    private float _currentStunRatio;
    [Header("AI設定")]
    public float observeMinTime = 1.0f;
    public float observeMaxTime = 2.0f;

    [Header("フェーズ設定")]
    [Tooltip("フェーズ2開始ライン（N2解禁）")] public float phase2Threshold = 0.7f;
    [Tooltip("フェーズ3開始ライン（N3解禁）")] public float phase3Threshold = 0.4f;

    [Header("モード切替設定")]
    public float meleeToRangedRatio = 0.5f;
    public float rangedToMeleeRatio = 0.5f;
    public float specialAttackChancePerSecond = 0.3f;

    [Header("近接設定")]
    public float meleeRange = 2.0f;
    public AudioClip meleeAttackSound;
    public GameObject meleeWeaponSprite;

    [Header("遠距離設定")]
    public Transform gunPivot;
    public GameObject bulletPrefab;
    public float shootRange = 8.0f;
    [SerializeField] private float gunFireRate = 0.5f;
    [SerializeField] private float rifleFireRate = 0.1f;
    public float CurrentFireRate { get; private set; }
    public int gunMaxAmmo = 15;
    public int rifleMaxAmmo = 40;
    public int CurrentMaxAmmo { get; private set; }
    public int gunMaxBurstCount = 5;
    public int rifleMaxBurstCount = 10;
    public int CurrentBurstCount { get; private set; }
    public float firedInterval = 1f;
    public float reloadTime = 2.0f;
    public float bulletSpeed = 40f;
    public AudioClip gunShootSound;
    public AudioClip rifleShootSound;
    public AudioClip reloadSound;
    public GameObject rangedWeaponSprite;

    [Header("移動速度設定")]
    public float meleeChaseSpeed = 10f;
    public float rangedApproachSpeed = 3f;
    public float rangedBackStepSpeed = 2f;

    [Header("Phase 2: グレネード投げ設定")]
    public GameObject grenadeThrowPrefab;
    public GameObject flashGrenadePrefab;
    public GameObject flashEffectPrefab;
    [Tooltip("Phase2観察中にグレネードを投げる確率 (0.0〜1.0)")]
    public float phase2GrenadeChance = 0.3f;
    [Tooltip("通常グレネードの確率 (0.0〜1.0)。残りが閃光手榴弾")]
    public float normalGrenadeRatio = 0.5f;

    [Header("スキルクールダウン設定")]
    public float[] abilityCooldowns = new float[] { 5.0f, 5.0f, 8.0f };
    private float[] _currentCooldowns = new float[3];
    private float _globalCooldown = 10.0f;
    private float _lastAbilityTime = -10f;

    [Header("特殊攻撃1: 砲撃 (Sp1)")]
    public GameObject artilleryMarkerPrefab;
    public GameObject bombPrefab;
    public AudioClip artilleryVoice;
    public AudioClip jetNoise;
    public AudioClip bombSound;
    public int baseBombCount = 30;
    public int BombCount { get; private set; }
    public float baseExplosionRadius = 2.5f;
    public float explosionRadius { get; private set; }
    [Tooltip("砲撃生成ベース間隔")]
    public float baseBombInterval = 0.1f;
    public float BombInterval { get; private set; }
    [Tooltip("警告表示から爆発までの時間")]
    public float artilleryDelay = 1f;

    [Header("エフェクトデータ")]
    [SerializeField] public EffectDataSO explosionEffect;
    [SerializeField] public EffectDataSO warningEffect;


    [Header("特殊攻撃2: リロードバースト (Sp2)")]
    public float burstFireRate = 0.1f;
    public AudioClip burstVoice;

    [Header("特殊攻撃3: 増援要請 (Sp3新仕様)")]
    public GameObject reinforcementPrefab;
    public AudioClip callReinforcementSound;
    [Tooltip("一度に呼ぶ増援のベース数")]
    public int baseReinforcementCount = 2;
    public int ReinforcementCount { get; private set; }
    public List<Transform> reinforcementSpawnPoints;

    [Header("必殺技: 戦車砲撃 (Ultimate)")]
    public GameObject tankPrefab;
    public AudioClip tankCallSound;
    public AudioClip tankMoveSound;
    public EffectDataSO fireFlashEffect;
    public GameObject cannonBulletPrefab;
    public float ultimateMoveSpeed = 12.0f;
    [Tooltip("砲弾の速度")]
    public float flySpeed = 30f;
    [Tooltip("バーストで撃つ最小弾数")]
    public int baseCannonMinShotsPerBurst = 2;
    public int CannonMinShotsPerBurst { get; private set; }
    [Tooltip("バーストで撃つ最大弾数")]
    public int baseCannonMaxShotsPerBurst = 4;
    public int CannonMaxShotsPerBurst { get; private set; }
    [Tooltip("弾の発射間隔 (秒)")]
    public float baseCannonShotInterval = 0.5f;
    public float CannonShotInterval { get; private set; }
    [Tooltip("バースト間のインターバル (秒)")]
    public float baseCannonBurstInterval = 1f;
    public float CannonBurstInterval { get; private set; }
    [Tooltip("砲撃の総弾数")]
    public int baseCannonTotalAmmo = 20;
    public int CannonTotalAmmo { get; private set; }
    [Tooltip("砲撃の爆発半径")]
    public float baseCannonExplosionRadius = 2.5f;
    public float CannonExplosionRadius { get; private set; }

    public int CurrentPhase { get; private set; } = 1;
    public int CurrentAmmo { get; set; }

    protected override void Start()
    {
        CurrentMaxAmmo = gunMaxAmmo;
        CurrentBurstCount = gunMaxBurstCount;
        CurrentAmmo = CurrentMaxAmmo;
        CurrentFireRate = gunFireRate;

        base.Start();
    }

    protected override void SetInitialState()
    {
        ChangeState(new CommandoIdleState(this));
    }

    protected override void Update()
    {
        base.Update();
        CheckPhaseUpdate();
        UpdateCooldowns();
    }

    private void CheckPhaseUpdate()
    {
        if (Status == null) return;

        float hpRatio = (float)Status.CurrentLife / Status.AdjustedMaxLife;

        if (CurrentPhase == 1 && hpRatio <= phase2Threshold)
        {
            CurrentPhase = 2;
            OnPhaseChange();
            Debug.Log("Commando: Phase 2 Start!");
        }
        else if (CurrentPhase == 2 && hpRatio <= phase3Threshold)
        {
            CurrentPhase = 3;
            OnPhaseChange();
            Debug.Log("Commando: Phase 3 Start!");
        }
    }

    private void UpdateCooldowns()
    {
        for (int i = 0; i < _currentCooldowns.Length; i++)
        {
            if (_currentCooldowns[i] > 0) _currentCooldowns[i] -= Time.deltaTime;
        }
    }

    public void OnPhaseChange()
    {
        if (CurrentPhase == 3)
        {
            CurrentFireRate = rifleFireRate;
            CurrentMaxAmmo = rifleMaxAmmo;
            CurrentBurstCount = rifleMaxBurstCount;
        }
    }

    public override void OnParried(Vector2 knockbackForce)
    {
        SetWeaponActive(false, 0);

        int stunOdds = Random.Range(0, 100);
        if (stunOdds < _currentStunRatio * 100)
        {
            ChangeState(new CommandoStunState(this, 2.0f));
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

    public bool CanUseUltimate()
    {
        if (Status.rank == EnemyRank.Elite) return false;
        return Status.IsSpecialReady;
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

    public void SwitchWeaponSprite(bool isMelee)
    {
        if (_weaponSprite == null) return;

        if (isMelee)
        {
            if (meleeWeaponSprite != null) meleeWeaponSprite.SetActive(true);
            if (rangedWeaponSprite != null) rangedWeaponSprite.SetActive(false);
        }
        else
        {
            if (rangedWeaponSprite != null) rangedWeaponSprite.SetActive(true);
            if (meleeWeaponSprite != null) meleeWeaponSprite.SetActive(false);
        }
    }

    protected override void ApplyDifficultySettings()
    {
        BombCount = baseBombCount;
        BombInterval = baseBombInterval;
        explosionRadius = baseExplosionRadius;
        CannonMinShotsPerBurst = baseCannonMinShotsPerBurst;
        CannonMaxShotsPerBurst = baseCannonMaxShotsPerBurst;
        CannonShotInterval = baseCannonShotInterval;
        CannonBurstInterval = baseCannonBurstInterval;
        CannonTotalAmmo = baseCannonTotalAmmo;
        CannonExplosionRadius = baseCannonExplosionRadius;
        ReinforcementCount = baseReinforcementCount;

        if (DifficultyManager.Instance == null) return;

        switch (DifficultyManager.Instance.CurrentDifficulty)
        {
            case DifficultyManager.DifficultyLevel.Easy:
                BombCount -= 10;
                BombInterval *= 1.5f;
                explosionRadius *= 0.75f;
                CannonMinShotsPerBurst -= 1;
                CannonMaxShotsPerBurst -= 1;
                CannonShotInterval *= 1.225f;
                CannonBurstInterval *= 1.225f;
                CannonTotalAmmo -= 10;
                CannonExplosionRadius *= 0.75f;
                ReinforcementCount -= 1;
                break;
            case DifficultyManager.DifficultyLevel.Normal:
                break;
            case DifficultyManager.DifficultyLevel.Hard:
                BombCount += 10;
                BombInterval *= 0.5f;
                explosionRadius *= 1.225f;
                CannonMinShotsPerBurst += 2;
                CannonMaxShotsPerBurst += 4;
                CannonShotInterval *= 0.5f;
                CannonBurstInterval *= 0.5f;
                CannonTotalAmmo += 10;
                CannonExplosionRadius *= 1.225f;
                ReinforcementCount += 1;
                break;
        }
    }
}
