using UnityEngine;
using Cysharp.Threading.Tasks;
using System;
using System.Threading;
using Random = UnityEngine.Random;
using System.Diagnostics;

public class SaberBaseState : S_EnemyState
{
    protected SaberController mController;

    public SaberBaseState(SaberController controller) : base(controller)
    {
        mController = controller;
    }

    protected void FaceTarget()
    {
        if (mController.target == null) return;
        Vector2 toPlayer = mController.target.position - mController.transform.position;
        mController.ForceFacing(toPlayer);
    }

    protected Vector2 RotateVector(Vector2 v, float degrees)
    {
        float rad = degrees * Mathf.Deg2Rad;
        float cos = Mathf.Cos(rad);
        float sin = Mathf.Sin(rad);
        return new Vector2(cos * v.x - sin * v.y, sin * v.x + cos * v.y);
    }

    protected bool CheckLOSFromPoint(Vector2 point)
    {
        if (mController.target == null) return true;
        Vector2 toTarget = (Vector2)mController.target.position - point;
        RaycastHit2D hit = Physics2D.Raycast(point, toTarget.normalized, toTarget.magnitude, mController.obstacleLayer);
        return hit.collider == null;
    }

    protected Vector2 ClampToScreen(Vector2 pos)
    {
        pos.x = Mathf.Clamp(pos.x, mController.minScreenX, mController.maxScreenX);
        pos.y = Mathf.Clamp(pos.y, mController.minScreenY, mController.maxScreenY);
        return pos;
    }
}

public class SaberIdleState : SaberBaseState
{
    public SaberIdleState(SaberController core) : base(core) { }

    public override void Enter()
    {
        mController.Rb.linearVelocity = Vector2.zero;
        mController.ShouldAutoFacing = true;
    }

    public override void Update()
    {
        if (mController.target == null) return;

        float dist = Vector2.Distance(mController.transform.position, mController.target.position);
        if (dist < mController.detectRange)
        {
            mController.ChangeState(new SaberObserveState(mController));
        }
    }
}

public class SaberObserveState : SaberBaseState
{
    private float _observeTimer;
    private int _tactics;

    public SaberObserveState(SaberController core) : base(core) { }

    public override void Enter()
    {
        _observeTimer = Random.Range(mController.ObserveMinTime, mController.ObserveMaxTime);
        _tactics = Random.Range(0, 2);
        mController.ShouldAutoFacing = false;
        mController.Rb.linearVelocity = Vector2.zero;
    }

    public override void Update()
    {
        FaceTarget();

        if (mController.target == null) return;

        _observeTimer -= Time.deltaTime;
        float dist = Vector2.Distance(mController.transform.position, mController.target.position);
        bool hasLOS = mController.HasLineOfSight(mController.target);


        if (hasLOS && mController.CanDashAttack && dist <= mController.dashAttackRange)
        {
            float triggerChance = (_observeTimer <= mController.ObserveMinTime * 0.5f) ? 0.4f : 0.1f;
            if (Random.value < triggerChance * Time.deltaTime)
            {
                mController.ChangeState(new SaberDashAttackState(mController));
                return;
            }
        }

        if (_observeTimer <= 0f)
        {
            DecideNextAction(dist, hasLOS);
        }
    }

    private void DecideNextAction(float dist, bool hasLOS)
    {
        if (hasLOS
            && mController.CanSlashWave
            && dist >= mController.slashWaveMinRange
            && dist <= mController.slashWaveFireRange)
        {
            mController.ChangeState(new SaberSlashWaveState(mController));
            return;
        }

        if (hasLOS && mController.CanStepApproach && dist > mController.meleeRange)
        {
            mController.ChangeState(new SaberStepApproachState(mController));
            return;
        }

        if (dist > mController.meleeRange)
        {
            mController.ChangeState(new SaberChaseState(mController));
            return;
        }

        mController.ChangeState(new SaberMeleeAttackState(mController, 1));
    }

