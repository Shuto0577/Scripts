using UnityEngine;

public abstract class TerroristState : S_EnemyState
{
    protected TerroristController terrorist;
    public TerroristState(TerroristController controller) : base(controller)
    {
        terrorist = controller as TerroristController;
    }
}

public class TerroristChaseState : TerroristState
{
    private float _timer;

    public TerroristChaseState(TerroristController controller) : base(controller) { }

    public override void Enter()
    {
        _timer = 0f;
        terrorist.SetColor(terrorist.Status.OriginalColor);
    }

    public override void Update()
    {
        if (terrorist.target == null) return;

        _timer += Time.deltaTime;

        Vector2 dir = (terrorist.target.position - terrorist.transform.position).normalized;
        terrorist.Rb.linearVelocity = dir * terrorist.moveSpeed;
        terrorist.ForceFacing(dir);

        if (_timer >= terrorist.chaseDuration)
        {
            terrorist.ChangeState(new TerroristWarningState(terrorist));
        }
    }
}

public class TerroristWarningState : TerroristState
{
    private float _timer;
    private Color _blinkColor = Color.red;
    private float _blinkInterval = 0.1f;
    private float _blinkTimer;
    private bool _isRed;

    public TerroristWarningState(TerroristController controller) : base(controller) { }

    public override void Enter()
    {
        _timer = 0f;
        _blinkTimer = 0f;
        _isRed = false;
        terrorist.Rb.linearVelocity = Vector2.zero;
        terrorist.SetColor(terrorist.Status.OriginalColor);

        EffectManager.Instance.PlayWarning(terrorist.warningEffect, terrorist.transform.position, terrorist.warningDuration, terrorist.explosionRadius);

    }

    public override void Update()
    {
        _timer += Time.deltaTime;
        _blinkTimer += Time.deltaTime;

        if (_blinkTimer >= _blinkInterval)
        {
            _blinkTimer = 0f;
            
            _isRed = !_isRed;

            if (_isRed)
            {
                terrorist.SetColor(_blinkColor);
            }
            else
            {
                terrorist.SetColor(terrorist.Status.OriginalColor);
            }
        }

        if (_timer >= terrorist.warningDuration)
        {
            terrorist.ChangeState(new TerroristExplodeState(terrorist));
        }
    }
    
    public override void Exit()
    {
        terrorist.SetColor(terrorist.Status.OriginalColor);
    }
}

public class TerroristExplodeState : TerroristState
{
    public TerroristExplodeState(TerroristController controller) : base(controller) { }

    public override void Enter()
    {
        terrorist.Explode();
    }

    public override void Update()
    {
    }
}

public class TerroristStunState : TerroristState
{
    private float _duration;
    private float _timer;

    public TerroristStunState(TerroristController controller, float duration) : base(controller)
    {
        _duration = duration;
    }

    public override void Enter()
    {
        _timer = 0f;
        terrorist.SetColor(Color.blue);
    }

    public override void Update()
    {
        _timer += Time.deltaTime;
        if (_timer >= _duration)
        {
            // スタンから復帰したら再度追跡からやり直し
            terrorist.ChangeState(new TerroristChaseState(terrorist));
        }
    }
    
    public override void Exit()
    {
        terrorist.SetColor(terrorist.Status.OriginalColor);
    }
}
