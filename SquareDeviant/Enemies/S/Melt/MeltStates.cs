using UnityEngine;

public class MeltState : S_EnemyState
{
    protected MeltController mController;
    public MeltState(MeltController controller) : base(controller)
    {
        mController = controller as MeltController;
    }
}

public class MeltIdleState : MeltState
{
    private float _timer;
    private float _duration;

    public MeltIdleState(MeltController core) : base(core) { }

    public override void Enter()
    {
        mController.Rb.linearVelocity = Vector2.zero;
        _timer = 0f;
        _duration = Random.Range(1.0f, 3.0f);
    }

    public override void Update()
    {
        _timer += Time.deltaTime;
        if (_timer > _duration)
        {
            mController.ChangeState(new MeltWanderState(mController));
        }
    }
}

public class MeltWanderState : MeltState
{
    private float _timer;
    private float _moveDuration;
    private float _trailTimer;
    private Vector2 _moveDir;

    public MeltWanderState(MeltController core) : base(core) { }

    public override void Enter()
    {
        _timer = 0f;
        _moveDuration = Random.Range(2.0f, 5.0f);
        _trailTimer = 0f;

        _moveDir = Random.insideUnitCircle.normalized;
        mController.ForceFacing(_moveDir);

        if (mController.trailRenderer != null) mController.trailRenderer.emitting = true;
    }

    public override void Update()
    {
        _timer += Time.deltaTime;

        Vector3 viewPos = Camera.main.WorldToViewportPoint(mController.transform.position);
        float wallMargin = 0.1f;

        bool nearLeft = viewPos.x < wallMargin;
        bool nearRight = viewPos.x > 1f - wallMargin;
        bool nearBottom = viewPos.y < wallMargin;
        bool nearTop = viewPos.y > 1f - wallMargin;

        if (nearLeft && _moveDir.x < 0) _moveDir.x = Mathf.Abs(_moveDir.x);
        if (nearRight && _moveDir.x > 0) _moveDir.x = -Mathf.Abs(_moveDir.x);
        if (nearBottom && _moveDir.y < 0) _moveDir.y = Mathf.Abs(_moveDir.y);
        if (nearTop && _moveDir.y > 0) _moveDir.y = -Mathf.Abs(_moveDir.y);

        if (nearLeft || nearRight || nearBottom || nearTop)
        {
            mController.ForceFacing(_moveDir);
        }

        mController.Rb.linearVelocity = _moveDir * mController.moveSpeed;

        _trailTimer += Time.deltaTime;
        if (_trailTimer >= mController.trailSpawnInterval)
        {
            _trailTimer = 0f;
            SpawnTrail();
        }

        if (_timer > _moveDuration)
        {
            mController.ChangeState(new MeltIdleState(mController));
        }
    }

    public override void Exit()
    {
        if (mController.trailRenderer != null) mController.trailRenderer.emitting = false;
    }

    private void SpawnTrail()
    {
        if (mController.slimeTrailPrefab == null) return;

        GameObject trail = ObjectPoolManager.Instance.GetObject(
            mController.slimeTrailPrefab,
            mController.transform.position,
            Quaternion.identity
        );

        var trailScript = trail.GetComponent<SlimeTrail>();
        if (trailScript != null)
        {
            // プレイヤーが視認できない不可視のダメージエリアとして運用するため見た目は設定しない
            trailScript.Initialize(mController.Status.GetScaledDamage(mController.trailDamage), mController.trailDuration, mController.selfRenderer.color);
        }
        else
        {
            ObjectPoolManager.Instance.Release(trail, mController.trailDuration);
        }
    }
}