    public override void FixedUpdate()
    {
        if (mController.target == null) return;

        Vector2 toPlayer = mController.target.position - mController.transform.position;
        float dist = toPlayer.magnitude;
        Vector2 dir = toPlayer.normalized;
        Vector2 desiredDir = Vector2.zero;
        float currentSpeed = mController.Status.Data.moveSpeed;

        if (dist < mController.backStepRange)
        {
            desiredDir = -dir;
            currentSpeed = 10f;
        }
        // 遠すぎ → 斜め前にゆっくり近づく（近接主体なので控えめ）
        else if (dist > mController.orbitMaxRange)
        {
            Vector2 circleDir = (_tactics == 0)
                ? new Vector2(-dir.y, dir.x)
                : new Vector2(dir.y, -dir.x);
            desiredDir = (dir * 0.3f + circleDir).normalized;
            currentSpeed *= 0.4f;
        }
        else
        {
            desiredDir = (_tactics == 0)
                ? new Vector2(-dir.y, dir.x)
                : new Vector2(dir.y, -dir.x);
            currentSpeed *= 0.5f;
        }

        mController.Rb.linearVelocity = mController.GetAvoidanceVelocity(desiredDir, currentSpeed);
    }
}

public class SaberChaseState : SaberBaseState
{
    public SaberChaseState(SaberController core) : base(core) { }

    public override void Enter()
    {
        mController.ShouldAutoFacing = true;
    }

    public override void Update()
    {
        if (mController.target == null) return;

        float dist = Vector2.Distance(mController.transform.position, mController.target.position);
        if (dist <= mController.meleeRange)
        {
            mController.ChangeState(new SaberMeleeAttackState(mController, 1));
        }
    }

    public override void FixedUpdate()
    {
        if (mController.target == null) return;

        Vector2 toPlayer = (mController.target.position - mController.transform.position).normalized;
        float speed = mController.ChaseSpeed;
        mController.Rb.linearVelocity = mController.GetAvoidanceVelocity(toPlayer, speed);
    }
}

public class SaberStepApproachState : SaberBaseState
{
    private CancellationTokenSource _cts;

    public SaberStepApproachState(SaberController core) : base(core) { }

    public override void Enter()
    {
        mController.ShouldAutoFacing = false;
        mController.Rb.linearVelocity = Vector2.zero;
        _cts = new CancellationTokenSource();
        StepSequence().Forget();
    }

    public override void Exit()
    {
        _cts?.Cancel();
        _cts?.Dispose();
        _cts = null;
        if (mController.trail != null) mController.trail.enabled = false;
        mController.Rb.linearVelocity = Vector2.zero;
    }

