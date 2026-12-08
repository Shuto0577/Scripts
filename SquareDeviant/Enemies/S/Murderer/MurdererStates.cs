using UnityEngine;
using Cysharp.Threading.Tasks;
using System.Threading;

public class MurdererBaseState : S_EnemyState
{
    protected MurdererController mController;

    public MurdererBaseState(MurdererController controller) : base(controller)
    {
        mController = controller as MurdererController;
    }

    protected async UniTaskVoid FireSideSpark(CancellationToken token, float duration, Vector2 forwardDir, bool isRight)
    {
        float elapsed = 0f;
        float fireRate = 0.1f;
        float fireTimer = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            fireTimer += Time.deltaTime;

            if (fireTimer >= fireRate)
            {
                fireTimer = 0f;
                float angle = isRight ? 90f : -90f;
                Vector2 sideDir = (Quaternion.Euler(0, 0, angle) * forwardDir).normalized;

                int amount = 2;
                for (int i = 0; i < amount; i++)
                {
                    float spread = 15f;
                    float rndAngle = Random.Range(-spread, spread);
                    Vector2 finalDir = (Quaternion.Euler(0, 0, rndAngle) * sideDir).normalized;

                    BulletPattern.FireLine(
                        mController.sparkBulletPrefab,
                        mController.transform.position,
                        1,
                        finalDir,
                        Random.Range(10f, 15f),
                        0f
                    );
                }
            }
            await UniTask.Yield(PlayerLoopTiming.Update, token);
        }
    }
}

public class MurdererIdleState : MurdererBaseState
{
    private float _timer;

    public MurdererIdleState(MurdererController controller) : base(controller) { }

    public override void Enter()
    {
        mController.Rb.linearVelocity = Vector2.zero;
        _timer = 0f;
        if (mController.chainSawSound != null)
        {
            mController.PlayLoopSound(mController.chainSawSound, 0.05f);
        }
        mController.SetNoStun(false);
    }

    public override void Update()
    {
        _timer += Time.deltaTime;
        // 即座に動き出すのを防ぐための待機
        if (_timer < 0.5f) return;

        if (mController.target == null) return;

        float dist = Vector2.Distance(mController.transform.position, mController.target.position);

        if (mController != null && mController.CanUseUltimate())
        {
            mController.ChangeState(new MurdererUltimateState(mController));
            return;
        }

        if (mController != null && Random.value < mController.specialAbilityChance)
        {
            var availableSkills = new System.Collections.Generic.List<int>();

            if (mController.CheckAbilityAvailable(0)) availableSkills.Add(0);

            if (mController.CurrentPhase >= 2 && mController.CheckAbilityAvailable(1)) availableSkills.Add(1);

            if (mController.CurrentPhase >= 3 && mController.CheckAbilityAvailable(2)) availableSkills.Add(2);

            if (availableSkills.Count > 0)
            {
                int skillIdx = availableSkills[Random.Range(0, availableSkills.Count)];
                mController.UseAbility(skillIdx);
                mController.ChangeState(new MurdererSpecialState(mController, skillIdx));
                return;
            }
        }

        if (dist <= mController.meleeRange)
        {
            mController.ChangeState(new MurdererNormalAttackState(mController, 1));
        }
        else
        {
            mController.ChangeState(new MurdererChaseState(mController));
        }
    }
}

public class MurdererChaseState : MurdererBaseState
{
    private float _timer;
    public MurdererChaseState(MurdererController controller) : base(controller) { }

    public override void Enter()
    {
        mController.SetNoStun(false);

        if (mController.chainSawSound != null)
        {
            mController.PlayLoopSound(mController.chainSawSound, 0.05f);
        }
    }

    public override void Update()
    {
        Debug.Log($"ChaseState: Target {mController.target}");
        if (mController.target == null)
        {
            mController.ChangeState(new MurdererIdleState(mController));
            return;
        }

        float dist = Vector2.Distance(mController.transform.position, mController.target.position);
        if (dist <= mController.meleeRange)
        {
            mController.ChangeState(new MurdererNormalAttackState(mController, 1));
            return;
        }
    }

    public override void FixedUpdate()
    {
        Vector2 dir = (mController.target.position - mController.transform.position).normalized;
        mController.Rb.linearVelocity = dir * mController.moveSpeed;
    }
}

