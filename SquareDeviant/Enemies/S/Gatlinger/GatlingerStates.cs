using UnityEngine;

public abstract class GatlingerState : S_EnemyState
{
    protected GatlingerController gatlinger;
    public GatlingerState(GatlingerController controller) : base(controller)
    {
        gatlinger = controller as GatlingerController;
    }
}

public class GatlingerIdleState : GatlingerState
{
    private float _timer;
    private float _idleDuration = 1.0f;

    public GatlingerIdleState(GatlingerController controller) : base(controller) { }

    public override void Enter()
    {
        _timer = 0f;
        gatlinger.Rb.linearVelocity = Vector2.zero;
        gatlinger.StopLoopSound();
    }

    public override void Update()
    {
        _timer += Time.deltaTime;
        if (_timer >= _idleDuration)
        {
            if (!gatlinger.HasLineOfSight(gatlinger.target))
            {
                gatlinger.ChangeState(new GatlingerMoveState(gatlinger));
                return;
            }

            if (gatlinger.CanUseS2())
            {
                gatlinger.ChangeState(new GatlingerS2State(gatlinger));
            }
            else if (gatlinger.CanUseS1())
            {
                gatlinger.ChangeState(new GatlingerS1State(gatlinger));
            }
            else
            {
                gatlinger.ChangeState(new GatlingerN1State(gatlinger));
            }
        }
    }
}

public class GatlingerN1State : GatlingerState
{
    private enum SubState { Move, Fire }
    private SubState _subState;
    private float _timer;
    private int _firedCount;
    private int _shotsFiredWithoutLOS;
    private bool _isSearchingLOS;
    private int _searchDir;

    private Vector2 _lastPos;
    private float _stuckTimer;
    private int _strafeDir;
    private bool _isStrafeMode;
    private float _strafeSwitchTimer;
    private float _retreatGiveUpTimer;

    private const float StuckThreshold = 0.05f;
    private const float StuckTimeToStrafe = 0.3f;
    private const float StrafeSwitchTime = 0.6f;
    private const float RetreatGiveUpTime = 2.0f;

    public GatlingerN1State(GatlingerController controller) : base(controller) { }

    public override void Enter()
    {
        _subState = SubState.Move;
        _timer = 0f;
        _firedCount = 0;
        _shotsFiredWithoutLOS = 0;
        _isSearchingLOS = false;
        _searchDir = Random.value > 0.5f ? 1 : -1;

        _lastPos = gatlinger.transform.position;
        _stuckTimer = 0f;
        _strafeDir = Random.value > 0.5f ? 1 : -1;
        _isStrafeMode = false;
        _strafeSwitchTimer = 0f;
        _retreatGiveUpTimer = 0f;
    }

    public override void Update()
    {
        if (gatlinger.target == null)
        {
            gatlinger.ChangeState(new GatlingerIdleState(gatlinger));
            return;
        }

        if (_isSearchingLOS) return;

        switch (_subState)
        {
            case SubState.Move:
                UpdateMove();
                break;
            case SubState.Fire:
                UpdateFire();
                break;
        }
    }

    public override void FixedUpdate()
    {
        if (!_isSearchingLOS) return;
        if (gatlinger.target == null) return;

        Vector2 pos = gatlinger.transform.position;
        Vector2 toPlayer = (Vector2)gatlinger.target.position - pos;
        Vector2 dir = toPlayer.normalized;
        float dist = toPlayer.magnitude;

        RaycastHit2D hit = Physics2D.Raycast(pos, dir, dist, gatlinger.obstacleLayer);
        bool hasLOS = (hit.collider == null);

        if (hasLOS)
        {
            _isSearchingLOS = false;
            _shotsFiredWithoutLOS = 0;
            gatlinger.Rb.linearVelocity = Vector2.zero;
            if (_subState == SubState.Fire && gatlinger.shootSound != null)
                gatlinger.PlayLoopSound(gatlinger.shootSound, 0.4f);
            return;
        }

        Vector2 normal = hit.normal;
        if (normal == Vector2.zero) normal = -dir;
        Vector2 desiredDir = new Vector2(-normal.y * _searchDir, normal.x * _searchDir).normalized;

        gatlinger.Rb.linearVelocity = gatlinger.GetAvoidanceVelocity(desiredDir, gatlinger.Status.Data.moveSpeed);
        gatlinger.ForceFacing(dir);
    }

