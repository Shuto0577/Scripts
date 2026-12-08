using Cysharp.Threading.Tasks;
using UnityEngine;

public class GunBaseState : S_EnemyState
{
    protected MM_GunController mController;

    public GunBaseState(MM_GunController controller) : base(controller)
    {
        mController = controller;
    }
}

public class GunIdleState : GunBaseState
{
    public GunIdleState(MM_GunController core) : base(core) { }

    public override void Enter()
    {
        mController.Rb.linearVelocity = Vector2.zero;
    }

    public override void Update()
    {
        if (mController.target == null) return;

        float checkDist = 20.0f;
        float dist = Vector2.Distance(mController.transform.position, mController.target.position);

        if (dist < checkDist)
        {
            mController.ChangeState(new GunChaseState(mController));
        }
    }
}

public class GunChaseState : GunBaseState
{
    private int _searchDir;

    public GunChaseState(MM_GunController core) : base(core) { }

    public override void Enter()
    {
        // 射線を探すための横移動方向をランダムに決定
        // （毎回同じ方向に動くと壁の角にハマりやすいため）
        _searchDir = Random.value > 0.5f ? 1 : -1;
    }

    public override void Update()
    {
        if (controller.target == null) return;

        float dist = Vector2.Distance(controller.transform.position, controller.target.position);

        bool hasLOS = mController.HasLineOfSight(mController.target);

        if (dist <= mController.shootRange && hasLOS)
        {
            mController.ChangeState(new GunAttackState(mController));
            return;
        }

        Vector2 dir = (mController.target.position - mController.transform.position).normalized;
        mController.Rb.linearVelocity = dir * mController.Status.Data.moveSpeed;

        if (mController.gunPivot != null)
            mController.gunPivot.localRotation = Quaternion.AngleAxis(Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg, Vector3.forward);
    }

    public override void FixedUpdate()
    {
        if (mController.target == null) return;

        Vector2 pos = mController.transform.position;
        Vector2 targetPos = mController.target.position;
        Vector2 dir = (targetPos - pos).normalized;
        float dist = Vector2.Distance(pos, targetPos);

        RaycastHit2D hit = Physics2D.Raycast(pos, dir, dist, mController.obstacleLayer);
        bool hasLOS = (hit.collider == null);

        Vector2 desiredDir = Vector2.zero;

        if (!hasLOS)
        {
            Vector2 normal = hit.normal;
            if (normal == Vector2.zero) normal = -dir;

            desiredDir = new Vector2(-normal.y * _searchDir, normal.x * _searchDir).normalized;
            
            // プレイヤー方向へ進む力を完全に捨てて「壁に沿う」ことだけに集中するため、
        }
        else if (dist > mController.shootRange)
        {
            desiredDir = dir;
        }

        // 回り込み中に「背後にある別の壁」に引っかからないように、
        // 念のため壁避けメソッドを通してからVelocityに入れます。
        mController.Rb.linearVelocity = mController.GetAvoidanceVelocity(desiredDir, mController.Status.Data.moveSpeed);
    }
}

public class GunAttackState : GunBaseState
{
    private enum SubState { Shooting, Interval, Reloading }
    private SubState _subState;

    private float _timer;
    private float _lastShotTime;
    private int _shotCount;
    private int _maxShotCount = 3;
    private int _shotsFiredInBurst;

    public GunAttackState(MM_GunController core) : base(core) { }

    public override void Enter()
    {
        mController.Rb.linearVelocity = Vector2.zero;
        _timer = 0f;

        if (mController.currentAmmo <= 0)
        {
            mController.currentAmmo = mController.maxAmmo > 0 ? mController.maxAmmo : 5;
        }

        SetupBurst();
    }