public class MurdererNormalAttackState : MurdererBaseState
{
    private int _comboIndex;
    private bool _nextComboQueued = false;
    private bool _rushTriggered = false;
    private float _timer;
    private float _duration = 0.4f;
    private float _hitboxStart = 0.2f;
    private float _hitboxEnd = 0.25f;

    public MurdererNormalAttackState(MurdererController controller, int comboIndex) : base(controller)
    {
        _comboIndex = comboIndex;
    }

    public override void Enter()
    {
        mController.Rb.linearVelocity = Vector2.zero;
        _timer = 0f;

        mController.Anim.SetTrigger("Attack");
        mController.Anim.SetInteger("comboIndex", _comboIndex);

        SetupComboBehavior();

        if (mController.chainSawSound != null)
        {
            mController.PlayLoopSound(mController.chainSawSound, 0.05f);
        }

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
                _duration = 0.4f;
                _hitboxStart = 0.2f;
                _hitboxEnd = 0.25f;
                _nextComboQueued = false;
                _rushTriggered = false;
                mController.Rb.linearVelocity = dir * mController.attackFootPower;
                break;
            case 2:
                Debug.Log("N2:確定コンボ");
                _duration = 0.4f;
                _hitboxStart = 0.2f;
                _hitboxEnd = 0.25f;
                _nextComboQueued = true;
                _rushTriggered = false;
                mController.Rb.linearVelocity = dir * mController.attackFootPower;
                break;
            case 3:
                Debug.Log("N3:確定コンボ後、確率で短めの突進");
                _duration = 0.4f;
                _hitboxStart = 0.2f;
                _hitboxEnd = 0.25f;
                _nextComboQueued = true;
                _rushTriggered = Random.Range(0, 100) >= mController.rushChance * 100;
                mController.Rb.linearVelocity = dir * mController.attackFootPower;
                break;
        }
    }

    public override void Update()
    {
        _timer += Time.deltaTime;

        if (_timer >= _hitboxStart && _timer < _hitboxEnd)
        {
            int damage = 10 + (_comboIndex * 2);
            if (mController.Status != null && mController.Status.Data != null)
            {
                damage = mController.Status.AdjustedAttackPower * _comboIndex;
            }
            mController.SetWeaponActive(true, damage);
        }
        else
        {
            mController.SetWeaponActive(false, 0);
        }

        float dist = Vector2.Distance(mController.transform.position, mController.target.position);
        if (!_nextComboQueued && _timer > _duration * 0.5f && dist <= mController.meleeRange)
        {
            _nextComboQueued = true;
        }

        if (_comboIndex == 1 && _timer > 0.2f)
        {
            mController.Rb.linearVelocity = Vector2.Lerp(mController.Rb.linearVelocity, Vector2.zero, Time.deltaTime * 10f);
        }

        if (_timer >= _duration)
        {
            CheckNextCombo();
        }
    }

    private void CheckNextCombo()
    {
        if (_nextComboQueued && _comboIndex < 2)
        {
            mController.ChangeState(new MurdererNormalAttackState(mController, _comboIndex + 1));
        }
        else if (_rushTriggered)
        {
            Debug.Log("Rush実行");
            mController.ChangeState(new MurdererRushState(mController, isLongRush: false));
        }
        else
        {
            mController.ChangeState(new MurdererIdleState(mController));
        }
    }

    public override void Exit()
    {
        mController.SetWeaponActive(false, 0);
        mController.Anim.SetInteger("comboIndex", 0);
    }
}

public class MurdererRushState : MurdererBaseState
{
    private bool _isLongRush;
    private float _timer;
    private float _duration;
    private float _hitboxStart;
    private float _hitboxEnd;
    private Vector2 dir;

    private float bossHomingSpeed = 5f;

    public MurdererRushState(MurdererController controller, bool isLongRush) : base(controller)
    {
        _isLongRush = isLongRush;
    }

