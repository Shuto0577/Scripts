using UnityEngine;
using Cysharp.Threading.Tasks;

public class CC_GunController : MM_GunController
{
    public EnemyCarController parentCar;

    public void SetParentCar(EnemyCarController car) { parentCar = car; }

    protected override void Start()
    {
        // base.Start() は呼ばない（勝手にIdleStateになるのを防ぐため）
        var player = GameObject.FindGameObjectWithTag("Player");
        if (player != null) target = player.transform;

        ShouldAutoFacing = false;
    }

    protected override void SetInitialState()
    {
        ChangeState(new CC_GunWaitState(this));
    }

    protected override void OnEnable()
    {
        base.OnEnable();
        ShouldAutoFacing = false;

        Status.OnDeath += HandleDeath;

        transform.localPosition = Vector3.zero;
        transform.localRotation = Quaternion.identity;
    }

    protected override void OnDisable()
    {
        base.OnDisable();
        Status.OnDeath -= HandleDeath;
    }

    private void HandleDeath()
    {
        Status.manualDeath = true;

        if (parentCar != null)
        {
            // hp=1にしてからTakeDamageFromReflect()を呼ぶことで
            parentCar.hp = 1;
            parentCar.TakeDamageFromReflect();
        }
    }

    public void OnArrivedAtPosition()
    {
        ChangeState(new CC_GunAttackState(this));
    }

    public override void OnParried(Vector2 knockbackForce)
    {
        if (parentCar != null)
            parentCar.TakeDamageFromReflect();
        else
            base.OnParried(knockbackForce);
    }
}


public class CC_GunWaitState : GunBaseState
{
    public CC_GunWaitState(MM_GunController core) : base(core) { }
    public override void Enter() { mController.Rb.linearVelocity = Vector2.zero; }
}

public class CC_GunAttackState : GunBaseState
{
    private readonly CC_GunController _ccGun;
    private float _timer;
    private float _lastShotTime;
    private int _shotCount;
    private int _shotsFiredInBurst;
    private bool _isReloading;

    public CC_GunAttackState(MM_GunController core) : base(core)
    {
        _ccGun = core as CC_GunController;
    }

    public override void Enter()
    {
        mController.Rb.linearVelocity = Vector2.zero;
        SetupBurst();
    }

    private void SetupBurst()
    {
        if (mController.currentAmmo <= 0)
        {
            StartReload();
            return;
        }

        _shotCount = Random.Range(1, 4);
        if (_shotCount > mController.currentAmmo) _shotCount = mController.currentAmmo;

        _shotsFiredInBurst = 0;
        _isReloading = false;
        _timer = 0f;
        _lastShotTime = Time.time - mController.fireRate;
    }

    private void StartReload()
    {
        _isReloading = true;
        _timer = 0f;
    }

    public override void Update()
    {
        // 親の車が退場中なら攻撃を一切行わない（退場アニメ中に撃ってくるバグを防ぐ）
        if (_ccGun != null && _ccGun.parentCar != null && _ccGun.parentCar.IsLeaving) return;

        if (mController.target == null) return;

        Vector2 dir = (mController.target.position - mController.transform.position).normalized;
        if (mController.gunPivot != null)
        {
            mController.gunPivot.transform.localRotation =
                Quaternion.Euler(0, 0, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg + 90f);
        }
        mController.ForceFacing(dir);

        if (_isReloading)
        {
            _timer += Time.deltaTime;
            if (_timer >= mController.reloadTime)
            {
                mController.currentAmmo = mController.maxAmmo;
                if (mController.reloadedSound != null)
                    AudioManager.Instance.PlaySE(mController.reloadedSound);
                SetupBurst();
            }
        }
        else
        {
            if (_shotsFiredInBurst < _shotCount)
            {
                if (Time.time - _lastShotTime >= mController.fireRate)
                {
                    Fire(dir);
                    _lastShotTime = Time.time;
                    _shotsFiredInBurst++;
                    mController.currentAmmo--;

                    if (mController.currentAmmo <= 0) StartReload();
                }
            }
            else
            {
                _timer += Time.deltaTime;
                if (_timer >= mController.firedInterval) SetupBurst();
            }
        }
    }

    private void Fire(Vector2 dir)
    {
        if (mController.bulletPrefab == null) return;

        BulletPattern.FireLine(
            mController.bulletPrefab,
            mController.transform.position,
            1, dir,
            mController.bulletSpeed, 0, mController.Status.AdjustedAttackPower,
            obj =>
            {
                var bullet = obj.GetComponent<BulletBase>();
                if (bullet != null)
                {
                    bullet.usePenetration = false;
                    bullet.ApplyPhysicsSetting();
                }
            });

        if (mController.shootSound != null)
        {
            AudioManager.Instance.Pitch(Random.Range(0.9f, 1.1f));
            AudioManager.Instance.PlaySE(mController.shootSound);
        }
    }
}
