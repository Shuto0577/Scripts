using UnityEngine;

public class AxeBaseState : S_EnemyState
{
    protected MM_AxeController mController;

    public AxeBaseState(MM_AxeController controller) : base(controller)
    {
        mController = controller;
    }

    protected void FaceTarget()
    {
        if (mController.target == null) return;
        Vector2 toPlayer = mController.target.position - mController.transform.position;
        mController.ForceFacing(toPlayer);
    }
}

public class AxeIdleState : AxeBaseState
{
    private float _throwTimer = 0f;

    public AxeIdleState(MM_AxeController core) : base(core) { }
    public AxeIdleState(MM_AxeController core, float throwCooldownRemaining) : base(core)
    {
        // Chase/Attack から戻ったときにクールダウンを引き継ぐ
        _throwTimer = throwCooldownRemaining;
    }

    public override void Enter()
    {
        mController.Rb.linearVelocity = Vector2.zero;
        mController.ShouldAutoFacing = true;
    }

    public override void Update()
    {




        if (mController.target == null) return;
        float dist = Vector2.Distance(mController.transform.position, mController.target.position);

        if (dist < mController.detectRange)
        {
            mController.ChangeState(new AxeObserveState(mController, _throwTimer));
        }
    }
}

public class AxeObserveState : AxeBaseState
{
    private float _observeTimer;
    private int _tactics;
    private float _throwTimer;

    public AxeObserveState(MM_AxeController core, float throwTimer) : base(core)
    {
        _throwTimer = throwTimer;
    }

    public override void Enter()
    {
        _observeTimer = Random.Range(1.5f, 3.0f);
        _tactics = Random.Range(0, 2);
        mController.ShouldAutoFacing = false;
    }

    public override void Update()
    {
        FaceTarget();
        if (mController.target == null) return;

        float dist = Vector2.Distance(mController.transform.position, mController.target.position);
        bool hasLOS = mController.HasLineOfSight(mController.target);
        _observeTimer -= Time.deltaTime;
        _throwTimer -= Time.deltaTime;

        if (hasLOS && _throwTimer <= 0f && dist > mController.throwRange)
        {
            mController.ChangeState(new AxeThrowState(mController));
            return;
        }

        if (dist <= mController.meleeRange)
        {
            mController.ChangeState(new AxeAttackState(mController));
            return;
        }

        if (_observeTimer <= 0f)
        {
            mController.ChangeState(new AxeChaseState(mController, _throwTimer));
        }
    }

    public override void FixedUpdate()
    {
        if (mController.target == null) return;
        Vector2 toPlayer = mController.target.position - mController.transform.position;
        float dist = toPlayer.magnitude;
        Vector2 dir = toPlayer.normalized;
        Vector2 desiredDir = Vector2.zero;
        float currentSpeed = mController.Status.Data.moveSpeed;

        float keepDistMin = mController.meleeRange * 2.0f;
        float keepDistMax = mController.meleeRange * 3.0f;

        if (dist < keepDistMin)
        {
            desiredDir = -dir;
            currentSpeed = 7.5f;
        }
        else if (dist > keepDistMax)
        {
            Vector2 circleDir = (_tactics == 0) ? new Vector2(-dir.y, dir.x) : new Vector2(dir.y, -dir.x);
            desiredDir = (dir + circleDir).normalized;
            currentSpeed *= 0.7f;
        }
        else
        {
            desiredDir = (_tactics == 0) ? new Vector2(-dir.y, dir.x) : new Vector2(dir.y, -dir.x);
            currentSpeed *= 0.6f;
        }

        mController.Rb.linearVelocity = mController.GetAvoidanceVelocity(desiredDir, currentSpeed);
    }
}

public class AxeChaseState : AxeBaseState
{
    private float _throwTimer;

    public AxeChaseState(MM_AxeController core) : base(core) { }
    public AxeChaseState(MM_AxeController core, float throwCooldownRemaining) : base(core)
    {
        _throwTimer = throwCooldownRemaining;
    }

    public override void Enter()
    {
        mController.ShouldAutoFacing = false;
    }

    public override void Update()
    {




        FaceTarget();
        if (mController.target == null) return;
        float dist = Vector2.Distance(mController.transform.position, mController.target.position);
        bool hasLOS = mController.HasLineOfSight(mController.target);

        _throwTimer -= Time.deltaTime;

        if (hasLOS && _throwTimer <= 0f && dist > mController.throwRange)
        {
            mController.ChangeState(new AxeThrowState(mController));
            return;
        }

        if (dist <= mController.meleeRange)
        {
            mController.ChangeState(new AxeAttackState(mController));
        }
    }

    public override void FixedUpdate()
    {
        if (mController.target == null) return;
        Vector2 dir = (mController.target.position - mController.transform.position).normalized;
        mController.Rb.linearVelocity = mController.GetAvoidanceVelocity(dir, mController.Status.Data.moveSpeed * 1.5f);
    }
}

public class AxeAttackState : AxeBaseState
{
    private float _timer;