    private async UniTaskVoid StepSequence()
    {
        if (_cts == null) return;
        var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(_cts.Token, mController.GetCancellationTokenOnDestroy());
        var token = linkedCts.Token;
        try
        {
            if (mController.trail != null) mController.trail.enabled = true;

            int actualStepCount = Random.Range(1, mController.maxStepCount + 1);

            float distToPlayer = mController.target != null
                ? Vector2.Distance(mController.transform.position, mController.target.position)
                : 0f;
            float distNeeded = Mathf.Max(0f, distToPlayer - mController.meleeRange);
            int approachStepsNeeded = Mathf.CeilToInt(distNeeded / mController.stepDistance);
            
            int fakeStepsCount = Mathf.Min(1, Mathf.Max(0, actualStepCount - approachStepsNeeded));

            int sideToggle = Random.Range(0, 2);

            for (int i = 0; i < fakeStepsCount; i++)
            {
                if (mController.target == null) break;

                Vector2 toPlayer = (mController.target.position - mController.transform.position).normalized;
                Vector2 fakeDir;

                if (Random.value < 0.5f)
                {
                    fakeDir = (sideToggle == 0)
                        ? new Vector2(-toPlayer.y, toPlayer.x)
                        : new Vector2(toPlayer.y, -toPlayer.x);
                    sideToggle = 1 - sideToggle;
                }
                else
                {
                    fakeDir = -toPlayer;
                }

                await ExecuteStep(fakeDir, token);
            }

            // 最後の一直線ステップを1回残すため、-1回を斜めステップとする（最大3回程度に制限してキモい連続を防ぐ）
            int diagonalSteps = Mathf.Clamp(approachStepsNeeded - 1, 0, 3);
            int approachSideToggle = Random.Range(0, 2);

            for (int i = 0; i < diagonalSteps; i++)
            {
                if (mController.target == null) break;

                float currentDist = Vector2.Distance(mController.transform.position, mController.target.position);
                Vector2 toPlayer = (mController.target.position - mController.transform.position).normalized;

                // 最後の直進ステップを行うための十分な距離に入ったら斜めステップは中断
                if (currentDist <= mController.meleeRange + mController.stepDistance) break;

                float angleOffset = (approachSideToggle == 0)
                    ? mController.stepAngleOffset
                    : -mController.stepAngleOffset;
                approachSideToggle = 1 - approachSideToggle;

                Vector2 approachDir = RotateVector(toPlayer, angleOffset);
                Vector2 testApproachDest = (Vector2)mController.transform.position + approachDir * mController.stepDistance;
                
                if (!CheckLOSFromPoint(testApproachDest))
                {
                    Vector2 altDir = RotateVector(toPlayer, -angleOffset);
                    if (CheckLOSFromPoint((Vector2)mController.transform.position + altDir * mController.stepDistance))
                    {
                        approachDir = altDir;
                    }
                    else
                    {
                        approachDir = mController.GetAvoidanceVelocity(toPlayer, 1f).normalized;
                    }
                }

                await ExecuteStep(approachDir, token, mController.stepDistance);
            }

            if (mController.target != null)
            {
                Vector2 targetPos = mController.target.position;
                Rigidbody2D targetRb = mController.target.GetComponent<Rigidbody2D>();
                if (targetRb != null)
                {
                    // 予測位置（ステップ1回分の時間を考慮）
                    targetPos += targetRb.linearVelocity * mController.stepDuration;
                }

                Vector2 toPredicted = (targetPos - (Vector2)mController.transform.position).normalized;
                float distToPredicted = Vector2.Distance(mController.transform.position, targetPos);
                
                float neededDist = Mathf.Max(0.1f, distToPredicted - mController.meleeRange + 0.1f);
                float actualStepDist = Mathf.Clamp(neededDist, 0.1f, mController.stepDistance * 1.5f);

                Vector2 stepDir = toPredicted;
                
                if (!CheckLOSFromPoint((Vector2)mController.transform.position + stepDir * actualStepDist))
                {
                    stepDir = mController.GetAvoidanceVelocity(toPredicted, 1f).normalized;
                }

                await ExecuteStep(stepDir, token, actualStepDist);
            }

            if (mController == null || !mController.gameObject.activeSelf) return;

            if (mController.target != null)
            {
                mController.ChangeState(new SaberMeleeAttackState(mController, 1));
            }
            else
            {
                mController.ChangeState(new SaberIdleState(mController));
            }
        }
        catch (OperationCanceledException) { }
        finally
        {
            linkedCts?.Dispose();
            if (mController != null && mController.trail != null)
                mController.trail.enabled = false;
        }
    }