    private void UpdateMove()
    {
        float dist = Vector2.Distance(gatlinger.transform.position, gatlinger.target.position);

        if (dist <= gatlinger.shootRange && dist >= gatlinger.optimalDistance - 1.0f)
        {
            _subState = SubState.Fire;
            gatlinger.Rb.linearVelocity = Vector2.zero;
            _isStrafeMode = false;
            if (gatlinger.shootSound != null)
                gatlinger.PlayLoopSound(gatlinger.shootSound, 0.4f);
            return;
        }

        Vector2 dir = (gatlinger.target.position - gatlinger.transform.position).normalized;
        float speed = gatlinger.Status.Data.moveSpeed;

        if (dist > gatlinger.shootRange)
        {
            gatlinger.Rb.linearVelocity = gatlinger.GetAvoidanceVelocity(dir, speed);
            _isStrafeMode = false;
            _stuckTimer = 0f;
            _retreatGiveUpTimer = 0f;
        }
        else if (dist < gatlinger.optimalDistance - 1.0f)
        {
            _retreatGiveUpTimer += Time.deltaTime;

            if (_retreatGiveUpTimer >= RetreatGiveUpTime)
            {
                _subState = SubState.Fire;
                gatlinger.Rb.linearVelocity = Vector2.zero;
                _isStrafeMode = false;
                if (gatlinger.shootSound != null)
                    gatlinger.PlayLoopSound(gatlinger.shootSound, 0.4f);
                return;
            }

            // スタック検出: 前フレームからの移動距離を計算
            Vector2 currentPos = gatlinger.transform.position;
            float movedDist = Vector2.Distance(currentPos, _lastPos);
            _lastPos = currentPos;

            if (movedDist < StuckThreshold * Time.deltaTime * 60f)
            {
                _stuckTimer += Time.deltaTime;
            }
            else
            {
                _stuckTimer = 0f;
                _strafeSwitchTimer = 0f;
            }

            if (_isStrafeMode)
            {
                _strafeSwitchTimer += Time.deltaTime;

                if (_stuckTimer > StuckTimeToStrafe)
                {
                    _strafeDir = -_strafeDir;
                    _stuckTimer = 0f;
                    _strafeSwitchTimer = 0f;
                }

                if (dist >= gatlinger.optimalDistance - 0.5f)
                {
                    _isStrafeMode = false;
                    _stuckTimer = 0f;
                }
                else
                {
                    Vector2 lateral = new Vector2(-dir.y * _strafeDir, dir.x * _strafeDir).normalized;
                    Vector2 retreatStrafe = (lateral * 0.8f + (-dir) * 0.2f).normalized;
                    gatlinger.Rb.linearVelocity = gatlinger.GetAvoidanceVelocity(retreatStrafe, speed);
                }
            }
            else
            {
                gatlinger.Rb.linearVelocity = gatlinger.GetAvoidanceVelocity(-dir, speed);

                if (_stuckTimer >= StuckTimeToStrafe)
                {
                    _isStrafeMode = true;
                    _stuckTimer = 0f;
                    _strafeSwitchTimer = 0f;
                }
            }
        }
    }

    private void UpdateFire()
    {
        _timer += Time.deltaTime;

        Vector2 dir = (gatlinger.target.position - gatlinger.transform.position).normalized;
        gatlinger.ForceFacing(dir);

        if (_timer >= gatlinger.fireRate)
        {
            _timer = 0f;

            if (!gatlinger.HasLineOfSight(gatlinger.target))
            {
                _shotsFiredWithoutLOS++;
                if (_shotsFiredWithoutLOS >= 3)
                {
                    _isSearchingLOS = true;
                    if (gatlinger.shootSound != null) gatlinger.StopLoopSound();
                    return;
                }
            }
            else
            {
                _shotsFiredWithoutLOS = 0;
            }

            Fire(dir);
            _firedCount++;

            if (_firedCount >= gatlinger.maxAmmo)
            {
                gatlinger.ChangeState(new GatlingerReloadState(gatlinger));
            }
        }
    }