    public override void Enter()
    {
        mController.Rb.linearVelocity = Vector2.zero;
        _timer = 0f;
        mController.SetStunRatio(1f);
        mController.SetNoStun(false);
        if (_isLongRush)
        {
            _duration = 1.1f;
            _hitboxStart = 0.5f;
            _hitboxEnd = 1.1f;
        }
        else
        {
            _duration = 0.8f;
            _hitboxStart = 0.2f;
            _hitboxEnd = 0.6f;
        }

        mController.Anim.SetBool("rush", true);
        mController.Anim.SetTrigger("Attack");

        mController.HandleFacing();

        if (mController.rushLoopSound != null)
        {
            mController.PlayLoopSound(mController.rushLoopSound, 1f);
        }

        if (mController.target != null)
        {
            dir = (mController.target.position - mController.transform.position).normalized;
        }
        else
        {
            dir = mController.GetFacingVector();
        }
    }

    public override void Update()
    {
        _timer += Time.deltaTime;

        // ボスランクの場合は難易度を上げるためホーミングする
        if (mController.Status.rank == EnemyRank.Boss && mController.target != null && _timer < _hitboxEnd)
        {
            Vector2 targetDir = (mController.target.position - mController.transform.position).normalized;
            dir = Vector2.Lerp(dir, targetDir, Time.deltaTime * bossHomingSpeed).normalized;
            mController.ForceFacing(dir);
        }

        if (_timer >= _hitboxStart && _timer < _hitboxEnd)
        {
            mController.SetRushHitboxActive(true, mController.Status.AdjustedAttackPower);

            float speed = _isLongRush ? 20f : 15f;
            mController.Rb.linearVelocity = dir * speed;
        }
        else if (_timer >= _hitboxEnd)
        {
            mController.SetRushHitboxActive(false, 0);
            mController.Rb.linearVelocity = Vector2.Lerp(mController.Rb.linearVelocity, Vector2.zero, Time.deltaTime * 10f);
        }

        if (_timer >= _duration)
        {
            if (_isLongRush)
            {
                mController.ChangeState(new MurdererIdleState(mController));
            }
            else
            {
                mController.ChangeState(new MurdererIdleState(mController));
            }
        }
    }

    public override void Exit()
    {
        mController.SetRushHitboxActive(false, 0);
        mController.Anim.SetBool("rush", false);
        mController.SetStunRatio(0f);

        if (mController.rushLoopSound != null)
        {
            mController.StopLoopSound();
        }

        if (mController.rushEndSound != null)
        {
            AudioManager.Instance.PlaySE(mController.rushEndSound, 0.6f);
        }
    }
}

public class MurdererSpecialState : MurdererBaseState
{
    private int _skillId;

    public MurdererSpecialState(MurdererController controller, int skillId) : base(controller)
    {
        _skillId = skillId;
    }

    public override void Enter()
    {
        mController.Rb.linearVelocity = Vector2.zero;
        mController.SetNoStun(true);
        ExecuteSkill().Forget();
    }