    // Dynamic RigidbodyはMovePositionでは壁をすり抜けるため
    private async UniTask ExecuteStep(Vector2 stepDir, CancellationToken token, float targetDist = -1f)
    {
        float maxDist = targetDist > 0f ? targetDist : mController.stepDistance;
        RaycastHit2D wallHit = Physics2D.Raycast(
            mController.transform.position, stepDir.normalized, maxDist + 0.2f,
            mController.obstacleLayer);
        if (wallHit.collider != null)
        {
            maxDist = Mathf.Max(0f, wallHit.distance - 0.25f);
        }

        float stepSpeed = maxDist > 0f
            ? maxDist / mController.stepDuration
            : 0f;

        if (mController.target != null)
        {
            Vector2 toPlayer = (mController.target.position - mController.transform.position).normalized;
            mController.ForceFacing(toPlayer);
        }

        if (mController.stepSound != null)
            AudioManager.Instance.PlaySE(mController.stepSound);

        mController.Rb.linearVelocity = stepDir.normalized * stepSpeed;

        await UniTask.Delay(
            TimeSpan.FromSeconds(mController.stepDuration), cancellationToken: token);

        mController.Rb.linearVelocity = Vector2.zero;
    }
}

public class SaberMeleeAttackState : SaberBaseState
{
    private int _comboIndex;
    private float _timer;
    private float _attackDuration = 0.4f;
    private float _hitboxStart = 0.2f;
    private float _hitboxEnd = 0.28f;
    private bool _nextComboQueued = false;

    public SaberMeleeAttackState(SaberController core, int comboIndex) : base(core)
    {
        _comboIndex = comboIndex;
    }

    public override void Enter()
    {
        mController.ShouldAutoFacing = false;
        mController.Rb.linearVelocity = Vector2.zero;
        _timer = 0f;
        _nextComboQueued = false;

        if (mController.target != null)
        {
            Vector2 dir = (mController.target.position - mController.transform.position).normalized;
            mController.ForceFacing(dir);
        }

        mController.Anim.SetInteger("comboIndex", _comboIndex);
        mController.Anim.SetTrigger("Attack");

        if (mController.meleeAttackSound != null)
        {
            AudioManager.Instance.Pitch(Random.Range(0.9f, 1.1f));
            AudioManager.Instance.PlaySE(mController.meleeAttackSound);
        }
    }

    public override void Update()
    {
        if (mController.target == null) return;

        _timer += Time.deltaTime;
        float dist = Vector2.Distance(mController.transform.position, mController.target.position);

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
                mController.ChangeState(new SaberMeleeAttackState(mController, _comboIndex + 1));
            }
            else
            {
                mController.ChangeState(new SaberObserveState(mController));
            }
        }
    }

    public override void Exit()
    {
        mController.SetWeaponActive(false, 0);
        mController.Anim.SetInteger("comboIndex", 0);
    }
}

public class SaberDashAttackState : SaberBaseState
{
    private CancellationTokenSource _cts;

    public SaberDashAttackState(SaberController core) : base(core) { }

    public override void Enter()
    {
        mController.ShouldAutoFacing = false;
        mController.Rb.linearVelocity = Vector2.zero;
        _cts = new CancellationTokenSource();
        DashSequence().Forget();

        switch (DifficultyManager.Instance.CurrentDifficulty)
        {
            case DifficultyManager.DifficultyLevel.Easy:
                mController.SetStunRatio(1f);
                mController.SetNoStun(false);
                break;
            case DifficultyManager.DifficultyLevel.Normal:
                mController.SetStunRatio(0.8f);
                mController.SetNoStun(false);
                break;
            case DifficultyManager.DifficultyLevel.Hard:
                mController.SetStunRatio(0f);
                mController.SetNoStun(true);
                break;
        }
    }

