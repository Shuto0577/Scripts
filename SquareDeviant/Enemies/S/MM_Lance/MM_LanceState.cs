using UnityEngine;

public class LanceBaseState : S_EnemyState
{
    protected MM_LanceController mController;

    public LanceBaseState(MM_LanceController controller) : base(controller)
    {
        mController = controller;
    }
}

public class LanceIdleState : LanceBaseState
{
    public LanceIdleState(MM_LanceController core) : base(core) { }

    public override void Enter()
    {
        mController.Rb.linearVelocity = Vector2.zero;
    }

    public override void Update()
    {
        if (mController.target == null) return;

        float dist = Vector2.Distance(mController.transform.position, mController.target.position);
        if (dist < mController.detectRange)
        {
            mController.ChangeState(new LanceChaseState(mController));
        }
    }
}

public class LanceChaseState : LanceBaseState
{
    private int _searchDir;
    private static readonly int _wallMask = LayerMask.GetMask("EdgeWall", "Wall", "DestructiveObject");

    public LanceChaseState(MM_LanceController core) : base(core) { }

    public override void Enter()
    {
        _searchDir = Random.value > 0.5f ? 1 : -1;
    }

    public override void Update()
    {
        if (controller.target == null) return;

        float dist = Vector2.Distance(controller.transform.position, controller.target.position);

        Vector2 pos = mController.transform.position;
        Vector2 targetPos = mController.target.position;
        Vector2 dir = (targetPos - pos).normalized;
        RaycastHit2D hit = Physics2D.Raycast(pos, dir, dist, _wallMask);
        bool hasLOS = (hit.collider == null);

        if (dist <= mController.meleeRange && hasLOS)
        {
            mController.ChangeState(new LanceAttackState(mController));
            return;
        }

        mController.ForceFacing(dir);
    }

    public override void FixedUpdate()
    {
        if (mController.target == null) return;

        Vector2 pos = mController.transform.position;
        Vector2 targetPos = mController.target.position;
        Vector2 dir = (targetPos - pos).normalized;
        float dist = Vector2.Distance(pos, targetPos);

        RaycastHit2D hit = Physics2D.Raycast(pos, dir, dist, _wallMask);
        bool hasLOS = (hit.collider == null);

        Vector2 desiredDir;

        if (!hasLOS)
        {
            Vector2 normal = hit.normal;
            if (normal == Vector2.zero) normal = -dir;
            desiredDir = new Vector2(-normal.y * _searchDir, normal.x * _searchDir).normalized;
        }
        else
        {
            desiredDir = dist > mController.meleeRange ? dir : Vector2.zero;
        }

        mController.Rb.linearVelocity = mController.GetAvoidanceVelocity(desiredDir, mController.Status.Data.moveSpeed);
    }
}


public class LanceAttackState : LanceBaseState
{
    private float _timer;

    private const float BackstepDuration = 0.2f;
    private const float WindupDuration = 0.15f;
    private const float AttackDuration = 0.25f;
    private const float RecoverDuration = 0.25f;
    private const float TotalDuration = BackstepDuration + WindupDuration + AttackDuration + RecoverDuration;

    private Vector2 _attackDir;
    private Vector2 _backDir;
    private bool _windupTriggered = false;
    private bool _attackTriggered = false;
    private bool _idleTriggered = false;

    public LanceAttackState(MM_LanceController core) : base(core) { }

    public override void Enter()
    {
        _timer = 0f;
        _windupTriggered = false;
        _attackTriggered = false;
        _idleTriggered = false;

        mController.Rb.linearVelocity = Vector2.zero;

        if (mController.target != null)
        {
            _attackDir = (mController.target.position - mController.transform.position).normalized;
            _backDir = -_attackDir;
        }
        else
        {
            _attackDir = mController.transform.up;
            _backDir = -mController.transform.up;
        }

        if (mController.target != null)
        {
            float dist = Vector2.Distance(mController.transform.position, mController.target.position);
            int wallMask = LayerMask.GetMask("EdgeWall", "Wall");
            RaycastHit2D wallHit = Physics2D.Raycast(mController.transform.position, _attackDir, dist, wallMask);
            if (wallHit.collider != null)
            {
                mController.ChangeState(new LanceChaseState(mController));
                return;
            }
        }

        // 攻撃中はHandleFacing()の自動呼び出しを停止（velocity基準で向きが上書きされるのを防ぐ）
        mController.ShouldAutoFacing = false;
        mController.ForceFacing(_attackDir);

        if (mController.meleeAttackSound != null)
        {
            AudioManager.Instance.Pitch(Random.Range(0.9f, 1.1f));
            AudioManager.Instance.PlaySE(mController.meleeAttackSound);
        }

        mController.IgnorePlayerCollision(true);
    }

    public override void Update()
    {
        _timer += Time.deltaTime;

        if (_timer < BackstepDuration)
        {
            float t = _timer / BackstepDuration;
            float backspeed = Mathf.Lerp(mController.Status.Data.moveSpeed * 1.5f, 0f, t);
            mController.Rb.linearVelocity = _backDir * backspeed;
            mController.SetWeaponActive(false, 0);

            // （HandleFacing はvelocityベースで動くため、velocity設定後に呼ぶことで確実に上書きできる）
            mController.ForceFacing(_attackDir);

            if (!_windupTriggered)
            {
                _windupTriggered = true;
                mController.Anim.Play("Ready");
            }
        }
        else if (_timer < BackstepDuration + WindupDuration)
        {
            mController.Rb.linearVelocity = Vector2.zero;
            mController.SetWeaponActive(false, 0);
        }
        else if (_timer < BackstepDuration + WindupDuration + AttackDuration)
        {
            mController.Rb.linearVelocity = _attackDir * mController.attackFootPower;
            mController.SetWeaponActive(true, mController.Status.AdjustedAttackPower);

            if (!_attackTriggered)
            {
                _attackTriggered = true;
                mController.Anim.Play("Attack");
            }
        }
        else if (_timer < TotalDuration)
        {
            mController.Rb.linearVelocity = Vector2.Lerp(
                mController.Rb.linearVelocity, Vector2.zero, Time.deltaTime * 10f);
            mController.SetWeaponActive(false, 0);
            if (!_idleTriggered)
            {
                _idleTriggered = true;
                mController.Anim.Play("Idle");
            }
        }
        else
        {
            mController.ChangeState(new LanceChaseState(mController));
        }
    }

    public override void Exit()
    {
        mController.SetWeaponActive(false, 0);
        mController.ShouldAutoFacing = true;
        mController.IgnorePlayerCollision(false);
        // パリィやその他の割り込みでやってきたときにアニメが残るのを防ぐ
        mController.Anim.Play("Idle");
    }
}

public class LanceStunState : LanceBaseState
{
    private float _duration;
    private float _timer;

    public LanceStunState(MM_LanceController core, float duration) : base(core)
    {
        _duration = duration;
    }

    public override void Enter()
    {
        mController.SetWeaponActive(false, 0);
        _timer = 0f;
    }

    public override void Update()
    {
        _timer += Time.deltaTime;
        mController.Rb.linearVelocity = Vector2.Lerp(mController.Rb.linearVelocity, Vector2.zero, Time.deltaTime * 5f);

        if (_timer >= _duration)
        {
            mController.ChangeState(new LanceChaseState(mController));
        }
    }
}
