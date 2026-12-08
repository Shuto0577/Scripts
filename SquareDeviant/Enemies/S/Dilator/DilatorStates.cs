using UnityEngine;

public abstract class DilatorState : S_EnemyState
{
    protected DilatorController dilator;
    public DilatorState(DilatorController controller) : base(controller)
    {
        dilator = controller;
    }
}

public class DilatorMoveState : DilatorState
{
    private float _timer;

    public DilatorMoveState(DilatorController controller) : base(controller) { }

    public override void Enter()
    {
        _timer = 0f;
        dilator.SetScale(1.0f);
        dilator.SetDashing(false);
    }

    public override void Update()
    {
        if (dilator.target == null) return;

        _timer += Time.deltaTime;
        if (_timer >= dilator.moveDuration)
        {
            dilator.ChangeState(new DilatorWaitState(dilator));
            return;
        }

        Vector2 toPlayer = dilator.target.position - dilator.transform.position;
        float dist = toPlayer.magnitude;
        Vector2 moveDir;

        if (dist < dilator.keepDistance)
        {
            moveDir = -toPlayer.normalized;
        }
        else
        {
            moveDir = Vector2.zero;
        }

        moveDir = AvoidEdges(moveDir);

        dilator.Rb.linearVelocity = moveDir * dilator.moveSpeed;
        dilator.ForceFacing(moveDir);
    }

    private Vector2 AvoidEdges(Vector2 currentDir)
    {
        Vector2 pos = dilator.transform.position;
        float margin = 1.5f;
        Vector2 avoidDir = Vector2.zero;

        if (pos.x < dilator.minScreenX + margin) avoidDir.x = 1;
        else if (pos.x > dilator.maxScreenX - margin) avoidDir.x = -1;

        if (pos.y < dilator.minScreenY + margin) avoidDir.y = 1;
        else if (pos.y > dilator.maxScreenY - margin) avoidDir.y = -1;

        if (avoidDir != Vector2.zero)
        {
            // 斜め移動させることで「端を沿う」のを防ぐ
            return (currentDir + avoidDir).normalized;
        }

        return currentDir;
    }
}

public class DilatorWaitState : DilatorState
{
    private float _timer;

    public DilatorWaitState(DilatorController controller) : base(controller) { }

    public override void Enter()
    {
        _timer = 0f;
        dilator.Rb.linearVelocity = Vector2.zero;
    }

    public override void Update()
    {
        _timer += Time.deltaTime;
        float progress = Mathf.Clamp01(_timer / dilator.enlargeDuration);

        dilator.SetScale(Mathf.Lerp(1.0f, dilator.targetScale, progress));

        if (_timer >= dilator.enlargeDuration)
        {
            dilator.ChangeState(new DilatorDashState(dilator));
        }
    }
}

public class DilatorDashState : DilatorState
{
    private Vector2 _dashDir;

    public DilatorDashState(DilatorController controller) : base(controller) { }

    public override void Enter()
    {
        dilator.SetDashing(true);

        if (dilator.target != null)
        {
            _dashDir = (dilator.target.position - dilator.transform.position).normalized;
        }
        else
        {
            _dashDir = dilator.GetFacingVector();
        }

        dilator.Rb.linearVelocity = _dashDir * dilator.dashSpeed;
        dilator.ForceFacing(_dashDir);

        dilator.SetWeaponActive(true, dilator.Status.GetScaledDamage(dilator.dashDamage));
    }

    public override void Exit()
    {
        dilator.SetWeaponActive(false, 0);
        dilator.SetDashing(false);
    }
}
