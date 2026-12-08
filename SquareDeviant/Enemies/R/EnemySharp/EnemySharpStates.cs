using UnityEngine;
using Cysharp.Threading.Tasks;
using System.Collections.Generic;
using System;
using Random = UnityEngine.Random;
using Object = UnityEngine.Object;

public class EnemySharpState : S_EnemyState
{
    protected EnemySharpController mController;
    public EnemySharpState(EnemySharpController controller) : base(controller)
    {
        mController = controller as EnemySharpController;
    }

    public virtual void OnHitboxStart() { }
    public virtual void OnHitboxEnd() { }
    public virtual void OnAttackFinished() { }


    protected bool CheckAndReflectWideShot()
    {
        if (mController == null || mController.currentReflectCooldown > 0f) return false;

        Collider2D bb = mController.GetIncomingWideShot(mController.reflectDetectRadius);
        if (bb != null)
        {
            mController.currentReflectCooldown = mController.reflectCooldown;

            if (Random.Range(0, 100) < mController.reflectChance)
            {
                Vector2 dir = (bb.transform.position - mController.transform.position).normalized;
                mController.ForceFacing(dir);
                mController.ChangeState(new EnemySharpParryState(mController, 1));
                return true;
            }
        }
        return false;
    }
}

public class EnemySharpIdleState : EnemySharpState
{
    private float _timer;

    public EnemySharpIdleState(EnemySharpController controller) : base(controller) { }

    public override void Enter()
    {
        mController.Rb.linearVelocity = Vector2.zero;
        mController.SetCanEvasion(true);
        mController.Anim.SetInteger("comboIndex", 0);
        _timer = 0f;
    }

    public override void Update()
    {
        _timer += Time.deltaTime;
        if (CheckAndReflectWideShot()) return;
        // プレイヤーに攻撃の予兆や隙を認識させるため、行動前に一定のインターバルを設ける
        if (_timer < 0.5f) return;

        if (mController.target == null) return;

        DecideNextAction();
    }

    private void DecideNextAction()
    {
        float dist = Vector2.Distance(mController.transform.position, mController.target.position);


        if (mController != null && mController.CanUseUltimate())
        {
            mController.ChangeState(new EnemySharpUltimateState(mController));
            return;
        }

        // 特殊行動の連続使用を防ぐため、一定確率でのみスキル発動を判定し、失敗時は通常行動へ移行する
        if (mController != null)
        {
            bool trySpecial = Random.value < mController.specialAbilityChance;

            if (trySpecial)
            {
                var availableSkills = new System.Collections.Generic.List<int>();

                if (mController.CheckAbilityAvailable(0)) availableSkills.Add(0);

                if (mController.CurrentPhase >= 2 && mController.CheckAbilityAvailable(1)) availableSkills.Add(1);

                if (availableSkills.Count > 0)
                {
                    int skillIdx = availableSkills[Random.Range(0, availableSkills.Count)];
                    mController.UseAbility(skillIdx);
                    mController.ChangeState(new EnemySharpSpecialState(mController, skillIdx));
                    return;
                }
            }
        }

        if (dist <= mController.normalAttackRange)
        {
            if (mController.CurrentPhase >= 2 && Random.value < mController.preAttackEvasionChance)
            {
                mController.ChangeState(new EnemySharpPreAttackEvasionState(mController));
            }
            else
            {
                mController.ChangeState(new EnemySharpNormalAttackState(mController, 1));
            }
        }
        else
        {
            mController.ChangeState(new EnemySharpChaseState(mController));
        }
    }
}

public class EnemySharpChaseState : EnemySharpState
{
    private float _timer;

    public EnemySharpChaseState(EnemySharpController controller) : base(controller) { }

    public override void Enter()
    {
        mController.SetCanEvasion(true);
    }