    private async UniTaskVoid ExecuteSkill()
    {
        var token = mController.GetCancellationTokenOnDestroy();

        if (_skillId == 0)
        {
            // UniTaskVoid内での遷移のため即切り替え
            mController.ChangeState(new MurdererRushState(mController, isLongRush: true));
            return;
        }
        else if (_skillId == 1)
        {
            mController.Anim.SetBool("rush", true);
            mController.Anim.SetTrigger("Attack");

            // 移動していないため向きを強制更新する
            Vector2 faceDir = Vector2.down;
            if (mController.target != null)
                faceDir = (mController.target.position - mController.transform.position).normalized;
            mController.ForceFacing(faceDir);

            if (mController.rushLoopSound != null)
            {
                mController.PlayLoopSound(mController.rushLoopSound, 1f);
            }

            await UniTask.Delay(500, cancellationToken: token);

            if (mController != null && mController.sparkBulletPrefab != null)
            {
                Vector2 dir = Vector2.down;
                if (mController.target != null)
                    dir = (mController.target.position - mController.transform.position).normalized;

                float firingDuration = 1.0f;
                float fireRate = 0.05f;
                int amountPerShot = 3;
                float fireTimer = 0f;

                while (fireTimer < firingDuration)
                {
                    fireTimer += fireRate;

                    if (mController.Status.rank == EnemyRank.Boss && mController.target != null)
                    {
                        dir = (mController.target.position - mController.transform.position).normalized;
                        mController.ForceFacing(dir);
                    }

                    for (int i = 0; i < amountPerShot; i++)
                    {
                        float angleRange = 30f;
                        float angleOffset = Random.Range(-angleRange, angleRange);
                        float baseAngle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
                        float finalAngle = baseAngle + angleOffset;
                        Vector2 shotDir = new Vector2(Mathf.Cos(finalAngle * Mathf.Deg2Rad), Mathf.Sin(finalAngle * Mathf.Deg2Rad));

                        BulletPattern.FireLine(
                            mController.sparkBulletPrefab,
                            mController.transform.position,
                            1,
                            shotDir,
                            Random.Range(10f, 15f),
                            0f
                        );
                    }
                    await UniTask.Delay(System.TimeSpan.FromSeconds(fireRate), cancellationToken: token);
                }

                mController.SetRushHitboxActive(true, mController.Status.AdjustedAttackPower);

                mController.SetRushHitboxActive(false, 0);
            }
            mController.Anim.SetBool("rush", false);

            if (mController.rushLoopSound != null)
            {
                mController.StopLoopSound();
            }

            if (mController.rushEndSound != null)
            {
                AudioManager.Instance.PlaySE(mController.rushEndSound);
            }
            mController.ChangeState(new MurdererIdleState(mController));
        }
        else if (_skillId == 2)
        {
            await UniTask.Delay(50, cancellationToken: token);
            mController.SetRushHitboxActive(true, mController.Status.AdjustedAttackPower);
            mController.Anim.SetBool("rush", true);
            mController.Anim.SetTrigger("Attack");
            mController.rotationTrail.enabled = true;
            for (int i = 0; i < 10; i++)
            {
                if (mController.meleeAttackSound != null)
                {
                    AudioManager.Instance.PlaySE(mController.meleeAttackSound, 0.7f);
                }

                if (mController != null && mController.sparkBulletPrefab != null)
                {
                    int burstAmount = 12;
                    for (int k = 0; k < burstAmount; k++)
                    {
                        Vector2 sDir = Random.insideUnitCircle.normalized;
                        BulletPattern.FireLine(
                            mController.sparkBulletPrefab,
                            mController.transform.position,
                            1,
                            sDir,
                            Random.Range(15f, 20f),
                            0f
                        );
                    }
                }
                float spinDuration = 0.5f;
                float spinElapsed = 0f;
                float speed = 7.5f;
                while (spinElapsed < spinDuration)
                {
                    spinElapsed += Time.deltaTime;
                    if (mController.RotationPivot != null)
                    {
                        mController.RotationPivot.Rotate(0, 0, -1080f * Time.deltaTime * 2f);
                    }
                    if (mController.target != null)
                    {
                        Vector2 dir = (mController.target.position - mController.transform.position).normalized;
                        mController.Rb.linearVelocity = dir * speed;
                    }
                    await UniTask.Yield(PlayerLoopTiming.Update, token);
                }
            }
            if (mController.RotationPivot != null)
            {
                mController.RotationPivot.localRotation = Quaternion.identity;
                mController.HandleFacing();
            }

            mController.SetRushHitboxActive(false, 0);
            mController.Anim.SetBool("rush", false);
            mController.rotationTrail.enabled = false;

            await UniTask.Delay(500, cancellationToken: token);
            mController.ChangeState(new MurdererIdleState(mController));
        }
    }
}

public class MurdererUltimateState : MurdererBaseState
{
    public MurdererUltimateState(MurdererController controller) : base(controller) { }

    public override void Enter()
    {
        mController.Rb.linearVelocity = Vector2.zero;
        if (mController != null) mController.Status.ConsumeSpecialGauge();
        mController.SetNoStun(true);
        UltimateSequence().Forget();
    }

