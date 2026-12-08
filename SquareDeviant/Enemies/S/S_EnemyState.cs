public abstract class S_EnemyState
{
    protected S_EnemyBaseController controller;

    public S_EnemyState(S_EnemyBaseController controller)
    {
        this.controller = controller;
    }

    public virtual void Enter() { }
    public virtual void Update() { }
    public virtual void FixedUpdate() { }
    public virtual void Exit() { }
}

public class S_EnemyExecutionDownState : S_EnemyState
{
    private float _duration;
    private float _timer;

    public S_EnemyExecutionDownState(S_EnemyBaseController controller, float duration) : base(controller)
    {
        _duration = duration;
    }

    public override void Enter()
    {
        _timer = 0f;
        controller.SetWeaponActive(false, 0);
        if (controller.Anim != null)
        {
            controller.Anim.speed = 0f; // アニメーションを一時停止してダウン/スタンを表現
        }
    }

    public override void Update()
    {
        _timer += UnityEngine.Time.deltaTime;
        if (_timer >= _duration)
        {
            controller.ResetToInitialState();
        }
    }

    public override void Exit()
    {
        if (controller.Anim != null)
        {
            controller.Anim.speed = 1f; // アニメーション速度を戻す
        }
    }
}