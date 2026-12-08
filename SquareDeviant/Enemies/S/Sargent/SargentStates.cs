using UnityEngine;
using Cysharp.Threading.Tasks;

public class SargentBaseState : S_EnemyState
{
    protected SargentController mController;

    public SargentBaseState(SargentController controller) : base(controller)
    {
        mController = controller;
    }
}

public class SargentIdleState : SargentBaseState
{
    private float _timer;

    public SargentIdleState(SargentController core) : base(core) { }

    public override void Enter()
    {
        mController.Rb.linearVelocity = Vector2.zero;
        _timer = 0f;
    }

    public override void Update()
    {
        if (mController.target == null) return;

        float dist = Vector2.Distance(mController.transform.position, mController.target.position);
        _timer += Time.deltaTime;
        if (_timer < 0.2f) return;

        if (mController.isMeleeLocked)
        {
            mController.ChangeState(new SargentMeleeChaseState(mController));
            return;
        }

        if (dist <= mController.shootRange)
        {
            if (dist <= mController.meleeChangeDistance)
            {
                mController.LockMelee();
                mController.ChangeState(new SargentMeleeChaseState(mController));
            }
            else
            {
                mController.ChangeState(new SargentRangedState(mController));
            }
        }
        else
        {
            mController.ChangeState(new SargentRangedState(mController));
        }
    }
}

public class SargentMeleeChaseState : SargentBaseState
{
    public SargentMeleeChaseState(SargentController core) : base(core) { }

    public override void Enter()
    {
        mController.SwitchWeaponSprite(true);
    }

    public override void FixedUpdate()
    {
        if (mController.target == null) return;
        Vector2 dir = (mController.target.position - mController.transform.position).normalized;
        mController.Rb.linearVelocity = dir * mController.meleeChaseSpeed;
    }

    public override void Update()
    {
        if (mController.target == null)
        {
            mController.ChangeState(new SargentIdleState(mController));
            return;
        }

        if (!mController.isMeleeLocked)
        {
            mController.ChangeState(new SargentIdleState(mController));
            return;
        }

        float dist = Vector2.Distance(mController.transform.position, mController.target.position);
        if (dist <= mController.meleeRange)
        {
            mController.ChangeState(new SargentMeleeAttackState(mController, 1));
        }
    }
}

public class SargentMeleeAttackState : SargentBaseState
{
    private float _timer;
    private float _attackDuration = 0.4f;
    private float _hitboxStart = 0.2f;
    private float _hitboxEnd = 0.25f;
    private int _comboIndex;
    private bool _nextComboQueued = false;
    public SargentMeleeAttackState(SargentController core, int comboIndex) : base(core)
    {
        _comboIndex = comboIndex;
    }

    public override void Enter()
    {
        mController.Rb.linearVelocity = Vector2.zero;
        _timer = 0f;

        Vector2 faceDir = Vector2.down;
        if (mController.target != null)
            faceDir = (mController.target.position - mController.transform.position).normalized;
        mController.ForceFacing(faceDir);

        mController.SwitchWeaponSprite(true);

        mController.Anim.SetInteger("comboIndex", _comboIndex);
        mController.Anim.SetTrigger("Attack");

        if (mController.meleeAttackSound != null)
        {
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
                mController.ChangeState(new SargentMeleeAttackState(mController, _comboIndex + 1));
            }
            else
            {
                mController.ChangeState(new SargentIdleState(mController));
            }
        }
    }

    public override void Exit()
    {
        mController.SetWeaponActive(false, 0);
        mController.Anim.SetInteger("comboIndex", 0);
    }
}

public class SargentRangedState : SargentBaseState
{
    private enum SubState { Shooting, Interval, SearchLOS }
    private SubState _subState;

    private float _timer;
    private float _lastShotTime;
    private int _shotCount;
    private int _shotsFiredInBurst;
    private int _searchDir;

    public SargentRangedState(SargentController core) : base(core) { }

    public override void Enter()
    {
        mController.Rb.linearVelocity = Vector2.zero;
        mController.SwitchWeaponSprite(false);
        _timer = 0f;
        _searchDir = Random.value > 0.5f ? 1 : -1;

        if (mController.currentAmmo <= 0)
        {
            mController.ChangeState(new SargentReloadState(mController));
            return;
        }

        SetupBurst();
    }

    private void SetupBurst()
    {
        _shotCount = Random.Range(1, mController.currentBurstCount + 1);
        if (_shotCount > mController.currentAmmo)
        {
            _shotCount = mController.currentAmmo;
        }

        if (mController.currentAmmo <= 0)
        {
            mController.ChangeState(new SargentReloadState(mController));
        }
        else
        {
            _subState = SubState.Shooting;
            _shotsFiredInBurst = 0;
            _lastShotTime = Time.time - mController.fireRate;
        }
    }