    public override void Update()
    {
        if (mController.target == null)
        {
            mController.ChangeState(new EnemySharpIdleState(mController));
            return;
        }

        if (CheckAndReflectWideShot()) return;

        // プレイヤーの攻撃を能動的に避けることで、接近へのプレッシャーを強める
        if (mController.CanEvasion)
        {
            Collider2D proj = mController.GetIncomingProjectile(3.0f);
            if (proj != null)
            {
                mController.ChangeState(new EnemySharpEvasionState(mController));
                return;
            }
        }

        float dist = Vector2.Distance(mController.transform.position, mController.target.position);
        if (dist <= mController.normalAttackRange)
        {
            if (mController.CurrentPhase >= 2 && Random.value < mController.preAttackEvasionChance)
            {
                mController.ChangeState(new EnemySharpPreAttackEvasionState(mController));
            }
            else
            {
                mController.ChangeState(new EnemySharpNormalAttackState(mController, 1));
            }
            return;
        }
        else if (dist <= mController.dashAttackRange && mController.CanDashAttack)
        {
            mController.ChangeState(new EnemySharpDashAttackState(mController, 1));
            return;
        }
    }

    public override void FixedUpdate()
    {
        if (mController.target == null) return;

        float dist = Vector2.Distance(mController.transform.position, mController.target.position);
        Vector2 dir = (mController.target.position - mController.transform.position).normalized;

        float targetSpeed = mController.normalMoveSpeed;

        // プレイヤーから離れすぎている場合は接近速度を上げ、テンポの低下を防ぐ
        if (mController.CurrentPhase >= 2 && dist > mController.fastMoveRange)
        {
            targetSpeed = mController.fastMoveSpeed;
        }

        mController.Rb.linearVelocity = dir * targetSpeed;

        mController.ForceFacing(dir);
    }
}


public class EnemySharpNormalAttackState : EnemySharpState
{
    private int _comboIndex;
    private bool _nextComboQueued = false;
    private float _timer;
    private bool _isHitboxActive = false;
    private bool _isAttackFinished = false;

    public override void OnHitboxStart() { _isHitboxActive = true; }
    public override void OnHitboxEnd() 
    { 
        _isHitboxActive = false; 
        if (mController != null) mController.SetWeaponActive(false, 0); 
    }
    public override void OnAttackFinished() { _isAttackFinished = true; }


    public EnemySharpNormalAttackState(EnemySharpController core, int comboIndex) : base(core)
    {
        _comboIndex = comboIndex;
    }

    public override void Enter()
    {
        mController.Rb.linearVelocity = Vector2.zero;
        _timer = 0f;
        _isHitboxActive = false;
        _isAttackFinished = false;

        mController.Anim.SetTrigger("Attack");
        mController.Anim.SetInteger("comboIndex", _comboIndex);

        SetupComboBehavior();

        if (mController.meleeAttackSound != null)
        {
            AudioManager.Instance.PlaySE(mController.meleeAttackSound, 0.7f);
        }
    }

    private void SetupComboBehavior()
    {
        Vector2 dir = Vector2.down;
        if (mController.target != null)
            dir = (mController.target.position - mController.transform.position).normalized;

        switch (mController.CurrentPhase)
        {
            case 1:
                _nextComboQueued = false;
                mController.Rb.linearVelocity = dir * 7.5f;
                break;
            case 2:
                _nextComboQueued = true;
                mController.Rb.linearVelocity = dir * 7.5f;
                break;
        }
    }

