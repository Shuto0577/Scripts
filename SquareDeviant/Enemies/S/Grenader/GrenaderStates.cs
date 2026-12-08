using UnityEngine;

public abstract class GrenaderState : S_EnemyState
{
    protected GrenaderController grenader;
    public GrenaderState(GrenaderController controller) : base(controller)
    {
        grenader = controller as GrenaderController;
    }
}

public class GrenaderIdleState : GrenaderState
{
    private float _timer;
    private float _nextThrowTime;

    private float _moveTimer;
    private Vector2 _moveDir;

    public GrenaderIdleState(GrenaderController controller) : base(controller) { }

    public override void Enter()
    {
        _timer = 0f;
        _nextThrowTime = Random.Range(grenader.throwIntervalMin, grenader.throwIntervalMax);

        _moveTimer = 0f;
        UpdateMoveDir();
    }

    public override void Update()
    {
        _timer += Time.deltaTime;
        _moveTimer += Time.deltaTime;

        if (_moveTimer >= grenader.changeDirInterval)
        {
            _moveTimer = 0f;
            UpdateMoveDir();
        }

        grenader.Rb.linearVelocity = _moveDir * grenader.moveSpeed;
        grenader.HandleFacing();

        if (_timer >= _nextThrowTime)
        {
            grenader.ChangeState(new GrenaderThrowState(grenader));
        }
    }

    private void UpdateMoveDir()
    {
        Vector2 randomDir = Random.insideUnitCircle.normalized;

        if (grenader.target != null)
        {
            Vector2 toTarget = (grenader.target.position - grenader.transform.position).normalized;
            _moveDir = (randomDir * 0.7f + toTarget * 0.3f).normalized;
        }
        else
        {
            _moveDir = randomDir;
        }
    }
}

public class GrenaderThrowState : GrenaderState
{
    private float _timer;
    private float _preDelay = 0.5f;
    private bool _thrown;

    public GrenaderThrowState(GrenaderController controller) : base(controller) { }

    public override void Enter()
    {
        _timer = 0f;
        _thrown = false;
        grenader.Rb.linearVelocity = Vector2.zero;

        if (grenader.target != null)
        {
            Vector2 dir = (grenader.target.position - grenader.transform.position).normalized;
            grenader.ForceFacing(dir);
        }
    }

    public override void Update()
    {
        _timer += Time.deltaTime;

        if (!_thrown && _timer >= _preDelay)
        {
            ThrowBomb();
            _thrown = true;
        }

        if (_timer >= _preDelay + 0.5f)
        {
            grenader.ChangeState(new GrenaderIdleState(grenader));
        }
    }

    private void ThrowBomb()
    {
        if (grenader.bombPrefab == null || grenader.target == null) return;

        GameObject bomb = ObjectPoolManager.Instance.GetObject(grenader.bombPrefab, grenader.transform.position, Quaternion.identity);
        var be = bomb.GetComponent<BulletExploder>();

        Vector2 dir = (grenader.target.position - grenader.transform.position).normalized;

        if (be != null)
        {
            be.GetComponent<Rigidbody2D>().linearVelocity = dir * grenader.throwForce;
            be.Setting(amount: 0, speed: 0, gravity: false, reflection: true, penetration: true, bounceAmount: 3);
            be.Initialize(dir, grenader.throwForce, grenader.Status.AdjustedAttackPower);
        }
    }
}

public class GrenaderStunState : GrenaderState
{
    private float _duration;
    private float _timer;

    public GrenaderStunState(GrenaderController controller, float duration) : base(controller)
    {
        _duration = duration;
    }

    public override void Enter()
    {
        _timer = 0f;
    }

    public override void Update()
    {
        _timer += Time.deltaTime;
        if (_timer >= _duration)
        {
            grenader.ChangeState(new GrenaderIdleState(grenader));
        }
    }
}