    private async UniTaskVoid UltimateSequence()
    {
        var token = mController.GetCancellationTokenOnDestroy();
        int _comboIndex;

        await mController.PlaySpecialReadySequence();
        for (int i = 1; i <= 4; i++)
        {
            if (i % 2 == 0)
            {
                _comboIndex = 2;
            }
            else
            {
                _comboIndex = 1;
            }
            Vector2 dir = (mController.target != null) ? (mController.target.position - mController.transform.position).normalized : Vector2.down;
            // 踏み込みながら振るため
            mController.Rb.linearVelocity = dir * 10f;
            mController.SetWeaponActive(true, mController.Status.AdjustedAttackPower);
            if (mController != null && mController.sparkBulletPrefab != null)
            {
                mController.HandleFacing();
                int burstCount = 5;
                for (int k = 0; k < burstCount; k++)
                {
                    float angleRange = 45f;
                    float angleOffset = Random.Range(-angleRange, angleRange);
                    float baseAngle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
                    float finalAngle = baseAngle + angleOffset;
                    Vector2 shotDir = new Vector2(Mathf.Cos(finalAngle * Mathf.Deg2Rad), Mathf.Sin(finalAngle * Mathf.Deg2Rad));

                    BulletPattern.FireLine(
                       mController.sparkBulletPrefab,
                       mController.transform.position,
                       1,
                       shotDir,
                       Random.Range(15f, 20f),
                       0f
                   );
                }
            }

            mController.Anim.SetTrigger("Attack");
            mController.Anim.SetInteger("comboIndex", _comboIndex);

            if (mController.meleeAttackSound != null)
            {
                AudioManager.Instance.PlaySE(mController.meleeAttackSound, 0.7f);
            }

            await UniTask.Delay(200, cancellationToken: token);
            mController.Rb.linearVelocity = Vector2.zero;
            mController.SetWeaponActive(false, 0);
            await UniTask.Delay(50, cancellationToken: token);
        }

        await UniTask.Delay(300, cancellationToken: token);
        mController.SetRushHitboxActive(true, mController.Status.AdjustedAttackPower);
        mController.Anim.SetBool("rush", true);
        mController.Anim.SetTrigger("Attack");
        mController.rotationTrail.enabled = true;
     
        for (int i = 0; i < 5; i++)
        {
            if (mController.meleeAttackSound != null)
            {
                AudioManager.Instance.PlaySE(mController.meleeAttackSound, 0.7f);
            }

            if (mController != null && mController.sparkBulletPrefab != null)
            {
                int burstAmount = 12;
                for (int k = 0; k < burstAmount; k++)
                {
                    Vector2 sDir = Random.insideUnitCircle.normalized;
                    BulletPattern.FireLine(
                      mController.sparkBulletPrefab,
                      mController.transform.position,
                      1,
                      sDir,
                      Random.Range(15f, 20f),
                      0f
                  );
                }
            }

            float spinDuration = 0.3f;
            float spinElapsed = 0f;
            while (spinElapsed < spinDuration)
            {
                spinElapsed += Time.deltaTime;
                if (mController.RotationPivot != null)
                {
                    mController.RotationPivot.Rotate(0, 0, -1080f * Time.deltaTime * 2f);
                }
                if (mController.target != null)
                {
                    Vector2 dir = (mController.target.position - mController.transform.position).normalized;
                    mController.Rb.linearVelocity = dir * 5f;
                }
                await UniTask.Yield(PlayerLoopTiming.Update, token);
            }
        }

        if (mController.RotationPivot != null)
        {
            mController.RotationPivot.localRotation = Quaternion.identity;
            mController.HandleFacing();
        }

        mController.SetRushHitboxActive(false, 0);
        mController.Anim.SetBool("rush", false);
        mController.rotationTrail.enabled = false;

        await UniTask.Delay(50, cancellationToken: token);
        for (int i = 1; i <= 3; i++)
        {
            if (i % 2 == 0)
            {
                _comboIndex = 2;
            }
            else
            {
                _comboIndex = 1;
            }

            mController.Anim.SetTrigger("Attack");
            mController.Anim.SetInteger("comboIndex", _comboIndex);

            Vector2 dir = (mController.target != null) ? (mController.target.position - mController.transform.position).normalized : Vector2.down;
            mController.Rb.linearVelocity = dir * 12f;
            mController.SetWeaponActive(true, mController.Status.AdjustedAttackPower);
            if (mController != null && mController.sparkBulletPrefab != null)
            {
                int burstCount = 5;
                for (int k = 0; k < burstCount; k++)
                {
                    float angleRange = 45f;
                    float angleOffset = Random.Range(-angleRange, angleRange);
                    float baseAngle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
                    float finalAngle = baseAngle + angleOffset;
                    Vector2 shotDir = new Vector2(Mathf.Cos(finalAngle * Mathf.Deg2Rad), Mathf.Sin(finalAngle * Mathf.Deg2Rad));

                    BulletPattern.FireLine(
                       mController.sparkBulletPrefab,
                       mController.transform.position,
                       1,
                       shotDir,
                       Random.Range(15f, 20f),
                       0f
                   );
                }
            }
            
            await UniTask.Delay(200, cancellationToken: token);
            mController.Rb.linearVelocity = Vector2.zero;
            mController.SetWeaponActive(false, 0);
            await UniTask.Delay(50, cancellationToken: token);
        }

        mController.Anim.SetInteger("comboIndex", 0);
        await UniTask.Delay(500, cancellationToken: token);
        Vector2 lastDir = (mController.target != null) ? (mController.target.position - mController.transform.position).normalized : Vector2.down;
        mController.SetRushHitboxActive(true, mController.Status.AdjustedAttackPower);
        mController.Anim.SetBool("rush", true);
        mController.Anim.SetTrigger("Attack");

        if (mController.rushLoopSound != null)
        {
            mController.PlayLoopSound(mController.rushLoopSound, 1f);
        }

        mController.Rb.linearVelocity = lastDir * 20f;

        FireSideSpark(token, 0.8f, lastDir, true).Forget();
        FireSideSpark(token, 0.8f, lastDir, false).Forget();

        float rushTime = 0.8f;
        float elapsed = 0f;
        while (elapsed < rushTime)
        {
            elapsed += Time.deltaTime;
            await UniTask.Yield(PlayerLoopTiming.Update, token);
        }

        mController.Rb.linearVelocity = Vector2.zero;
        mController.SetRushHitboxActive(false, 0);
        mController.Anim.SetBool("rush", false);

        if (mController.rushLoopSound != null)
        {
            mController.StopLoopSound();
        }

        if (mController.rushEndSound != null)
        {
            AudioManager.Instance.PlaySE(mController.rushEndSound, 0.6f);
        }

        // 疲労のため硬直
        await UniTask.Delay(1000, cancellationToken: token);
        mController.ChangeState(new MurdererIdleState(mController));
    }
}