    private void Fire(Vector2 dir)
    {
        if (gatlinger.bulletPrefab == null) return;

        float spread = Random.Range(-5f, 5f);
        Vector2 shotDir = Quaternion.Euler(0, 0, spread) * dir;

        BulletPattern.FireLine(gatlinger.bulletPrefab, gatlinger.transform.position, 1, shotDir, gatlinger.bulletSpeed, 0, gatlinger.Status.AdjustedAttackPower);
    }

    public override void Exit()
    {
        gatlinger.StopLoopSound();
    }
}

public class GatlingerReloadState : GatlingerState
{
    private float _timer;
    private bool _playedStart;
    private bool _playedMiddle;
    private bool _playedEnd;

    public GatlingerReloadState(GatlingerController controller) : base(controller) { }

    public override void Enter()
    {
        _timer = 0f;
        _playedStart = false;
        _playedMiddle = false;
        _playedEnd = false;
        gatlinger.Rb.linearVelocity = Vector2.zero;
    }

    public override void Update()
    {
        _timer += Time.deltaTime;

        if (!_playedStart && gatlinger.reloadStartSound != null)
        {
            AudioManager.Instance.PlaySE(gatlinger.reloadStartSound);
            _playedStart = true;
        }

        if (!_playedMiddle && _timer >= gatlinger.reloadTime * 0.5f && gatlinger.reloadingSound != null)
        {
            AudioManager.Instance.PlaySE(gatlinger.reloadingSound);
            _playedMiddle = true;
        }

        if (!_playedEnd && _timer >= gatlinger.reloadTime * 0.85f && gatlinger.reloadEndSound != null)
        {
            AudioManager.Instance.PlaySE(gatlinger.reloadEndSound);
            _playedEnd = true;
        }

        if (_timer >= gatlinger.reloadTime)
        {
            gatlinger.ChangeState(new GatlingerIdleState(gatlinger));
        }
    }
}

public class GatlingerS1State : GatlingerState
{
    private int _firedCount;
    private float _timer;
    private float _currentAngleOffset;
    private bool _angleIncreasing = true;

    private int _shotsFiredWithoutLOS;
    private bool _isSearchingLOS;
    private int _searchDir;

    public GatlingerS1State(GatlingerController controller) : base(controller) { }

    public override void Enter()
    {
        _firedCount = 0;
        _timer = 0f;
        _currentAngleOffset = 0f;
        _shotsFiredWithoutLOS = 0;
        _isSearchingLOS = false;
        _searchDir = Random.value > 0.5f ? 1 : -1;

        gatlinger.UseS1();
        gatlinger.Rb.linearVelocity = Vector2.zero;
    }

    public override void Exit()
    {
        gatlinger.StopLoopSound();
    }

    public override void Update()
    {
        if (gatlinger.target == null)
        {
            gatlinger.ChangeState(new GatlingerIdleState(gatlinger));
            return;
        }

        if (_isSearchingLOS) return;

        _timer += Time.deltaTime;

        Vector2 baseDir = (gatlinger.target.position - gatlinger.transform.position).normalized;
        gatlinger.ForceFacing(baseDir);

        if (_timer >= gatlinger.fireRate)
        {
            _timer = 0f;

            if (!gatlinger.HasLineOfSight(gatlinger.target))
            {
                _shotsFiredWithoutLOS++;
                if (_shotsFiredWithoutLOS >= 3)
                {
                    _isSearchingLOS = true;
                    if (gatlinger.shootSound != null) gatlinger.StopLoopSound();
                    return;
                }
            }
            else
            {
                _shotsFiredWithoutLOS = 0;
            }

            if (_firedCount == 0 && gatlinger.shootSound != null)
                gatlinger.PlayLoopSound(gatlinger.shootSound, 0.4f);

            float angleLimit = 30f;
            float angleStep = 5f;

            if (_angleIncreasing)
            {
                _currentAngleOffset += angleStep;
                if (_currentAngleOffset >= angleLimit) _angleIncreasing = false;
            }
            else
            {
                _currentAngleOffset -= angleStep;
                if (_currentAngleOffset <= -angleLimit) _angleIncreasing = true;
            }

            Vector2 shotDir = Quaternion.Euler(0, 0, _currentAngleOffset) * baseDir;
            BulletPattern.FireLine(gatlinger.bulletPrefab, gatlinger.transform.position, 1, shotDir, gatlinger.bulletSpeed, 0, gatlinger.Status.AdjustedAttackPower);

            _firedCount++;
            if (_firedCount >= gatlinger.maxAmmo)
            {
                gatlinger.ChangeState(new GatlingerReloadState(gatlinger));
            }
        }
    }