    public override void Update()
    {
        _timer += Time.deltaTime;

        if (_isHitboxActive)
        {
            int damage = 20 + (_comboIndex * 5);
            if (mController.Status != null && mController.Status.Data != null)
            {
                damage = mController.Status.AdjustedAttackPower + (_comboIndex * 5);
            }
            mController.SetWeaponActive(true, damage);


            Collider2D bb = mController.GetIncomingWideShot(mController.normalAttackRange);
            if (bb != null)
            {
                Rigidbody2D bbRb = bb.GetComponent<Rigidbody2D>();
                if (bbRb != null && Vector2.Dot(bbRb.linearVelocity, (mController.transform.position - bb.transform.position)) > 0)
                {
                    PlayerBullet pBullet = bb.GetComponent<PlayerBullet>();
                    if (pBullet != null)
                    {
                        Vector2 reflectDir = -bbRb.linearVelocity.normalized;
                        if (mController.target != null)
                        {
                            reflectDir = (mController.target.position - bb.transform.position).normalized;
                        }
                        pBullet.Reflect(reflectDir * bbRb.linearVelocity.magnitude * 1.5f);
                    }
                }
            }
        }
        else
        {
            mController.SetWeaponActive(false, 0);
        }

        float dist = Vector2.Distance(mController.transform.position, mController.target.position);
        if (!_nextComboQueued && _isHitboxActive && dist <= mController.normalAttackRange)
        {
            _nextComboQueued = true;
        }

        if (_comboIndex == 1 && !_isHitboxActive && _timer > 0.2f)
        {
            mController.Rb.linearVelocity = Vector2.Lerp(mController.Rb.linearVelocity, Vector2.zero, Time.deltaTime * 10f);
        }

        if (_isAttackFinished || _timer > 2.0f) // フェイルセーフとして長めのタイマーを残す
        {
            CheckNextCombo();
        }
    }

    private void CheckNextCombo()
    {
        if (_nextComboQueued && _comboIndex < 2)
        {
            mController.ChangeState(new EnemySharpNormalAttackState(mController, _comboIndex + 1));
        }
        else
        {
            mController.ChangeState(new EnemySharpIdleState(mController));
        }
    }

    public override void Exit()
    {
        mController.SetWeaponActive(false, 0);
    }
}

public class EnemySharpDashAttackState : EnemySharpState
{
    private int _comboIndex;
    private float _timer;
    private bool _hasDashed;
    private bool _isHitboxActive = false;
    private bool _isAttackFinished = false;

    public override void OnHitboxStart() { _isHitboxActive = true; }
    public override void OnHitboxEnd() 
    { 
        _isHitboxActive = false; 
        if (mController != null) mController.SetWeaponActive(false, 0); 
    }
    public override void OnAttackFinished() { _isAttackFinished = true; }

    public EnemySharpDashAttackState(EnemySharpController core, int comboIndex) : base(core)
    {
        _comboIndex = comboIndex;
    }

    public override void Enter()
    {
        mController.SetCanEvasion(false);
        _timer = 0f;
        _hasDashed = false;
        _isHitboxActive = false;
        _isAttackFinished = false;

        // ダッシュ前のタメ動作を作ることで、プレイヤーに回避のタイミングを予測させる
        mController.Rb.linearVelocity = Vector2.zero;

        mController.Anim.SetInteger("comboIndex", _comboIndex);
        mController.Anim.SetTrigger("Attack");
    }

    public override void Update()
    {
        _timer += Time.deltaTime;

        if (!_isHitboxActive && !_hasDashed)
        {
            if (mController.target != null)
            {
                Vector2 dir = (mController.target.position - mController.transform.position).normalized;
                mController.ForceFacing(dir);
            }
        }
        else if (_isHitboxActive)
        {
            if (!_hasDashed)
            {
                if (mController.dashSound != null)
                {
                    AudioManager.Instance.Pitch(Random.Range(0.9f, 1.1f));
                    AudioManager.Instance.PlaySE(mController.dashSound);
                }
                StartDashMovement();
                _hasDashed = true;
            }

            int damage = mController.Status.AdjustedAttackPower + (_comboIndex * 5);
            mController.SetWeaponActive(true, damage);
        }
        else if (!_isHitboxActive && _hasDashed)
        {
            mController.SetWeaponActive(false, 0);
        }
        
        if (_isAttackFinished || _timer > 3.0f) // フェイルセーフ
        {
            CheckNextCombo();
        }
    }

    private void StartDashMovement()
    {
        mController.IgnorePlayerCollision(true);

        Vector2 dashDir = (mController.target.position - mController.transform.position).normalized;
        mController.ForceFacing(dashDir);

        mController.Rb.linearVelocity = dashDir * mController.dashAttackSpeed;

        Debug.Log($">> ダッシュ発動！ 方向:{dashDir}");
    }

