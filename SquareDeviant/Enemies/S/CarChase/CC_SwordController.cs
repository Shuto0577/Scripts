using UnityEngine;
public class CC_SwordController : MM_SwordController
{
    public EnemyCarController parentCar;

    private bool _isCondemned = false;
    private Vector3 _initialLocalScale;

    protected override void Awake()
    {
        base.Awake();
        // プレハブ設定のスケールをAwakeで一度だけ記録する
        _initialLocalScale = transform.localScale;
    }

    public void SetParentCar(EnemyCarController car) { parentCar = car; }

    protected override void Start()
    {
        // base.Start() は絶対に呼ばない
        var player = GameObject.FindGameObjectWithTag("Player");
        if (player != null) target = player.transform;
    }

    protected override void SetInitialState()
    {
        ChangeState(new CC_SwordWaitState(this));
    }

    public void OnArrivedAtPosition()
    {
        if (_isCondemned) return;

        // 既に死亡処理中（KnockbackState/DeadState/TrappedState）の場合は何もしない
        // 昇格移動後に車が到着してコールバックが再度呼ばれるケースで二重HandleDeathを防ぐ
        if (CurrentState is CC_SwordKnockbackState
            || CurrentState is CC_SwordDeadState
            || CurrentState is CC_SwordTrappedState) return;

        // 到着時点でHPが既に0以下なら戦闘を開始せず即死亡処理
        // IsInvincible=true中に何らかの理由でHP溶けたケースへの対応
        if (Status.CurrentLife <= 0)
        {
            Debug.LogWarning("[CC_Sword] 到着時にHP<=0を検出。即時死亡処理");
            Status.IsInvincible = false;
            HandleDeath();
            return;
        }

        Status.IsInvincible = false;
        ShouldAutoFacing = true;
        ChangeState(new SwordChaseState(this));
    }

    protected override void OnEnable()
    {
        base.OnEnable();

        var col = GetComponent<Collider2D>();
        if (col != null) col.enabled = true;

        _isCondemned = false;
        Status.OnDeath += HandleDeath;

        transform.localPosition = Vector3.zero;
        transform.localRotation = Quaternion.identity;
        transform.localScale = _initialLocalScale; // プレハブ設定のスケールに復元（Vector3.oneではない）

        Status.IsInvincible = true;
    }

    protected override void OnDisable()
    {
        base.OnDisable();
        Status.OnDeath -= HandleDeath;
    }

    protected override void Update()
    {
        base.Update();

        // フォールセーフ：非無敵 + HP<=0 + 非死亡ステート = ゾンビ状態を検知して強制死亡
        if (!Status.IsInvincible
            && Status.CurrentLife <= 0
            && !(CurrentState is CC_SwordKnockbackState)
            && !(CurrentState is CC_SwordDeadState)
            && !(CurrentState is CC_SwordTrappedState))
        {
            Debug.LogWarning($"[CC_Sword] ゾンビ状態を検知！強制死亡処理 State={CurrentState?.GetType().Name}");
            HandleDeath();
        }
    }

    private void HandleDeath()
    {
        Status.manualDeath = true;
        ChangeState(new CC_SwordKnockbackState(this));
    }

    public override void ApplyKnockback(Vector2 force, float duration)
    {
        // 車に追従する特殊な敵のため、基本の物理ノックバックは一切受け付けない
        // 死亡時の特殊ノックバックはステート(CC_SwordKnockbackState)内で独自に位置計算(Lerp)処理する
    }

    public void GetTrappedAndFall()
    {
        _isCondemned = true;
        ShouldAutoFacing = false;
        ChangeState(new CC_SwordTrappedState(this));
    }
}


public class CC_SwordWaitState : SwordBaseState
{
    public CC_SwordWaitState(MM_SwordController core) : base(core) { }
    public override void Enter() { mController.Rb.linearVelocity = Vector2.zero; }
}

public class CC_SwordKnockbackState : SwordBaseState
{
    private readonly CC_SwordController _ccController;
    private const float Duration = 0.5f;
    private float _timer;
    private Vector3 _startPos;

    public CC_SwordKnockbackState(CC_SwordController core) : base(core)
    {
        _ccController = core;
    }

    public override void Enter()
    {
        _ccController.SetWeaponActive(false, 0);
        _ccController.Rb.linearVelocity = Vector2.zero;

        var col = _ccController.GetComponent<Collider2D>();
        if (col != null) col.enabled = false;

        if (_ccController.parentCar != null)
        {
            _ccController.transform.SetParent(_ccController.parentCar.transform);
        }

        _timer = 0f;
        _startPos = _ccController.transform.position;
    }

    public override void Update()
    {
        _timer += Time.deltaTime;
        float t = _timer / Duration;

        // 終点を毎フレーム車の現在位置から取得することで、移動中の車に追従してズレを防ぐ
        Vector3 endPos = _ccController.parentCar != null
            ? _ccController.parentCar.transform.position
            : _startPos + new Vector3(0, -10f, 0);

        float height = Mathf.Sin(Mathf.PI * t) * 3f;
        _ccController.transform.position = Vector3.Lerp(_startPos, endPos, t) + new Vector3(0, height, 0);
        _ccController.transform.Rotate(0, 0, 1500f * Time.deltaTime);

        if (_timer >= Duration)
        {
            if (_ccController.parentCar != null)
            {
                if (!_ccController.parentCar.IsLeaving && _ccController.parentCar.gameObject.activeInHierarchy)
                    _ccController.parentCar.TriggerSpinOut();

                // 終点は常に車の現在位置なので、そのままlocalPositionをゼロに固定する
                _ccController.transform.SetParent(_ccController.parentCar.transform);
                _ccController.transform.localPosition = Vector3.zero;
            }

            _ccController.ShouldAutoFacing = false;
            _ccController.ChangeState(new CC_SwordDeadState(_ccController));
        }
    }
}
public class CC_SwordDeadState : SwordBaseState
{
    public CC_SwordDeadState(MM_SwordController core) : base(core) { }

    public override void Enter()
    {
        mController.Rb.linearVelocity = Vector2.zero;
        if (mController.Anim != null) mController.Anim.SetInteger("comboIndex", 0);
    }

    public override void Update()
    {
    }
}

public class CC_SwordTrappedState : SwordBaseState
{
    private float _timer;

    public CC_SwordTrappedState(MM_SwordController core) : base(core) { }

    public override void Enter()
    {
        _timer = 0f;
        mController.SetWeaponActive(false, 0);
        mController.Rb.linearVelocity = Vector2.zero;
        var col = mController.GetComponent<Collider2D>();
        if (col != null) col.enabled = false;
    }

    public override void Update()
    {
        _timer += Time.deltaTime;

        if (_timer >= 1.5f)
        {
            mController.gameObject.SetActive(false);
        }
    }
}