    private async UniTaskVoid DashSequence()
    {
        if (_cts == null) return;
        var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(_cts.Token, mController.GetCancellationTokenOnDestroy());
        var token = linkedCts.Token;
        try
        {
            mController.Anim.SetBool("Charge", true);

            float chargeTimer = 0f;
            while (chargeTimer < mController.dashChargeTime)
            {
                if (mController.target != null)
                {
                    Vector2 faceDir = (mController.target.position - mController.transform.position).normalized;
                    mController.ForceFacing(faceDir);
                }
                chargeTimer += Time.deltaTime;
                await UniTask.Yield(PlayerLoopTiming.Update, token);
            }

            if (mController.target == null)
            {
                mController.ChangeState(new SaberObserveState(mController));
                return;
            }

            if (mController.dashAttackSound != null)
                AudioManager.Instance.PlaySE(mController.dashAttackSound);

            Vector2 dashDir = (mController.target.position - mController.transform.position).normalized;
            mController.ForceFacing(dashDir);
            mController.Rb.linearVelocity = dashDir * mController.DashSpeed;
            Vector2 dashStartPos = mController.transform.position;
            mController.IgnorePlayerCollision(true);

            bool hitWall = false;
            while (true)
            {
                if (mController.hardDashTracking && mController.target != null)
                {
                    Vector2 currentDir = mController.Rb.linearVelocity.normalized;
                    Vector2 toPlayer = (mController.target.position - mController.transform.position).normalized;
                    Vector2 trackDir = Vector2.Lerp(currentDir, toPlayer,
                        mController.dashTrackingStrength * Time.deltaTime);
                    mController.Rb.linearVelocity = trackDir.normalized * mController.DashSpeed;
                }

                Vector2 moveDir = mController.Rb.linearVelocity.normalized;
                RaycastHit2D wallHit = Physics2D.Raycast(mController.transform.position, moveDir, 1.0f, mController.obstacleLayer);
                if (wallHit.collider != null)
                {
                    hitWall = true;
                    break;
                }

                float traveled = Vector2.Distance(mController.transform.position, dashStartPos);
                float distToPlayer = mController.target != null
                    ? Vector2.Distance(mController.transform.position, mController.target.position)
                    : float.MaxValue;

                if (distToPlayer <= mController.meleeRange)
                {
                    break;
                }
                if (traveled >= mController.dashMaxDistance)
                {
                    break;
                }

                await UniTask.Yield(PlayerLoopTiming.Update, token);
            }

            mController.Rb.linearVelocity = Vector2.zero;
            mController.IgnorePlayerCollision(false);

            if (hitWall)
            {
                mController.StartDashCooldown();
                mController.ChangeState(new SaberObserveState(mController));
                return;
            }

            if (mController.target != null)
            {
                Vector2 faceDir = (mController.target.position - mController.transform.position).normalized;
                mController.ForceFacing(faceDir);
            }

            int damage = mController.Status.AdjustedAttackPower + mController.DashBonusDamage;
            mController.SetWeaponActive(true, damage);
            mController.Anim.SetTrigger("DashAttack");

            if (mController.meleeAttackSound != null)
            {
                AudioManager.Instance.Pitch(Random.Range(0.9f, 1.1f));
                AudioManager.Instance.PlaySE(mController.meleeAttackSound);
            }

            await UniTask.Delay(
                TimeSpan.FromSeconds(mController.dashAttackedWaitDuration), cancellationToken: token);

            mController.SetWeaponActive(false, 0);
            mController.ChangeState(new SaberObserveState(mController));
        }
        catch (OperationCanceledException) { }
        finally
        {
            linkedCts?.Dispose();
            if (mController != null)
            {
                mController.StartDashCooldown();
                mController.SetStunRatio(0f);
                mController.SetNoStun(false);
                mController.Anim.SetBool("Charge", false);
                mController.SetWeaponActive(false, 0);
                mController.IgnorePlayerCollision(false);
            }
        }
    }

    public override void Exit()
    {
        _cts?.Cancel();
        _cts?.Dispose();
        _cts = null;

        if (mController != null)
        {
            mController.StartDashCooldown();
            mController.SetStunRatio(0f);
            mController.SetNoStun(false);
            mController.Anim.SetBool("Charge", false);
            mController.SetWeaponActive(false, 0);
            mController.IgnorePlayerCollision(false);
        }
    }
}

public class SaberSlashWaveState : SaberBaseState
{
    private CancellationTokenSource _cts;

    public SaberSlashWaveState(SaberController core) : base(core) { }

    public override void Enter()
    {
        mController.ShouldAutoFacing = false;
        mController.Rb.linearVelocity = Vector2.zero;
        _cts = new CancellationTokenSource();
        SlashWaveSequence().Forget();
    }