    private void HandleStateEnd()
    {
        if (_comboIndex < 2 && mController.CurrentPhase >= 2)
        {
            mController.ChangeState(new EnemySharpDashAttackState(mController, _comboIndex + 1));
        }
        else
        {
            mController.ChangeState(new EnemySharpFreezeState(mController));
        }
    }

    private void CheckNextCombo()
    {
        if (_comboIndex < 2 && mController.CurrentPhase >= 2)
        {
            mController.ChangeState(new EnemySharpDashAttackState(mController, _comboIndex + 1));
        }
        else
        {
            mController.ChangeState(new EnemySharpFreezeState(mController));
        }
    }

    public override void Exit()
    {
        mController.IgnorePlayerCollision(false);

        mController.SetWeaponActive(false, 0);
    }
}

public class EnemySharpFreezeState : EnemySharpState
{
    private float _timer;

    public EnemySharpFreezeState(EnemySharpController controller) : base(controller) { }

    public override void Enter()
    {
        mController.dashCoolDown = 5.0f;
        mController.CanDashAttack = false;

        mController.SetCanEvasion(false);
        _timer = 0f;

        mController.Rb.linearVelocity = Vector2.zero;

        Debug.Log("[Freeze] 硬直中...");
    }

    public override void Update()
    {
        _timer += Time.deltaTime;

        if (_timer >= mController.freezeDuration)
        {
            Debug.Log("[Freeze] 硬直解除 -> Idle");
            mController.ChangeState(new EnemySharpIdleState(mController));
        }
    }
}

public class EnemySharpParryState : EnemySharpState
{
    private int _comboIndex;
    private float _timer;

    private bool _isAttackFinished = false;
    public override void OnAttackFinished() { _isAttackFinished = true; }

    public EnemySharpParryState(EnemySharpController core, int comboIndex) : base(core)
    {
        _comboIndex = comboIndex;
    }

    public override void Enter()
    {
        mController.Rb.linearVelocity = Vector2.zero;
        _timer = 0f;
        _isAttackFinished = false;

        mController.Anim.SetTrigger("Parry");
        mController.Anim.SetInteger("comboIndex", _comboIndex);

        if (mController.meleeAttackSound != null)
        {
            AudioManager.Instance.PlaySE(mController.meleeAttackSound, 0.7f);
        }
    }

    public override void Update()
    {
        _timer += Time.deltaTime;
        Collider2D bb = mController.GetIncomingWideShot(mController.normalAttackRange);
        if (bb != null)
        {
            Rigidbody2D bbRb = bb.GetComponent<Rigidbody2D>();
            if (bbRb != null && Vector2.Dot(bbRb.linearVelocity, mController.transform.position - bb.transform.position) > 0)
            {
                PlayerBullet pBullet = bb.GetComponent<PlayerBullet>();
                if (pBullet != null)
                {
                    Vector2 reflectDir = -bbRb.linearVelocity.normalized;
                    if (mController.target != null)
                    {
                        reflectDir = (mController.target.position - bb.transform.position).normalized;
                    }
                    EffectManager.Instance.PlayEffect(mController.parryEffect, bb.gameObject.transform.position);
                    pBullet.Reflect(reflectDir * bbRb.linearVelocity.magnitude * 1.5f);
                }
            }
        }
        if (_isAttackFinished)
        {
            mController.ChangeState(new EnemySharpIdleState(mController));
        }
    }

    public override void Exit()
    {
        mController.SetWeaponActive(false, 0);
    }
}

public class EnemySharpEvasionState : EnemySharpState
{
    public EnemySharpEvasionState(EnemySharpController core) : base(core) { }

    public override void Enter()
    {
        mController.IgnorePlayerCollision(true);
        EvasionSequence().Forget();
    }

    public override void Exit()
    {
        mController.IgnorePlayerCollision(false);
    }

