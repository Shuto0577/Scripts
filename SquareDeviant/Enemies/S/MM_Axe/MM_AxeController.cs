using UnityEngine;

public class MM_AxeController : S_EnemyBaseController
{
    [Header("近接設定")]
    public AudioClip meleeAttackSound;
    public float detectRange = 10f;
    public float baseMeleeRange = 2f;
    public float baseAttackFootPower = 2.5f;
    public GameObject throwAxe;
    public float throwRange = 5f;
    public float baseThrowCoolDown = 3f;
    public float baseThrowSpeed = 10f;

    [HideInInspector] public float meleeRange;
    [HideInInspector] public float attackFootPower;
    [HideInInspector] public float throwCoolDown;
    [HideInInspector] public float throwSpeed;

    [Header("スタン設定")]
    public float stunRatio = 0.3f;
    public float stunRatioGrowRate = 0.1f;
    private float _currentStunRatio;

    protected override void Start()
    {
        base.Start();
        _currentStunRatio = stunRatio;
    }

    protected override void SetInitialState()
    {
        ChangeState(new AxeIdleState(this));
    }

    public void OnMeleeHit()
    {
    }

    public override void OnParried(Vector2 knockbackForce)
    {
        SetWeaponActive(false, 0);
        int stunOdds = Random.Range(0, 100);
        if (stunOdds < _currentStunRatio * 100)
        {
            ChangeState(new AxeStunState(this, 2.0f));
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

    public void WeaponHide(bool hide)
    {
        if (hide)
        {
            _weaponSprite.color = new Color(1f, 1f, 1f, 0f);
        }
        else
        {
            _weaponSprite.color = new Color(1f, 1f, 1f, 1f);
        }
    }

    protected override void ApplyDifficultySettings()
    {
        meleeRange = baseMeleeRange;
        attackFootPower = baseAttackFootPower;
        throwCoolDown = baseThrowCoolDown;
        throwSpeed = baseThrowSpeed;

        switch (DifficultyManager.Instance.CurrentDifficulty)
        {
            case DifficultyManager.DifficultyLevel.Easy:
                meleeRange = baseMeleeRange * 0.75f;
                attackFootPower = baseAttackFootPower * 0f;
                throwCoolDown = baseThrowCoolDown * 1.5f;
                throwSpeed = baseThrowSpeed * 0.75f;
                break;
            case DifficultyManager.DifficultyLevel.Normal:
                break;
            case DifficultyManager.DifficultyLevel.Hard:
                meleeRange = baseMeleeRange * 1.25f;
                attackFootPower = baseAttackFootPower * 4f;
                throwCoolDown = baseThrowCoolDown * 0.5f;
                throwSpeed = baseThrowSpeed * 1.25f;
                break;
        }
    }
}
