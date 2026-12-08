using UnityEngine;
using Cysharp.Threading.Tasks;

public class ErrorHandState : S_EnemyState
{
    protected ErrorHandController mController;
    public ErrorHandState(ErrorHandController controller) : base(controller)
    {
        mController = controller as ErrorHandController;
    }
}

public class ErrorHandIdleState : ErrorHandState
{
    private float _timer;
    public ErrorHandIdleState(ErrorHandController core) : base(core) { }

    public override void Enter()
    {
        mController.Rb.linearVelocity = Vector2.zero;
        _timer = 0f;
    }

    public override void Update()
    {
        _timer += Time.deltaTime;

        if (mController.target != null && Vector2.Distance(mController.transform.position, mController.target.position) <= mController.searchRange)
        {
            mController.ChangeState(new ErrorHandChaseState(mController));
            return;
        }

        if (_timer > 2.0f)
        {
            _timer = 0f;
        }
    }
}

public class ErrorHandChaseState : ErrorHandState
{
    private float _time;

    public ErrorHandChaseState(ErrorHandController core) : base(core) { }

    public override void Enter()
    {
        _time = 0f;
    }

    public override void Update()
    {
        if (mController.target == null)
        {
            mController.ChangeState(new ErrorHandIdleState(mController));
            return;

        }

        float dist = Vector2.Distance(mController.transform.position, mController.target.position);

        if (dist <= mController.attackRange)
        {
            mController.ChangeState(new ErrorHandAttackState(mController));
            return;
        }

        Vector2 dir = (mController.target.position - mController.transform.position).normalized;
        Vector2 perp = new Vector2(-dir.y, dir.x);

        _time += Time.deltaTime;
        float wobble = Mathf.Sin(_time * mController.wobbleFrequency) * mController.wobbleAmplitude;

        Vector2 velocity = dir * mController.movementSpeed + perp * wobble;
        mController.Rb.linearVelocity = velocity;
        mController.ForceFacing(dir);
    }
}

public class ErrorHandAttackState : ErrorHandState
{
    public ErrorHandAttackState(ErrorHandController core) : base(core) { }

    public override void Enter()
    {
        mController.Rb.linearVelocity = Vector2.zero;
        AttackSequence().Forget();
    }

    private async UniTaskVoid AttackSequence()
    {
        var token = mController.GetCancellationTokenOnDestroy();

        Vector2 dir = Vector2.zero;
        if (mController.target != null)
            dir = (mController.target.position - mController.transform.position).normalized;

        mController.ForceFacing(dir);

        await UniTask.Delay(300, cancellationToken: token);

        mController.Anim.SetTrigger("Attack");
        if (mController.lungeSound != null) AudioManager.Instance.PlaySE(mController.lungeSound);

        mController.Rb.linearVelocity = dir * mController.lungeSpeed;

        float attackDuration = 0.5f;
        float timer = 0f;
        bool hitActive = false;

        while (timer < attackDuration)
        {
            timer += Time.deltaTime;

            if (timer > 0.1f && timer < 0.4f)
            {
                if (!hitActive)
                {
                    mController.SetWeaponActive(true, mController.Status.GetScaledDamage(mController.meleeDamage));
                    hitActive = true;
                }
            }
            else
            {
                if (hitActive)
                {
                    mController.SetWeaponActive(false, 0);
                    hitActive = false;
                }
            }

            if (timer > 0.2f)
            {
                mController.Rb.linearVelocity = Vector2.Lerp(mController.Rb.linearVelocity, Vector2.zero, Time.deltaTime * 5f);
            }

            await UniTask.Yield(PlayerLoopTiming.FixedUpdate, cancellationToken: token);
        }

        mController.SetWeaponActive(false, 0);
        mController.Rb.linearVelocity = Vector2.zero;

        await UniTask.Delay(500, cancellationToken: token);

        mController.ChangeState(new ErrorHandIdleState(mController));
    }

    public override void Exit()
    {
        mController.SetWeaponActive(false, 0);
    }
}

public class ErrorHandStunState : ErrorHandState
{
    private float _duration;
    public ErrorHandStunState(ErrorHandController core, float duration) : base(core) { _duration = duration; }
    public override void Enter() { mController.SetWeaponActive(false, 0); }
    public override void Update()
    {
        _duration -= Time.deltaTime;
        mController.Rb.linearVelocity = Vector2.zero;
        if (_duration <= 0) mController.ChangeState(new ErrorHandIdleState(mController));
    }
}