    private async UniTaskVoid EvasionSequence()
    {
        var token = mController.GetCancellationTokenOnDestroy();
        try
        {
            mController.CanEvasion = false;

            if (mController.evasionSound != null) AudioManager.Instance.PlaySE(mController.evasionSound);
            if (mController.trail != null) mController.trail.enabled = true;

            // プレイヤーからの弾道を予測し、被弾確率の低い方向を動的に選択する
            Vector2 forbiddenAxis = Vector2.zero;
            Collider2D threat = mController.GetIncomingProjectile(5.0f);

            if (threat != null)
            {
                Rigidbody2D bulletRb = threat.GetComponent<Rigidbody2D>();
                if (bulletRb != null)
                {

                    Vector2 bulletVel = bulletRb.linearVelocity.normalized;

                    // 弾が横移動 (|x| > |y|) なら、横への回避は危険 -> 縦に逃げるべき
                    if (Mathf.Abs(bulletVel.x) > Mathf.Abs(bulletVel.y))
                    {
                        forbiddenAxis = Vector2.right;
                    }
                    // 弾が縦移動 (|y| > |x|) なら、縦への回避は危険 -> 横に逃げるべき
                    else
                    {
                        forbiddenAxis = Vector2.up;
                    }
                }
            }

            float distToLeft = Mathf.Abs(mController.transform.position.x - mController.minScreenX);
            float distToRight = Mathf.Abs(mController.transform.position.x - mController.maxScreenX);
            float distToBottom = Mathf.Abs(mController.transform.position.y - mController.minScreenY);
            float distToTop = Mathf.Abs(mController.transform.position.y - mController.maxScreenY);

            Vector2 evadeDir = Vector2.zero;
            float maxDist = -1f;

            if (forbiddenAxis.x == 0)
            {
                if (distToLeft > maxDist)
                {
                    maxDist = distToLeft;
                    evadeDir = Vector2.left;
                }
                if (distToRight > maxDist)
                {
                    maxDist = distToRight;
                    evadeDir = Vector2.right;
                }
            }

            if (forbiddenAxis.y == 0)
            {
                if (distToBottom > maxDist)
                {
                    maxDist = distToBottom;
                    evadeDir = Vector2.down;
                }
                if (distToTop > maxDist)
                {
                    maxDist = distToTop;
                    evadeDir = Vector2.up;
                }
            }

            // 万が一、脅威が見つからなかった場合（nullだった時など）は従来のロジックで全方向チェック
            if (evadeDir == Vector2.zero)
            {
                evadeDir = (distToLeft > distToRight) ? Vector2.left : Vector2.right;
            }

            Vector2 startPos = mController.transform.position;
            Vector2 targetPos = startPos + (evadeDir * mController.evasionDistance);

            targetPos.x = Mathf.Clamp(targetPos.x, mController.minScreenX, mController.maxScreenX);
            targetPos.y = Mathf.Clamp(targetPos.y, mController.minScreenY, mController.maxScreenY);

            float elapsed = 0f;

            while (elapsed < mController.evasionInterval)
            {
                elapsed += Time.fixedDeltaTime;
                float t = elapsed / mController.evasionInterval;

                Vector2 currentFrameTarget = Vector2.Lerp(startPos, targetPos, t);

                // Rigidbodyを使ってその位置へ移動（壁のめり込みなどを防ぎつつ移動）
                mController.Rb.MovePosition(currentFrameTarget);

                await UniTask.Yield(PlayerLoopTiming.FixedUpdate, cancellationToken: token);
            }
            await UniTask.Yield(PlayerLoopTiming.FixedUpdate, cancellationToken: token);

            mController.Rb.MovePosition(targetPos);
            mController.ChangeState(new EnemySharpChaseState(mController));
        }
        finally
        {
            mController.Rb.linearVelocity = Vector2.zero;
            if (mController != null && mController.trail != null) mController.trail.enabled = false;
        }
    }
}

public class EnemySharpSpecialState : EnemySharpState
{
    private int _skillId;

    public EnemySharpSpecialState(EnemySharpController controller, int skillId) : base(controller)
    {
        _skillId = skillId;
    }

    public override void Enter()
    {
        mController.Rb.linearVelocity = Vector2.zero;
        mController.SetCanEvasion(false);
        ExecuteSkill().Forget();
    }