    public override void Update()
    {
        if (mController.target == null)
        {
            mController.ChangeState(new SargentIdleState(mController));
            return;
        }

        float dist = Vector2.Distance(mController.transform.position, mController.target.position);

        if (dist <= mController.meleeRange + 1.0f && !mController.isMeleeLocked)
        {
            mController.LockMelee();
            mController.ChangeState(new SargentMeleeChaseState(mController));
            return;
        }

        bool isSearchingLOS = (_subState == SubState.SearchLOS);

        Vector2 dir = (mController.target.position - mController.transform.position).normalized;

        if (!isSearchingLOS)
        {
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
        }

        // S_EnemyBaseControllerが後でUpdate内でHandleFacing()を呼ぶため、先に同じ計算を行って親の回転を確定させます。
        if (mController.Rb.linearVelocity.sqrMagnitude >= 0.1f)
        {
            mController.HandleFacing();
        }
        else
        {
            mController.ForceFacing(dir);
        }

        if (mController.gunPivot != null)
        {
            mController.gunPivot.rotation = Quaternion.Euler(0, 0, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg + 90f);
        }

        switch (_subState)
        {
            case SubState.Shooting:
                UpdateShooting();
                break;
            case SubState.Interval:
                UpdateInterval();
                break;
        }
    }

    public override void FixedUpdate()
    {
        if (_subState == SubState.SearchLOS && mController.target != null)
        {
            Vector2 pos = mController.transform.position;
            Vector2 toPlayer = (Vector2)mController.target.position - pos;
            Vector2 dir = toPlayer.normalized;
            float dist = toPlayer.magnitude;

            RaycastHit2D hit = Physics2D.Raycast(pos, dir, dist, mController.obstacleLayer);
            bool hasLOS = (hit.collider == null);

            if (hasLOS)
            {
                _subState = SubState.Shooting;
                mController.Rb.linearVelocity = Vector2.zero;
                _lastShotTime = Time.time - mController.fireRate;
                return;
            }

            Vector2 normal = hit.normal;
            if (normal == Vector2.zero) normal = -dir;
            Vector2 desiredDir = new Vector2(-normal.y * _searchDir, normal.x * _searchDir).normalized;

            mController.Rb.linearVelocity = mController.GetAvoidanceVelocity(desiredDir, mController.Status.Data.moveSpeed);
        }
    }

    private void UpdateShooting()
    {
        if (!mController.HasLineOfSight(mController.target))
        {
            _subState = SubState.SearchLOS;
            _searchDir = Random.value > 0.5f ? 1 : -1;
            return;
        }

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
                mController.ChangeState(new SargentReloadState(mController));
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
            BulletPattern.FireLine(mController.bulletPrefab, mController.transform.position, 1, dir, mController.bulletSpeed, 0, mController.Status.AdjustedAttackPower / 2, (obj) =>
            {
                var bullet = obj.GetComponent<BulletBase>();
                if (bullet != null)
                {
                    bullet.usePenetration = true;
                    bullet.ApplyPhysicsSetting();
                }
            });

            if (mController.gunShootSound != null)
            {
                AudioManager.Instance.PlaySE(mController.gunShootSound);
            }
        }
    }
}

public class SargentReloadState : SargentBaseState
{
    private float _timer;

    public SargentReloadState(SargentController core) : base(core) { }

    public override void Enter()
    {
        _timer = 0f;
        mController.Rb.linearVelocity = Vector2.zero;
        mController.SwitchWeaponSprite(false); // 念のため射撃武器に
    }

    public override void Update()
    {
        _timer += Time.deltaTime;
        if (_timer >= mController.reloadTime)
        {
            if (mController.reloadedSound != null)
            {
                AudioManager.Instance.PlaySE(mController.reloadedSound);
            }
            if (mController.reloadSound != null)
            {
                AudioManager.Instance.PlaySE(mController.reloadSound, 0.7f); // 両方呼ぶ設計もある
            }

            mController.currentAmmo = mController.maxAmmo;

            mController.ChangeState(new SargentIdleState(mController));
        }
    }
}

public class SargentStunState : SargentBaseState
{
    private float _duration;
    private float _timer;

    public SargentStunState(SargentController core, float duration) : base(core)
    {
        _duration = duration;
    }

    public override void Enter()
    {
        _timer = 0f;
        mController.SetWeaponActive(false, 0);
    }

    public override void Update()
    {
        _timer += Time.deltaTime;
        mController.Rb.linearVelocity = Vector2.Lerp(mController.Rb.linearVelocity, Vector2.zero, Time.deltaTime * 5f);

        if (_timer >= _duration)
        {
            mController.ChangeState(new SargentIdleState(mController));
        }
    }
}
