using UnityEngine;
using Cysharp.Threading.Tasks;

[RequireComponent(typeof(Rigidbody2D))]
[RequireComponent(typeof(EnemyStatus))]
public class AssassinController : S_EnemyBaseController
{
    [Header("Assassin 設定")]
    public float movementSpeed = 6.0f;
    public float dashSpeed = 15.0f;

    [Header("フェーズ設定")]
    [Tooltip("Phase 2 Start Ratio (N2/S2 unlock)")] public float phase2Threshold = 0.7f;
    [Tooltip("Phase 3 Start Ratio (N3/S3 unlock)")] public float phase3Threshold = 0.4f;

    [Header("攻撃 - 近接")]
    public float meleeRange = 1.5f;
    public int meleeDamage = 15;
    public float meleeAttackDuration = 0.3f;
    public AudioClip meleeSound;
    public GameObject weaponTrail;

    [Header("攻撃 - 投擲 (N2)")]
    public GameObject swordProjectilePrefab;
    public float throwRange = 8.0f;
    public float throwSpeed = 15.0f;
    public int throwDamage = 10;
    public AudioClip throwSound;

    [Header("攻撃 - ダッシュ斬り (S1)")]
    public float s1DashDist = 8.0f;

    [Header("攻撃 - 奇襲 (S2)")]
    public GameObject screenDarkenPrefab;
    public AudioClip ambushSound;

    [Header("攻撃 - パリィゲーム (S3)")]
    public GameObject parryCirclePrefab;
    public GameObject parryEffectPrefab;
    public GameObject parryMarkerPrefab;
    public float parryRushSpeed = 20f;

    [Header("必殺技")]
    public GameObject clonePrefab;
    public AudioClip ultDashSound;

    [Header("エフェクトデータ")]
    [SerializeField] public EffectDataSO explosionEffect;

    public int CurrentPhase { get; private set; } = 1;
    private float _lastS2Time = -999f;
    public float s2Cooldown = 15.0f;

    protected override void Start()
    {
        base.Start();
    }

    protected override void SetInitialState()
    {
        ChangeState(new AssassinMeleeChaseState(this));
    }

    protected override void Update()
    {
        base.Update();
        CheckPhaseUpdate();
    }

    private void CheckPhaseUpdate()
    {
        if (Status == null) return;
        float ratio = (float)Status.CurrentLife / Status.AdjustedMaxLife;

        if (CurrentPhase == 1 && ratio <= phase2Threshold)
        {
            CurrentPhase = 2;
            OnPhaseChange(2);
        }
        else if (CurrentPhase == 2 && ratio <= phase3Threshold)
        {
            CurrentPhase = 3;
            OnPhaseChange(3);
        }
    }

    private void OnPhaseChange(int phase)
    {
        Debug.Log($"Assassin Phase {phase} Start!");
    }

    public override void OnParried(Vector2 knockbackForce)
    {
        ChangeState(new AssassinStunState(this, 1.0f));
        base.OnParried(knockbackForce);
    }

    private GameObject _darkenInstance;
    public void SetScreenDarken(bool active)
    {
        if (active)
        {
            if (_darkenInstance == null && screenDarkenPrefab != null)
            {
                _darkenInstance = Instantiate(screenDarkenPrefab);
            }
            if (_darkenInstance != null) _darkenInstance.SetActive(true);
        }
        else
        {
            if (_darkenInstance != null) _darkenInstance.SetActive(false);
        }
    }

    public bool CanUseS2()
    {
        return CurrentPhase >= 2 && Time.time - _lastS2Time > s2Cooldown;
    }

    public void MarkS2Used()
    {
        _lastS2Time = Time.time;
    }

    public bool CanUseUltimate()
    {
        if (Status.rank == EnemyRank.Elite) return false;
        return Status.IsSpecialReady;
    }
}