    private async UniTaskVoid ExecuteSkill()
    {
        var token = mController.GetCancellationTokenOnDestroy();

        Vector3 startPos = mController.transform.position;
        try
        {

            if (_skillId == 0)
            {
                await mController.FadeOutSequence();

                for (int w = 0; w < mController.executeCount; w++)
                {
                    if (mController.target == null) break;

                    Vector3 targetPos = mController.target.position;
                    Vector3 spawnPos = targetPos + (Vector3)Random.insideUnitCircle * 1.0f;
                    Quaternion rot = Quaternion.Euler(0, 0, Random.Range(0f, 360f));
                    Vector3 scale = new Vector3(Random.Range(5f, 10f), 8f, 1f);

                    mController.SpawnSlash(spawnPos, rot, scale).Forget();

                    await UniTask.Delay(TimeSpan.FromSeconds(mController.executeInterval), cancellationToken: token);
                }

                await UniTask.Delay(TimeSpan.FromSeconds(0.5f), cancellationToken: token);

                await mController.FadeInSequence(startPos);

                mController.ChangeState(new EnemySharpIdleState(mController));
                return;
            }

            // Sp2: 姿を消してプレイヤーのランダム方向からダッシュ攻撃
            else if (_skillId == 1)
            {
                await mController.FadeOutSequence();

                if (mController.target != null)
                {
                    Vector2 randomDir = Random.insideUnitCircle.normalized;
                    Vector3 ambushPos = mController.target.position + (Vector3)randomDir * 5.0f;

                    ambushPos.x = Mathf.Clamp(ambushPos.x, mController.minScreenX, mController.maxScreenX);
                    ambushPos.y = Mathf.Clamp(ambushPos.y, mController.minScreenY, mController.maxScreenY);

                    mController.transform.position = ambushPos;

                    Vector2 dirToPlayer = (mController.target.position - ambushPos).normalized;
                    mController.ForceFacing(dirToPlayer);
                }

                float totalDuration = mController.beforeFreezeDuration + mController.dashAttackDuration;
                mController.FadeAlpha(0f, 1f, totalDuration).Forget();

                mController.SetInvincible(false);
                mController.ChangeState(new EnemySharpDashAttackState(mController, 1));
                return;
            }
        }
        finally
        {
            if (mController != null)
            {
                mController.SetInvincible(false);
                mController.SetAlpha(1f);
            }
        }
    }
}

public class EnemySharpPreAttackEvasionState : EnemySharpState
{
    private float _timer;
    private Vector2 _startPos;
    private Vector2 _targetPos;
    private float _duration;

    public EnemySharpPreAttackEvasionState(EnemySharpController core) : base(core) { }

    public override void Enter()
    {
        mController.SetCanEvasion(false);
        _timer = 0f;
        _startPos = mController.transform.position;
        _duration = mController.preAttackEvasionDuration;

        CalculateEvasionTarget();

        if (mController.trail != null) mController.trail.enabled = true;
        // 回避音
        if (mController.evasionSound != null) AudioManager.Instance.PlaySE(mController.evasionSound);
    }

    private void CalculateEvasionTarget()
    {
        if (mController.target == null)
        {
            _targetPos = _startPos;
            return;
        }

        Vector2 playerForward = mController.target.up;
        Vector2 playerPos = mController.target.position;

        // 候補地点: 背後、左、右 (プレイヤーから見て)
        Vector2[] candidates = new Vector2[]
        {
            playerPos - (playerForward * mController.preAttackEvasionDistance),
            playerPos - (Vector2)(mController.target.right * mController.preAttackEvasionDistance),
            playerPos + (Vector2)(mController.target.right * mController.preAttackEvasionDistance)
        };

        Vector2 chosenOffset = candidates[Random.Range(0, candidates.Length)];

        _targetPos.x = Mathf.Clamp(chosenOffset.x, mController.minScreenX, mController.maxScreenX);
        _targetPos.y = Mathf.Clamp(chosenOffset.y, mController.minScreenY, mController.maxScreenY);
    }

