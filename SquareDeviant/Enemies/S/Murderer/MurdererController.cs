using UnityEngine;
using System.Collections.Generic;

public class MurdererController : S_EnemyBaseController
{
    [Header("Murderer 設定")]
    public float baseMoveSpeed = 3.0f;
    [HideInInspector] public float moveSpeed;
    public float specialAbilityChance = 0.5f;
    public float stunRatio = 0.3f;
    public float stunRatioGrowRate = 0.1f;
    private float _currentStunRatio;
    private bool noStun = false;
    private bool _isEliteInitialized = false;
    public float rushChance = 0.5f;

    [Header("近接設定")]
    public float baseMeleeRange = 4f;
    [HideInInspector] public float meleeRange;
    public float baseAttackFootPower = 5f;
    [HideInInspector] public float attackFootPower;
    public AudioClip chainSawSound;
    public AudioClip meleeAttackSound;
    public AudioClip rushLoopSound;
    public AudioClip rushEndSound;
    public WeaponHitbox _rushHitbox;
    public Transform _rotationPivot;
    public TrailRenderer rotationTrail;

    [Header("フェーズ設定")]
    public float phase2Threshold = 0.7f;
    public float phase3Threshold = 0.35f;

    [Header("特殊攻撃")]
    public GameObject sparkBulletPrefab;

    public float[] abilityCooldowns = new float[] { 5.0f, 5.0f, 8.0f };
    private float[] _currentCooldowns = new float[3];
    // 連続で特殊行動しないための共通クールダウン
    private float _globalCooldown = 2.0f;
    private float _lastAbilityTime = -10f;

    public int CurrentPhase { get; private set; } = 1;

    private AudioSource _loopAudioSource;

    protected override void OnEnable()
    {
        base.OnEnable();
        _isEliteInitialized = false;

        if (Status != null)
        {
            // 二重登録を防ぐため一旦解除
            Status.OnDeath -= OnEliteDeath;
            CheckEliteStatus();
        }
    }

    private void CheckEliteStatus()
    {
        if (_isEliteInitialized) return;
        if (Status == null) return;

        if (Status.rank == EnemyRank.Elite)
        {
            Status.manualDeath = true;
            Status.OnDeath += OnEliteDeath;
            _isEliteInitialized = true;
        }
    }

    protected override void Awake()
    {
        base.Awake();
        _loopAudioSource = gameObject.AddComponent<AudioSource>();
        _loopAudioSource.loop = true;
        _loopAudioSource.playOnAwake = false;
        _loopAudioSource.spatialBlend = 0f;
    }

    protected override void Start()
    {
        base.Start();
        _currentStunRatio = stunRatio;
        rotationTrail.enabled = false;
        SetRushHitboxActive(false, 0);
    }

    protected override void SetInitialState()
    {
        ChangeState(new MurdererIdleState(this));
    }

    protected override void Update()
    {
        CheckEliteStatus();
        UpdatePhase();
        UpdateCooldowns();
        base.Update();
    }

    public override void OnParried(Vector2 knockbackForce)
    {
        SetWeaponActive(false, 0);

        if (noStun) return;

        int stunOdds = Random.Range(0, 100);
        if (stunOdds < _currentStunRatio * 100)
        {
            ChangeState(new MurdererStunState(this, 2.0f));
            base.OnParried(knockbackForce);
            _currentStunRatio = stunRatio;
        }
        else
        {
            // 運悪くスタンしない状況が続くのを防ぐため、スタン確率を増加させる
            _currentStunRatio += stunRatioGrowRate;
        }
    }

    private void UpdatePhase()
    {
        float hpRatio = (float)Status.CurrentLife / Status.AdjustedMaxLife;
        if (hpRatio < phase3Threshold) CurrentPhase = 3;
        else if (hpRatio < phase2Threshold) CurrentPhase = 2;
        else CurrentPhase = 1;
    }

    private void UpdateCooldowns()
    {
        for (int i = 0; i < _currentCooldowns.Length; i++)
        {
            if (_currentCooldowns[i] > 0) _currentCooldowns[i] -= Time.deltaTime;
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

    public void SetStunRatio(float ratio)
    {
        _currentStunRatio = ratio;
    }

    public void SetNoStun(bool noStun)
    {
        this.noStun = noStun;
    }

    public void SetRushHitboxActive(bool isActive, int damage)
    {
        if (_rushHitbox != null)
        {
            _rushHitbox.SetDamage(damage);
            _rushHitbox.gameObject.SetActive(isActive);
        }
    }

    private void OnEliteDeath()
    {
        ChangeState(new MurdererEliteDeadState(this));
    }

    public Transform RotationPivot => _rotationPivot;

    public void PlayLoopSound(AudioClip clip, float volume = 1.0f)
    {
        if (_loopAudioSource == null || clip == null) return;

        // 再生の途切れを防ぐため、既に同じクリップが再生中の場合は音量だけ更新して継続する
        if (_loopAudioSource.clip == clip && _loopAudioSource.isPlaying)
        {
            _loopAudioSource.volume = volume;
            return;
        }

        _loopAudioSource.clip = clip;
        _loopAudioSource.volume = volume;
        _loopAudioSource.Play();
    }

    public void StopLoopSound()
    {
        if (_loopAudioSource != null)
        {
            _loopAudioSource.Stop();
            _loopAudioSource.clip = null;
        }
    }

    protected override void ApplyDifficultySettings()
    {
        moveSpeed = baseMoveSpeed;
        meleeRange = baseMeleeRange;
        attackFootPower = baseAttackFootPower;

        switch (DifficultyManager.Instance.CurrentDifficulty)
        {
            case DifficultyManager.DifficultyLevel.Easy:
                moveSpeed = baseMoveSpeed * 0.75f;
                meleeRange = baseMeleeRange * 0.5f;
                attackFootPower = baseAttackFootPower * 0.5f;
                break;
            case DifficultyManager.DifficultyLevel.Normal:
                break;
            case DifficultyManager.DifficultyLevel.Hard:
                moveSpeed = baseMoveSpeed * 1.5f;
                meleeRange = baseMeleeRange * 1.25f;
                attackFootPower = baseAttackFootPower * 2f;
                break;
        }
    }
}