    public override void FixedUpdate()
    {
        if (!_isSearchingLOS) return;
        if (gatlinger.target == null) return;

        Vector2 pos = gatlinger.transform.position;
        Vector2 toPlayer = (Vector2)gatlinger.target.position - pos;
        Vector2 dir = toPlayer.normalized;
        float dist = toPlayer.magnitude;

        RaycastHit2D hit = Physics2D.Raycast(pos, dir, dist, gatlinger.obstacleLayer);
        bool hasLOS = (hit.collider == null);

        if (hasLOS)
        {
            _isSearchingLOS = false;
            _shotsFiredWithoutLOS = 0;
            gatlinger.Rb.linearVelocity = Vector2.zero;
            // S1は常に射撃フェーズなので毎回音を再開する
            if (gatlinger.shootSound != null)
                gatlinger.PlayLoopSound(gatlinger.shootSound, 0.4f);
            return;
        }

        Vector2 normal = hit.normal;
        if (normal == Vector2.zero) normal = -dir;
        Vector2 desiredDir = new Vector2(-normal.y * _searchDir, normal.x * _searchDir).normalized;

        gatlinger.Rb.linearVelocity = gatlinger.GetAvoidanceVelocity(desiredDir, gatlinger.Status.Data.moveSpeed);
        gatlinger.ForceFacing(dir);
    }
}

public class GatlingerS2State : GatlingerState
{
    private int _firedCount;
    private float _timer;
    private float _currentAngle;
    private float rotationSpeed;

    private int _shotsFiredWithoutLOS;
    private bool _isSearchingLOS;
    private int _searchDir;

    public GatlingerS2State(GatlingerController controller) : base(controller) { }

    public override void Enter()
    {
        _firedCount = 0;
        _timer = 0f;
        _shotsFiredWithoutLOS = 0;
        _isSearchingLOS = false;
        _searchDir = Random.value > 0.5f ? 1 : -1;

        if (gatlinger.target != null)
        {
            Vector2 dir = gatlinger.target.position - gatlinger.transform.position;
            _currentAngle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
        }
        else
        {
            _currentAngle = 0f;
        }

        rotationSpeed = Random.Range(180f, 360f) * (Random.value < 0.5f ? 1f : -1f);
        gatlinger.UseS2();
        gatlinger.Rb.linearVelocity = Vector2.zero;
    }

    public override void Exit()
    {
        gatlinger.StopLoopSound();
    }

    public override void Update()
    {
        if (gatlinger.target == null)
        {
            gatlinger.ChangeState(new GatlingerIdleState(gatlinger));
            return;
        }

        if (_isSearchingLOS) return;

        _timer += Time.deltaTime;
        _currentAngle += rotationSpeed * Time.deltaTime;

        Vector2 aimDir = Quaternion.Euler(0, 0, _currentAngle) * Vector2.right;
        gatlinger.ForceFacing(aimDir);

        if (_timer >= gatlinger.fireRate)
        {
            _timer = 0f;

            if (!gatlinger.HasLineOfSight(gatlinger.target))
            {
                _shotsFiredWithoutLOS++;
                if (_shotsFiredWithoutLOS >= 3)
                {
                    _isSearchingLOS = true;
                    if (gatlinger.shootSound != null) gatlinger.StopLoopSound();
                    return;
                }
            }
            else
            {
                _shotsFiredWithoutLOS = 0;
            }

            if (_firedCount == 0 && gatlinger.shootSound != null)
                gatlinger.PlayLoopSound(gatlinger.shootSound, 0.4f);

            BulletPattern.FireLine(gatlinger.bulletPrefab, gatlinger.transform.position, 1, aimDir, gatlinger.bulletSpeed, 0, gatlinger.Status.AdjustedAttackPower);

            _firedCount++;

            if (_firedCount >= gatlinger.maxAmmo)
            {
                gatlinger.ChangeState(new GatlingerReloadState(gatlinger));
            }
        }
    }