    public override void Update()
    {
        _timer += Time.deltaTime;

        if (_timer < _duration)
        {
            float t = _timer / _duration;
            t = 1f - (1f - t) * (1f - t);

            Vector2 currentPos = Vector2.Lerp(_startPos, _targetPos, t);
            mController.Rb.MovePosition(currentPos);

            if (mController.target != null)
            {
                Vector2 dir = (mController.target.position - mController.transform.position).normalized;
                mController.ForceFacing(dir);
            }
        }
        else
        {
            mController.Rb.MovePosition(_targetPos);
            FinishEvasion();
        }
    }

    private void FinishEvasion()
    {
        if (mController.trail != null) mController.trail.enabled = false;
        mController.Rb.linearVelocity = Vector2.zero;

        mController.ChangeState(new EnemySharpNormalAttackState(mController, 1));
    }
}

public class EnemySharpUltimateState : EnemySharpState
{
    public EnemySharpUltimateState(EnemySharpController core) : base(core) { }

    public override void Enter()
    {
        if (mController != null) mController.Status.ConsumeSpecialGauge();
        SlashFlash().Forget();
    }

    private async UniTask SlashFlash()
    {
        var token = mController.GetCancellationTokenOnDestroy();
        try
        {
            await mController.PlaySpecialReadySequence();

            float worldHalfW = (mController.maxScreenX - mController.minScreenX) / 2.0f;
            float worldHalfH = (mController.maxScreenY - mController.minScreenY) / 2.0f;
            float attackRangeX = worldHalfW * 0.6f;
            float attackRangeY = worldHalfH * 0.6f;

            Vector3 startPos = mController.transform.position;

            await mController.FadeOutSequence();

            for (int w = 0; w < mController.phase1Waves; w++)
            {
                AudioManager.Instance.PlaySE(mController.warningSound, 0.6f);

                for (int i = 0; i < mController.simultaneousCount; i++)
                {
                    Vector3 pos = GetRandomPos(attackRangeX, attackRangeY);
                    Quaternion rot = Quaternion.Euler(0, 0, Random.Range(0f, 360f));
                    Vector3 scale = new Vector3(Random.Range(5f, 7.5f), 8f, 1f);

                    mController.SpawnSlash(pos, rot, scale).Forget();
                }
                await UniTask.Delay(TimeSpan.FromSeconds(mController.phase1WaveInterval), cancellationToken: token);
            }

            for (int i = 0; i < mController.phase2Waves; i++)
            {
                Vector3 pos = GetRandomPos(attackRangeX, attackRangeY);
                Quaternion rot = Quaternion.Euler(0, 0, Random.Range(0f, 360f));
                Vector3 scale = new Vector3(Random.Range(5f, 7.5f), 8f, 1f);

                mController.SpawnSlash(pos, rot, scale).Forget();
                await UniTask.Delay(TimeSpan.FromSeconds(mController.phase2WaveInterval), cancellationToken: token);
            }

            await UniTask.Delay(TimeSpan.FromSeconds(1.0f), cancellationToken: token);

            await mController.FadeInSequence(startPos);
            mController.ChangeState(new EnemySharpIdleState(mController));
        }
        finally
        {
            if (mController != null)
            {
                mController.SetInvincible(false);
                mController.SetAlpha(1f);
            }
        }
    }

    private Vector3 GetRandomPos(float rangeX, float rangeY)
    {
        Vector3 center = Vector3.zero;
        if (Camera.main != null) center = Camera.main.transform.position;
        center.z = 0;
        float x = Random.Range(-rangeX, rangeX);
        float y = Random.Range(-rangeY, rangeY);
        return center + new Vector3(x, y, 0);
    }
}

public class EnemySharpStunState : EnemySharpState
{
    private float _duration;
    public EnemySharpStunState(EnemySharpController core, float duration) : base(core) { _duration = duration; }
    public override void Update()
    {
        _duration -= Time.deltaTime;
        if (_duration <= 0) mController.ChangeState(new EnemySharpIdleState(mController));
    }
}
