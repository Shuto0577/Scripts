using UnityEngine;

public class MM_SwordController : S_EnemyBaseController
{
    [Header("近接設定")]
    public AudioClip meleeAttackSound;
    public float detectRange = 10f;
    public float meleeRange = 2f;

    protected override void OnEnable()
    {
        base.OnEnable();

        SetWeaponActive(false, 0);
        if (Anim != null)
        {
            Anim.SetInteger("comboIndex", 0);
            Anim.Rebind();
            Anim.Update(0f);
        }
    }

    protected override void Start()
    {
        base.Start();
    }

    protected override void SetInitialState()
    {
        ChangeState(new SwordIdleState(this));
    }

    public void OnMeleeHit()
    {
    }

    public override void OnParried(Vector2 knockbackForce)
    {
        if (Status.CurrentLife <= 0 || Status.manualDeath) return;

        SetWeaponActive(false, 0);
        ChangeState(new SwordStunState(this, 2.0f));
        base.OnParried(knockbackForce);
    }
}