    public override void FixedUpdate()
    {
        if (!_isSearchingLOS) return;
        if (gatlinger.target == null) return;

        Vector2 pos = gatlinger.transform.position;
        Vector2 toPlayer = (Vector2)gatlinger.target.position - pos;
        Vector2 dir = toPlayer.normalized;
        float dist = toPlayer.magnitude;

        RaycastHit2D hit = Physics2D.Raycast(pos, dir, dist, gatlinger.obstacleLayer);
        bool hasLOS = (hit.collider == null);

        if (hasLOS)
        {
            _isSearchingLOS = false;
            _shotsFiredWithoutLOS = 0;
            gatlinger.Rb.linearVelocity = Vector2.zero;
            // S2は常に射撃フェーズなので毎回音を再開する
            if (gatlinger.shootSound != null)
                gatlinger.PlayLoopSound(gatlinger.shootSound, 0.4f);
            return;
        }

        Vector2 normal = hit.normal;
        if (normal == Vector2.zero) normal = -dir;
        Vector2 desiredDir = new Vector2(-normal.y * _searchDir, normal.x * _searchDir).normalized;

        gatlinger.Rb.linearVelocity = gatlinger.GetAvoidanceVelocity(desiredDir, gatlinger.Status.Data.moveSpeed);
        gatlinger.ForceFacing(dir);
    }
}

public class GatlingerStunState : GatlingerState
{
    private float _duration;
    private float _timer;

    public GatlingerStunState(GatlingerController controller, float duration) : base(controller)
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
            gatlinger.ChangeState(new GatlingerIdleState(gatlinger));
        }
    }
}

public class GatlingerMoveState : GatlingerState
{
    private int _searchDir;

    public GatlingerMoveState(GatlingerController controller) : base(controller) { }

    public override void Enter()
    {
        _searchDir = Random.value > 0.5f ? 1 : -1;
        gatlinger.StopLoopSound();
    }

    public override void Update()
    {
    }

    public override void FixedUpdate()
    {
        if (gatlinger.target == null) return;
        Vector2 pos = gatlinger.transform.position;
        Vector2 toPlayer = (Vector2)gatlinger.target.position - pos;
        Vector2 dir = toPlayer.normalized;
        float dist = toPlayer.magnitude;

        RaycastHit2D hit = Physics2D.Raycast(pos, dir, dist, gatlinger.obstacleLayer);
        bool hasLOS = (hit.collider == null);

        if (hasLOS && dist <= gatlinger.shootRange)
        {
            if (gatlinger.CanUseS2()) gatlinger.ChangeState(new GatlingerS2State(gatlinger));
            else if (gatlinger.CanUseS1()) gatlinger.ChangeState(new GatlingerS1State(gatlinger));
            else gatlinger.ChangeState(new GatlingerN1State(gatlinger));
            return;
        }

        Vector2 desiredDir = Vector2.zero;
        if (!hasLOS)
        {
            Vector2 normal = hit.normal;
            if (normal == Vector2.zero) normal = -dir;
            desiredDir = new Vector2(-normal.y * _searchDir, normal.x * _searchDir).normalized;
        }
        else if (dist > gatlinger.optimalDistance)
        {
            desiredDir = dir;
        }

        gatlinger.Rb.linearVelocity = gatlinger.GetAvoidanceVelocity(desiredDir, gatlinger.Status.Data.moveSpeed);
        gatlinger.ForceFacing(dir);
    }
}