    public override void Exit()
    {
        _cts?.Cancel();
        _cts?.Dispose();
        _cts = null;
    }

    private async UniTaskVoid SlashWaveSequence()
    {
        if (_cts == null) return;
        var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(_cts.Token, mController.GetCancellationTokenOnDestroy());
        var token = linkedCts.Token;
        try
        {
            if (!mController.HasLineOfSight(mController.target))
            {
                mController.ChangeState(new SaberObserveState(mController));
                return;
            }

            if (mController.target != null)
            {
                Vector2 toPlayer = (mController.target.position - mController.transform.position).normalized;
                mController.ForceFacing(toPlayer);
            }

            if (mController.slashWaveChargeEffect != null)
                EffectManager.Instance.PlayEffect(mController.slashWaveChargeEffect, mController.transform.position);

            mController.Anim.SetBool("Charge", true);

            await UniTask.Delay(
                TimeSpan.FromSeconds(mController.slashWaveChargeTime), cancellationToken: token);

            mController.Anim.SetBool("Charge", false);

            mController.Anim.SetInteger("comboIndex", 1);
            mController.Anim.SetTrigger("Attack");

            await UniTask.Delay(
                TimeSpan.FromSeconds(0.25f), cancellationToken: token);

            if (mController.target != null)
            {
                Vector2 dir1 = (mController.target.position - mController.transform.position).normalized;
                mController.ForceFacing(dir1);
                SpawnSlashWave(dir1);
            }

            mController.Anim.SetInteger("comboIndex", 2);
            mController.Anim.SetTrigger("Attack");

            await UniTask.Delay(
                TimeSpan.FromSeconds(0.25f), cancellationToken: token);

            if (mController.target != null)
            {
                Vector2 dir2 = (mController.target.position - mController.transform.position).normalized;
                mController.ForceFacing(dir2);
                SpawnSlashWave(dir2);
            }

            await UniTask.Delay(
                TimeSpan.FromSeconds(0.3f), cancellationToken: token);

            mController.StartSlashWaveCooldown();
            mController.Anim.SetInteger("comboIndex", 0);

            mController.ChangeState(new SaberObserveState(mController));
        }
        catch (OperationCanceledException) { }
        finally
        {
            linkedCts?.Dispose();
            if (mController != null)
                mController.Anim.SetInteger("comboIndex", 0);
        }
    }

    private void SpawnSlashWave(Vector2 dir)
    {
        if (mController.slashWavePrefab == null) return;

        float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
        Quaternion rot = Quaternion.Euler(0f, 0f, angle + 180f);

        GameObject obj = ObjectPoolManager.Instance.GetObject(
            mController.slashWavePrefab, mController.transform.position, rot);

        SaberSlashWaveBullet wave = obj.GetComponent<SaberSlashWaveBullet>();
        if (wave != null)
        {
            wave.homingStrength = mController.SlashWaveHomingStrength;
            wave.speed = mController.SlashWaveSpeed;
            wave.SetColor(mController.weaponColor);
            wave.Initialize(mController.target);
        }

        if (mController.slashWaveFireSound != null)
            AudioManager.Instance.PlaySE(mController.slashWaveFireSound);
    }
}

public class SaberStunState : SaberBaseState
{
    private float _duration;
    private float _timer;

    public SaberStunState(SaberController core, float duration) : base(core)
    {
        _duration = duration;
    }

    public override void Enter()
    {
        mController.SetWeaponActive(false, 0);
        _timer = 0f;
    }

    public override void Update()
    {
        _timer += Time.deltaTime;
        mController.Rb.linearVelocity = Vector2.Lerp(
            mController.Rb.linearVelocity, Vector2.zero, Time.deltaTime * 5f);

        if (_timer >= _duration)
        {
            mController.ChangeState(new SaberObserveState(mController));
        }
    }
}
