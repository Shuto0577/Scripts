using UnityEngine;

public class MM_LanceController : S_EnemyBaseController
{
    [Header("近接設定")]
    public AudioClip meleeAttackSound;
    public float detectRange = 20f;
    public float baseMeleeRange = 5f;
    public float baseAttackFootPower = 20f;

    [HideInInspector] public float meleeRange;
    [HideInInspector] public float attackFootPower;

    protected override void Start()
    {
        base.Start();
    }

    protected override void SetInitialState()
    {
        ChangeState(new LanceIdleState(this));
    }

    public void OnMeleeHit()
    {
    }

    public override void OnParried(Vector2 knockbackForce)
    {
        SetWeaponActive(false, 0);

        ChangeState(new LanceStunState(this, 2.0f));

        base.OnParried(knockbackForce);
    }

    protected override void ApplyDifficultySettings()
    {
        meleeRange = baseMeleeRange;
        attackFootPower = baseAttackFootPower;

        switch (DifficultyManager.Instance.CurrentDifficulty)
        {
            case DifficultyManager.DifficultyLevel.Easy:
                meleeRange = baseMeleeRange * 0.75f;
                attackFootPower = baseAttackFootPower * 0.75f;
                break;
            case DifficultyManager.DifficultyLevel.Normal:
                break;
            case DifficultyManager.DifficultyLevel.Hard:
                meleeRange = baseMeleeRange * 1.5f;
                attackFootPower = baseAttackFootPower * 1.5f;
                break;
        }
    }
}