    private const float WindupDuration = 0.2f;
    private const float AttackDuration = 0.25f;
    private const float RecoverDuration = 0.2f;
    private const float TotalDuration = WindupDuration + AttackDuration + RecoverDuration;

    private const float HitboxStartRatio = WindupDuration;
    private const float HitboxEndRatio = WindupDuration + AttackDuration;

    private Vector2 _dashDir;

    public AxeAttackState(MM_AxeController core) : base(core) { }

    public override void Enter()
    {
        _timer = 0f;
        mController.Rb.linearVelocity = Vector2.zero;

        if (mController.target != null)
            _dashDir = (mController.target.position - mController.transform.position).normalized;
        else
            _dashDir = mController.transform.up;

        mController.Anim.SetTrigger("Attack");

        if (mController.meleeAttackSound != null)
        {
            AudioManager.Instance.Pitch(Random.Range(0.9f, 1.1f));
            AudioManager.Instance.PlaySE(mController.meleeAttackSound);
        }
    }

    public override void Update()
    {
        _timer += Time.deltaTime;

        if (_timer < WindupDuration)
        {
            mController.Rb.linearVelocity = Vector2.zero;
            mController.SetWeaponActive(false, 0);
        }
        else if (_timer < WindupDuration + AttackDuration)
        {
            mController.Rb.linearVelocity = _dashDir * mController.attackFootPower;
            mController.SetWeaponActive(true, mController.Status.AdjustedAttackPower);
        }
        else if (_timer < TotalDuration)
        {
            mController.Rb.linearVelocity = Vector2.Lerp(
                mController.Rb.linearVelocity, Vector2.zero, Time.deltaTime * 8f);
            mController.SetWeaponActive(false, 0);
        }
        else
        {
            mController.ChangeState(new AxeChaseState(mController));
        }
    }

    public override void Exit()
    {
        mController.SetWeaponActive(false, 0);
    }
}

// --- Throw State（斧投げ：プレイヤー方向に向いてから投げる）---
public class AxeThrowState : AxeBaseState
{
    private float _timer;
    private const float AimDuration = 0.6f;
    private const float ThrowDuration = 0.2f;
    private bool _hasThrown = false;

    public AxeThrowState(MM_AxeController core) : base(core) { }

    public override void Enter()
    {
        _timer = 0f;
        _hasThrown = false;
        mController.Rb.linearVelocity = Vector2.zero;
        mController.Anim.SetTrigger("ThrowReady");
    }

    public override void Update()
    {
        if (mController.target == null)
        {
            mController.ChangeState(new AxeIdleState(mController));
            return;
        }

        _timer += Time.deltaTime;
        float dist = Vector2.Distance(mController.transform.position, mController.target.position);

        if (_timer < AimDuration)
        {
            Vector2 toTarget = (mController.target.position - mController.transform.position).normalized;
            float angle = Mathf.Atan2(toTarget.y, toTarget.x) * Mathf.Rad2Deg;
            mController.transform.rotation = Quaternion.Euler(0f, 0f, angle - 90f);
            return;
        }

        if (!_hasThrown)
        {
            mController.WeaponHide(true);
            _hasThrown = true;
            mController.Anim.SetTrigger("Throwed");
            ThrowAxe();
        }

        if (_timer >= AimDuration + ThrowDuration)
        {
            mController.WeaponHide(false);
            mController.ChangeState(new AxeIdleState(mController, mController.throwCoolDown));
        }
    }

    private void ThrowAxe()
    {
        if (mController.throwAxe == null || mController.target == null) return;

        Vector3 spawnPos = mController.transform.position;
        Vector2 dir = (mController.target.position - spawnPos).normalized;

        var go = ObjectPoolManager.Instance.GetObject(mController.throwAxe, spawnPos, Quaternion.identity);
        var bullet = go.GetComponent<BulletBase>();
        if (bullet != null)
        {
            bullet.Initialize(dir, mController.throwSpeed, mController.Status.AdjustedAttackPower * 2);
            bullet.useReflection = false;
            bullet.usePenetration = true;
        }

        var rb = go.GetComponent<Rigidbody2D>();
        if (rb != null)
        {
            rb.constraints = RigidbodyConstraints2D.None;
            rb.linearVelocity = dir * mController.throwSpeed;
            rb.angularVelocity = -360f * 5f;
        }
    }
}

public class AxeStunState : AxeBaseState
{
    private float _duration;
    private float _timer;

    public AxeStunState(MM_AxeController core, float duration) : base(core)
    {
        _duration = duration;
    }

    public override void Enter()
    {
        mController.SetWeaponActive(false, 0);
        mController.SetStunRatio(mController.stunRatio);
        _timer = 0f;
    }

    public override void Update()
    {
        _timer += Time.deltaTime;
        mController.Rb.linearVelocity = Vector2.Lerp(mController.Rb.linearVelocity, Vector2.zero, Time.deltaTime * 5f);

        if (_timer >= _duration)
        {
            mController.ChangeState(new AxeChaseState(mController));
        }
    }
}