public class MurdererStunState : MurdererBaseState
{
    private float _duration;
    private float _timer;

    public MurdererStunState(MurdererController core, float duration) : base(core)
    {
        _duration = duration;
    }

    public override void Enter()
    {
        // 攻撃判定を確実に無効化するため
        mController.SetWeaponActive(false, 0);
        _timer = 0f;

        // ノックバックの慣性を生かすため、ここでの速度リセットは行わない
    }

    public override void Update()
    {
        _timer += Time.deltaTime;

        mController.Rb.linearVelocity = Vector2.Lerp(mController.Rb.linearVelocity, Vector2.zero, Time.deltaTime * 5f);

        if (_timer >= _duration)
        {
            mController.ChangeState(new MurdererChaseState(mController));
        }
    }
}

public class MurdererEliteDeadState : MurdererBaseState
{
    private SpriteRenderer _bodySprite;
    private Color _originalColor = Color.white;

    public MurdererEliteDeadState(MurdererController core) : base(core) { }

    public override void Enter()
    {
        mController.Rb.linearVelocity = Vector2.zero;
        mController.target = null;
        mController.SetWeaponActive(false, 0);
        mController.SetRushHitboxActive(false, 0);
        mController.StopLoopSound();

        if (mController.Anim != null)
        {
            mController.Anim.speed = 0f;
        }

        _bodySprite = mController.GetComponentInChildren<SpriteRenderer>();
        if (_bodySprite != null)
        {
            _originalColor = _bodySprite.color;
        }

        DeadSequence().Forget();
    }

    public override void Update()
    {
        mController.Rb.linearVelocity = Vector2.zero;
    }

    private async UniTaskVoid DeadSequence()
    {
        var token = mController.GetCancellationTokenOnDestroy();
        float flashDuration = 1.0f;

        try
        {
            while (!token.IsCancellationRequested)
            {
                if (_bodySprite != null)
                {
                    _bodySprite.color = Color.black;

                    float elapsed = 0f;
                    while (elapsed < flashDuration && !token.IsCancellationRequested)
                    {
                        elapsed += Time.deltaTime;
                        float t = Mathf.Clamp01(elapsed / flashDuration);

                        _bodySprite.color = Color.Lerp(Color.black, _originalColor, t);
                        await UniTask.Yield(PlayerLoopTiming.Update, token);
                    }
                }
                else
                {
                    await UniTask.Yield(PlayerLoopTiming.Update, token);
                }
            }
        }
        catch (System.OperationCanceledException) { }
        finally
        {
            if (_bodySprite != null) _bodySprite.color = _originalColor;
        }
    }
}