    private void SetupBurst()
    {
        _maxShotCount = 3;
        _shotCount = Random.Range(1, _maxShotCount + 1);

        if (_shotCount > mController.currentAmmo)
        {
            _shotCount = mController.currentAmmo;
        }

        if (mController.currentAmmo <= 0)
        {
            StartReload();
        }
        else
        {
            _subState = SubState.Shooting;
            _shotsFiredInBurst = 0;
            _lastShotTime = Time.time - mController.fireRate;
        }
    }

    private void StartReload()
    {
        _subState = SubState.Reloading;
        _timer = 0f;
    }

    public override void Update()
    {
        if (mController.target == null)
        {
            mController.ChangeState(new GunChaseState(mController));
            return;
        }

        bool hasLOS = mController.HasLineOfSight(mController.target);

        if (!hasLOS)
        {
            mController.ChangeState(new GunChaseState(mController));
            return;
        }

        if (_subState != SubState.Reloading)
        {
            float dist = Vector2.Distance(mController.transform.position, mController.target.position);
            Vector2 dir = (mController.target.position - mController.transform.position).normalized;

            if (dist > mController.shootRange + 0.5f)
            {
                mController.Rb.linearVelocity = dir * 3.0f;
            }
            else if (dist < mController.shootRange - 0.5f)
            {
                mController.Rb.linearVelocity = -dir * 2.0f;
            }
            else
            {
                mController.Rb.linearVelocity = Vector2.zero;
            }

            if (mController.gunPivot != null)
                mController.gunPivot.transform.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg + 90f);

            mController.ForceFacing(dir);
        }
        else
        {
            mController.Rb.linearVelocity = Vector2.zero;
        }

        switch (_subState)
        {
            case SubState.Shooting:
                UpdateShooting();
                break;
            case SubState.Interval:
                UpdateInterval();
                break;
            case SubState.Reloading:
                mController.ChangeState(new GunReloadState(mController));
                break;
        }
    }

    private void UpdateShooting()
    {
        if (Time.time - _lastShotTime >= mController.fireRate)
        {
            Fire();
            _lastShotTime = Time.time;
            _shotsFiredInBurst++;
            mController.currentAmmo--;

            if (_shotsFiredInBurst >= _shotCount)
            {
                _subState = SubState.Interval;
                _timer = 0f;
            }

            if (mController.currentAmmo <= 0)
            {
                StartReload();
            }
        }
    }

    private void UpdateInterval()
    {
        _timer += Time.deltaTime;
        if (_timer >= mController.firedInterval)
        {
            SetupBurst();
        }
    }

    private void Fire()
    {
        if (mController.bulletPrefab != null && mController.target != null)
        {
            Vector2 dir = (mController.target.position - mController.transform.position).normalized;
            BulletPattern.FireLine(mController.bulletPrefab, mController.transform.position, 1, dir, mController.bulletSpeed, 0, mController.Status.AdjustedAttackPower, (obj) =>
            {
                var bullet = obj.GetComponent<BulletBase>();
                if (bullet != null)
                {
                    bullet.usePenetration = true;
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
}

public class GunReloadState : GunBaseState
{
    private float _timer;

    public GunReloadState(MM_GunController core) : base(core) { }

    public override void Enter()
    {
        _timer = 0f;
        mController.Rb.linearVelocity = Vector2.zero;
    }

    public override void Update()
    {
        _timer += Time.deltaTime;
        if (_timer >= mController.reloadTime)
        {
            mController.currentAmmo = mController.maxAmmo;
            if (mController.reloadedSound != null) AudioManager.Instance.PlaySE(mController.reloadedSound);
            mController.ChangeState(new GunIdleState(mController));
        }
    }
}

public class GunStunState : GunBaseState
{
    private float _duration;
    private float _timer;

    public GunStunState(MM_GunController core, float duration) : base(core)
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
        mController.Rb.linearVelocity = Vector2.Lerp(mController.Rb.linearVelocity, Vector2.zero, Time.deltaTime * 5f);

        if (_timer >= _duration)
        {
            mController.ChangeState(new GunChaseState(mController));
        }
    }
}
