using UnityEngine;

public class SwordBaseState : S_EnemyState
{
    protected MM_SwordController mController;

    public SwordBaseState(MM_SwordController controller) : base(controller)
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

public class SwordIdleState : SwordBaseState
{
    public SwordIdleState(MM_SwordController core) : base(core) { }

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
            if (mController is CC_SwordController)
            {
                mController.ChangeState(new SwordChaseState(mController));
            }
            else
            {
                mController.ChangeState(new SwordObserveState(mController));
            }
        }
    }
}

public class SwordObserveState : SwordBaseState
{
    private float _observeTimer;
    private int _tactics;

    private float minObserveTime = 1.5f;
    private float maxObserveTime = 3.0f;

    public SwordObserveState(MM_SwordController core) : base(core) { }

    public override void Enter()
    {
        if (DifficultyManager.Instance != null)
        {
            switch (DifficultyManager.Instance.CurrentDifficulty)
            {
                case DifficultyManager.DifficultyLevel.Easy:
                    minObserveTime = 2.5f;
                    maxObserveTime = 4.0f;
                    break;
                case DifficultyManager.DifficultyLevel.Normal:
                    minObserveTime = 1.5f;
                    maxObserveTime = 3.0f;
                    break;
                case DifficultyManager.DifficultyLevel.Hard:
                    minObserveTime = 0.5f;
                    maxObserveTime = 1.0f;
                    break;
            }
        }

        Debug.Log("minObserveTime: " + minObserveTime);
        Debug.Log("maxObserveTime: " + maxObserveTime);

        _observeTimer = Random.Range(minObserveTime, maxObserveTime);
        _tactics = Random.Range(0, 2);

        // 物理挙動と自動回転が干渉してガクガクするのを防ぐため、明示的なFaceTargetのみを使用する
        mController.ShouldAutoFacing = false;
    }

    public override void Update()
    {
        FaceTarget();

        if (mController.target == null) return;

        _observeTimer -= Time.deltaTime;

        if (_observeTimer <= 0f)
        {
            mController.ChangeState(new SwordChaseState(mController));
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
            if (DifficultyManager.Instance != null && (DifficultyManager.Instance.CurrentDifficulty == DifficultyManager.DifficultyLevel.Easy
                || DifficultyManager.Instance.CurrentDifficulty == DifficultyManager.DifficultyLevel.Normal)) return;

            desiredDir = -dir;
            currentSpeed = 10f;
        }
        else if (dist > keepDistMax)
        {
            Vector2 circleDir = (_tactics == 0) ? new Vector2(-dir.y, dir.x) : new Vector2(dir.y, -dir.x);
            desiredDir = (dir + circleDir).normalized;
            currentSpeed *= 0.5f;
        }
        else
        {
            desiredDir = (_tactics == 0) ? new Vector2(-dir.y, dir.x) : new Vector2(dir.y, -dir.x);
            currentSpeed *= 0.6f;
        }

        mController.Rb.linearVelocity = mController.GetAvoidanceVelocity(desiredDir, currentSpeed);
    }
}

public class SwordChaseState : SwordBaseState
{
    public SwordChaseState(MM_SwordController core) : base(core) { }

    public override void Enter()
    {
        mController.ShouldAutoFacing = false;
    }

    public override void Update()
    {
        if (controller.target == null) return;

        FaceTarget();

        float dist = Vector2.Distance(controller.transform.position, controller.target.position);

        // 攻撃の空振りを防ぐため、確実に攻撃範囲内に入ってから移行する
        if (dist <= mController.meleeRange)
        {
            mController.ChangeState(new SwordAttackState(mController, 1));
        }
    }

    public override void FixedUpdate()
    {
        if (mController.target == null) return;

        Vector2 dir = (mController.target.position - mController.transform.position).normalized;
        mController.Rb.linearVelocity = mController.GetAvoidanceVelocity(dir, mController.Status.Data.moveSpeed);
    }
}

public class SwordAttackState : SwordBaseState
{
    private int _comboIndex;
    private float _timer;
    private float _attackDuration = 0.4f;
    private float _hitboxStart = 0.2f;
    private float _hitboxEnd = 0.25f;
    private bool _nextComboQueued = false;

    public SwordAttackState(MM_SwordController core, int comboIndex) : base(core)
    {
        _comboIndex = comboIndex;
    }

    public override void Enter()
    {
        mController.Rb.linearVelocity = Vector2.zero;
        _timer = 0f;

        mController.Anim.SetInteger("comboIndex", _comboIndex);
        mController.Anim.SetTrigger("Attack");

        if (mController.meleeAttackSound != null)
        {
            AudioManager.Instance.Pitch(Random.Range(0.9f, 1.1f));
            AudioManager.Instance.PlaySE(mController.meleeAttackSound);
        }

        _nextComboQueued = false;
    }

    public override void Update()
    {
        if (mController.target == null) return;
        float dist = Vector2.Distance(mController.transform.position, mController.target.position);

        _timer += Time.deltaTime;

        if (_timer >= _hitboxStart && _timer < _hitboxEnd)
        {
            int damage = mController.Status.AdjustedAttackPower * _comboIndex;
            mController.SetWeaponActive(true, damage);
        }
        else
        {
            mController.SetWeaponActive(false, 0);
        }

        if (!_nextComboQueued && _timer > _attackDuration * 0.5f && dist <= mController.meleeRange)
        {
            _nextComboQueued = true;
        }

        if (_timer >= _attackDuration)
        {
            if (_nextComboQueued && _comboIndex < 2)
            {
                mController.ChangeState(new SwordAttackState(mController, _comboIndex + 1));
            }
            else
            {
                if (mController is CC_SwordController)
                {
                    mController.ChangeState(new SwordChaseState(mController));
                }
                else
                {
                    mController.ChangeState(new SwordIdleState(mController));
                }
            }
        }
    }

    public override void Exit()
    {
        mController.SetWeaponActive(false, 0);
        mController.Anim.SetInteger("comboIndex", 0);
    }
}

public class SwordStunState : SwordBaseState
{
    private float _duration;
    private float _timer;

    public SwordStunState(MM_SwordController core, float duration) : base(core)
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
            mController.ChangeState(new SwordChaseState(mController));
        }
    }
}
