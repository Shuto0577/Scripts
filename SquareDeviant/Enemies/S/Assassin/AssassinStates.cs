using UnityEngine;
using Cysharp.Threading.Tasks;
using System.Threading;
using System.Collections.Generic;

public class AssassinBaseState : S_EnemyState
{
    protected AssassinController aController;
    public AssassinBaseState(AssassinController controller) : base(controller)
    {
        aController = controller as AssassinController;
    }
}

// 移動・待機・回避 (Movement / Idle / Evasion)

public class AssassinIdleState : AssassinBaseState
{
    private float _timer;
    public AssassinIdleState(AssassinController core) : base(core) { }

    public override void Enter()
    {
        aController.Rb.linearVelocity = Vector2.zero;
        _timer = 0f;
    }

    public override void Update()
    {
        if (aController.target == null) return;
        _timer += Time.deltaTime;

        // 少し待機してから行動決定
        if (_timer < 0.2f) return;

        DecideNextAction();
    }

    private void DecideNextAction()
    {
        float dist = Vector2.Distance(aController.transform.position, aController.target.position);

        if (aController.CanUseUltimate())
        {
            aController.ChangeState(new AssassinSpecialAttackState(aController));
            return;
        }

        if (aController.CanUseS2() && Random.value < 0.3f)
        {
            aController.ChangeState(new AssassinAmbushState(aController));
            return;
        }

        if (aController.CurrentPhase >= 3 && Random.value < 0.2f)
        {
            aController.ChangeState(new AssassinParryGameState(aController));
            return;
        }

        if (aController.CurrentPhase >= 3 && Random.value < 0.2f)
        {
            aController.ChangeState(new AssassinFlankState(aController));
            return;
        }

        if (aController.CurrentPhase >= 2 && dist > aController.throwRange * 0.6f && Random.value < 0.4f)
        {
            aController.ChangeState(new AssassinThrowState(aController));
            return;
        }

        aController.ChangeState(new AssassinMeleeChaseState(aController));
    }
}

public class AssassinMeleeChaseState : AssassinBaseState
{
    private float _evasionCooldown = 0f;
    private float _moveTimer = 0f;

    public AssassinMeleeChaseState(AssassinController core) : base(core) { }

    public override void Enter()
    {
        _evasionCooldown = 0.5f; // 開始直後は回避しない
    }

    public override void Update()
    {
        if (aController.target == null)
        {
            aController.ChangeState(new AssassinIdleState(aController));
            return;
        }

        float dist = Vector2.Distance(aController.transform.position, aController.target.position);

        if (dist <= aController.meleeRange)
        {
            aController.ChangeState(new AssassinMeleeAttackState(aController, 1));
            return;
        }

        _moveTimer += Time.deltaTime;
        if (_moveTimer > 2.0f)
        {
            aController.ChangeState(new AssassinIdleState(aController));
            return;
        }

        MoveToTarget();

        // 確率で回避行動 (Evasion) - sample/MeleeEnemyController参考
        _evasionCooldown -= Time.deltaTime;
        if (_evasionCooldown <= 0f && dist > 3.0f)
        {
            if (Random.value < 0.02f)
            {
                aController.ChangeState(new AssassinEvasionState(aController));
            }
        }
    }

    private void MoveToTarget()
    {
        Vector2 dir = (aController.target.position - aController.transform.position).normalized;
        aController.Rb.linearVelocity = dir * aController.movementSpeed;
        aController.ForceFacing(dir);
    }
}


public class AssassinMeleeAttackState : AssassinBaseState
{
    private int _comboIndex;
    private float _timer;
    private float _duration;
    private bool _nextQueued;

    public AssassinMeleeAttackState(AssassinController core, int comboIndex) : base(core)
    {
        _comboIndex = comboIndex;
    }

    public override void Enter()
    {
        _timer = 0f;
        _duration = aController.meleeAttackDuration;
        _nextQueued = false;

        Vector2 dir = Vector2.down;
        if (aController.target != null) dir = (aController.target.position - aController.transform.position).normalized;
        aController.ForceFacing(dir);

        if (_comboIndex == 2)
        {
            aController.Rb.linearVelocity = dir * 10.0f;
            _duration *= 1.2f;
        }
        else
        {
            aController.Rb.linearVelocity = Vector2.zero;
        }

        aController.Anim.SetInteger("comboIndex", _comboIndex);
        aController.Anim.SetTrigger("Attack");
        if (aController.meleeSound != null) AudioManager.Instance.PlaySE(aController.meleeSound);
    }

    public override void Update()
    {
        _timer += Time.deltaTime;

        if (_timer > 0.1f && _timer < 0.25f)
        {
            aController.SetWeaponActive(true, aController.meleeDamage + (_comboIndex * 5));
        }
        else
        {
            aController.SetWeaponActive(false, 0);
        }

        if (_comboIndex == 2 && _timer > 0.1f)
        {
            aController.Rb.linearVelocity = Vector2.Lerp(aController.Rb.linearVelocity, Vector2.zero, Time.deltaTime * 10f);
        }

        if (_comboIndex == 1 && !_nextQueued && _timer > _duration * 0.7f)
        {
            if (aController.target != null && Vector2.Distance(aController.transform.position, aController.target.position) < aController.meleeRange * 1.5f)
            {
                if (Random.value < 0.7f)
                {
                    _nextQueued = true;
                }
            }
        }

        if (_timer >= _duration)
        {
            if (_nextQueued)
            {
                aController.ChangeState(new AssassinMeleeAttackState(aController, 2));
            }
            else
            {
                aController.ChangeState(new AssassinIdleState(aController));
            }
        }
    }

    public override void Exit()
    {
        aController.SetWeaponActive(false, 0);
        aController.Anim.SetInteger("comboIndex", 0);
    }
}

public class AssassinThrowState : AssassinBaseState
{
    public AssassinThrowState(AssassinController core) : base(core) { }

    public override void Enter()
    {
        aController.Rb.linearVelocity = Vector2.zero;
        ThrowSequence().Forget();
    }

    private async UniTaskVoid ThrowSequence()
    {
        await UniTask.Delay(300, cancellationToken: aController.GetCancellationTokenOnDestroy());

        if (aController.swordProjectilePrefab != null && aController.target != null)
        {
            Vector2 dir = (aController.target.position - aController.transform.position).normalized;

            int count = aController.CurrentPhase >= 2 ? 3 : 1;
            float spread = 15f;

            float baseAngle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;

            for (int i = 0; i < count; i++)
            {
                float angle = baseAngle + (i - (count - 1) / 2.0f) * spread;
                Vector2 fireDir = new Vector2(Mathf.Cos(angle * Mathf.Deg2Rad), Mathf.Sin(angle * Mathf.Deg2Rad));

                BulletPattern.FireLine(aController.swordProjectilePrefab, aController.transform.position, 1, fireDir, aController.throwSpeed, aController.throwDamage);
            }

            if (aController.throwSound != null) AudioManager.Instance.PlaySE(aController.throwSound);
        }

        await UniTask.Delay(500, cancellationToken: aController.GetCancellationTokenOnDestroy());
        aController.ChangeState(new AssassinIdleState(aController));
    }
}

public class AssassinFlankState : AssassinBaseState
{
    public AssassinFlankState(AssassinController core) : base(core) { }

    public override void Enter()
    {
        FlankMove().Forget();
    }

    private async UniTaskVoid FlankMove()
    {
        if (aController.target != null)
        {
            Vector2 targetPos = aController.target.position;
            Vector2 playerDir = Vector2.down;

            Vector2 offset = Random.insideUnitCircle.normalized * 2.0f;
            Vector2 dest = targetPos + offset;


            float duration = 0.3f;
            float time = 0f;
            Vector2 start = aController.transform.position;

            while (time < duration)
            {
                time += Time.deltaTime;
                aController.transform.position = Vector2.Lerp(start, dest, time / duration);
                await UniTask.Yield(PlayerLoopTiming.FixedUpdate, cancellationToken: aController.GetCancellationTokenOnDestroy());
            }
        }

        aController.ChangeState(new AssassinMeleeAttackState(aController, 1));
    }
}

// Evasion: サンプル参考の回避
public class AssassinEvasionState : AssassinBaseState
{
    public AssassinEvasionState(AssassinController core) : base(core) { }

    public override void Enter()
    {
        Vector2 dir = Random.insideUnitCircle.normalized;
        aController.Rb.linearVelocity = dir * aController.dashSpeed;
        aController.ForceFacing(dir);

        UniTask.Delay(200, cancellationToken: aController.GetCancellationTokenOnDestroy()).ContinueWith(() =>
        {
            aController.Rb.linearVelocity = Vector2.zero;
            aController.ChangeState(new AssassinIdleState(aController));
        }).Forget();
    }
}


public class AssassinAmbushState : AssassinBaseState
{
    public AssassinAmbushState(AssassinController core) : base(core) { }

    public override void Enter()
    {
        aController.MarkS2Used();
        aController.Rb.linearVelocity = Vector2.zero;
        AmbushSequence().Forget();
    }

    private async UniTaskVoid AmbushSequence()
    {
        var token = aController.GetCancellationTokenOnDestroy();

        aController.SetScreenDarken(true);
        if (aController.ambushSound != null) AudioManager.Instance.PlaySE(aController.ambushSound);


        await UniTask.Delay(1000, cancellationToken: token);

        if (aController.target != null)
        {
            Vector2 offset = Random.insideUnitCircle.normalized * 1.5f;
            aController.transform.position = (Vector2)aController.target.position + offset;
        }

        aController.SetScreenDarken(false);

        bool feint = Random.value < 0.3f;
        if (feint)
        {
            await UniTask.Delay(500, cancellationToken: token);
            aController.ChangeState(new AssassinIdleState(aController));
        }
        else
        {
            aController.ChangeState(new AssassinMeleeAttackState(aController, 1));
        }
    }
}

public class AssassinStunState : AssassinBaseState
{
    private float _duration;
    private float _timer;
    public AssassinStunState(AssassinController core, float duration) : base(core) { _duration = duration; }
    public override void Enter() { aController.SetWeaponActive(false, 0); _timer = 0f; }
    public override void Update()
    {
        _timer += Time.deltaTime;
        aController.Rb.linearVelocity = Vector2.Lerp(aController.Rb.linearVelocity, Vector2.zero, Time.deltaTime * 5f);
        if (_timer > _duration) aController.ChangeState(new AssassinIdleState(aController));
    }
}

public class AssassinParryGameState : AssassinBaseState
{
    private SharpController _player;

    private readonly float[][] attackPatterns = new float[][]
    {
        new float[] { 1.0f, 0.8f, 0.8f, 0.5f },
        new float[] { 0.5f, 0.5f, 0.5f, 0.5f, 0.5f },
        new float[] { 1.2f, 0.4f, 1.2f, 0.4f }
    };

    public AssassinParryGameState(AssassinController core) : base(core) { }

    public override void Enter()
    {
        aController.Rb.linearVelocity = Vector2.zero;
        if (aController.target != null)
        {
            _player = aController.target.GetComponent<SharpController>();
        }

        GameSequence().Forget();
    }

    private async UniTaskVoid GameSequence()
    {
        var token = aController.GetCancellationTokenOnDestroy();

        aController.Anim.SetTrigger("Attack");

        float dashTime = 0f;
        if (_player != null)
        {
            if (aController.ambushSound != null) AudioManager.Instance.PlaySE(aController.ambushSound);

            while (Vector2.Distance(aController.transform.position, _player.transform.position) > 2.0f && dashTime < 1.0f)
            {
                if (_player == null) break;
                Vector2 dir = (_player.transform.position - aController.transform.position).normalized;
                aController.Rb.linearVelocity = dir * aController.parryRushSpeed;
                aController.ForceFacing(dir);

                dashTime += Time.deltaTime;
                await UniTask.Yield(PlayerLoopTiming.FixedUpdate, cancellationToken: token);
            }
        }
        aController.Rb.linearVelocity = Vector2.zero;

        Vector2 playerPos = Vector2.zero;
        if (_player != null)
        {
            _player.SetInputEnabled(false);
            _player.GetComponent<Rigidbody2D>().linearVelocity = Vector2.zero;
            playerPos = _player.transform.position;
        }

        float originalSize = 5f;
        Vector3 originalCamPos = Vector3.forward * -10f;

        if (Camera.main != null)
        {
            originalSize = Camera.main.orthographicSize;
            originalCamPos = Camera.main.transform.position;

            float zoomDuration = 0.5f;
            float zTime = 0f;
            Vector3 startCamPos = Camera.main.transform.position;
            Vector3 targetCamPos = new Vector3(playerPos.x, playerPos.y, -10f);

            while (zTime < zoomDuration)
            {
                zTime += Time.deltaTime;
                float t = zTime / zoomDuration;
                Camera.main.orthographicSize = Mathf.Lerp(originalSize, 3.5f, t);
                Camera.main.transform.position = Vector3.Lerp(startCamPos, targetCamPos, t);
                await UniTask.Yield(PlayerLoopTiming.Update, cancellationToken: token);
            }
        }

        float[] currentPattern = attackPatterns[Random.Range(0, attackPatterns.Length)];

        int successCount = 0;
        bool isPerfect = true;

        await UniTask.Delay(500, cancellationToken: token);

        if (_player != null)
        {
            Vector2 dirToPlayer = (_player.transform.position - aController.transform.position).normalized;
            aController.ForceFacing(dirToPlayer);

            Vector2 pos = (Vector2)_player.transform.position - dirToPlayer * 1.5f;
            aController.transform.position = pos;
        }

        if (aController.parryMarkerPrefab != null && _player != null)
        {
            for (int i = 0; i < currentPattern.Length; i++)
            {
                Vector2 markerPos = (Vector2)_player.transform.position + new Vector2(0, 0.5f);
                if (currentPattern.Length > 1)
                    markerPos += new Vector2(Random.Range(-0.5f, 0.5f), Random.Range(-0.5f, 0.5f));

                var go = Object.Instantiate(aController.parryMarkerPrefab, markerPos, Quaternion.identity);
                var pm = go.GetComponent<ParryMarker>();

                float attackTime = 0f;
                for (int k = 0; k <= i; k++) attackTime += currentPattern[k];

                float delayStart = 0.8f;
                float duration = delayStart + attackTime;

                if (pm != null)
                {
                    pm.Initialize(duration, 0.5f, (res) =>
                    {
                        if (res)
                        {
                            successCount++;
                            if (aController.parryEffectPrefab != null)
                                Object.Instantiate(aController.parryEffectPrefab, _player.transform.position, Quaternion.identity);
                        }
                        else
                        {
                            isPerfect = false;
                            EffectManager.Instance.PlayEffect(aController.explosionEffect, _player.transform.position);
                        }
                    });
                }
            }
        }

        await UniTask.Delay(800, cancellationToken: token);

        for (int i = 0; i < currentPattern.Length; i++)
        {
            float duration = currentPattern[i];

            float animHitTime = 0.3f;
            float waitTime = duration - animHitTime;
            if (waitTime < 0) waitTime = 0;

            await UniTask.Delay(System.TimeSpan.FromSeconds(waitTime), cancellationToken: token);

            aController.Anim.SetTrigger("Attack");
            if (aController.meleeSound != null) AudioManager.Instance.PlaySE(aController.meleeSound);

            await UniTask.Delay(System.TimeSpan.FromSeconds(animHitTime), cancellationToken: token);
        }

        await UniTask.Delay(800, cancellationToken: token);


        if (_player != null) _player.SetInputEnabled(true);

        if (Camera.main != null)
        {
            float zoomDuration = 0.5f;
            float zTime = 0f;
            Vector3 startCamPos = Camera.main.transform.position;

            while (zTime < zoomDuration)
            {
                zTime += Time.deltaTime;
                float t = zTime / zoomDuration;
                Camera.main.orthographicSize = Mathf.Lerp(3.5f, originalSize, t);
                Camera.main.transform.position = Vector3.Lerp(startCamPos, originalCamPos, t);
                await UniTask.Yield(PlayerLoopTiming.Update, cancellationToken: token);
            }
            Camera.main.orthographicSize = originalSize;
        }

        if (isPerfect && successCount >= currentPattern.Length)
        {
            aController.ChangeState(new AssassinStunState(aController, 3.0f));
        }
        else
        {
            await UniTask.Delay(500, cancellationToken: token);
            aController.ChangeState(new AssassinIdleState(aController));
        }
    }

    public override void Exit()
    {
        if (_player != null) _player.SetInputEnabled(true);
        if (Camera.main != null && Camera.main.orthographicSize < 5f) Camera.main.orthographicSize = 5f;
    }
}











public class AssassinSpecialAttackState : AssassinBaseState
{
    private AssassinClone _clone1;
    private AssassinClone _clone2;
    private SpriteRenderer _mainRenderer;

    public AssassinSpecialAttackState(AssassinController core) : base(core) { }

    public override void Enter()
    {
        aController.Rb.linearVelocity = Vector2.zero;
        if (aController.Status != null) aController.Status.ConsumeSpecialGauge();

        _mainRenderer = aController.GetComponent<SpriteRenderer>();
        if (aController.ambushSound != null) AudioManager.Instance.PlaySE(aController.ambushSound);

        UltimateSequence().Forget();
    }

    private async UniTaskVoid UltimateSequence()
    {
        var token = aController.GetCancellationTokenOnDestroy();

        if (_mainRenderer != null) _mainRenderer.enabled = false;
        aController.GetComponent<Collider2D>().enabled = false;

        if (aController.clonePrefab != null)
        {
            var go1 = Object.Instantiate(aController.clonePrefab, aController.transform.position, Quaternion.identity);
            _clone1 = go1.GetComponent<AssassinClone>();
            if (_clone1 != null) _clone1.Initialize(aController);

            var go2 = Object.Instantiate(aController.clonePrefab, aController.transform.position, Quaternion.identity);
            _clone2 = go2.GetComponent<AssassinClone>();
            if (_clone2 != null) _clone2.Initialize(aController);
        }

        float screenY = 8f;
        float screenX = 8f;
        if (Camera.main != null)
        {
            screenY = Camera.main.orthographicSize - 1f;
            screenX = screenY * Camera.main.aspect - 1f;
        }

        Vector2 posTop = new Vector2(0, screenY);
        Vector2 posLeft = new Vector2(-screenX, 0);

        float moveDuration = 0.5f;
        float time = 0f;
        Vector2 startPos = aController.transform.position;

        while (time < moveDuration)
        {
            time += Time.deltaTime;
            float t = time / moveDuration;
            if (_clone1 != null) _clone1.transform.position = Vector2.Lerp(startPos, posTop, t);
            if (_clone2 != null) _clone2.transform.position = Vector2.Lerp(startPos, posLeft, t);
            await UniTask.Yield(PlayerLoopTiming.FixedUpdate, cancellationToken: token);
        }

        int rounds = 10;
        float initialDelay = 0.3f;

        for (int i = 0; i < rounds; i++)
        {
            float speed = 25f + (i * 3f);

            float trackTime = 0f;
            float trackDuration = 0.4f;

            while (trackTime < trackDuration)
            {
                trackTime += Time.deltaTime;
                if (aController.target != null)
                {
                    if (_clone1 != null)
                    {
                        Vector2 c1 = _clone1.transform.position;
                        float newX = Mathf.Lerp(c1.x, aController.target.position.x, Time.deltaTime * 10f);
                        newX = Mathf.Clamp(newX, -screenX, screenX);
                        _clone1.transform.position = new Vector2(newX, c1.y);
                    }
                    if (_clone2 != null)
                    {
                        Vector2 c2 = _clone2.transform.position;
                        float newY = Mathf.Lerp(c2.y, aController.target.position.y, Time.deltaTime * 10f);
                        newY = Mathf.Clamp(newY, -screenY, screenY);
                        _clone2.transform.position = new Vector2(c2.x, newY);
                    }
                }
                await UniTask.Yield(PlayerLoopTiming.Update, cancellationToken: token);
            }

            bool isTop = (_clone1 != null && _clone1.transform.position.y > 0);
            Vector2 dest1 = new Vector2(_clone1.transform.position.x, isTop ? -screenY : screenY);
            Vector2 dir1 = (dest1 - (Vector2)_clone1.transform.position).normalized;

            if (aController.ultDashSound != null) AudioManager.Instance.PlaySE(aController.ultDashSound);
            if (_clone1 != null) _clone1.Dash(dir1 * speed, true, aController.Status.GetScaledDamage(20));

            await UniTask.Delay(300, cancellationToken: token);
            if (_clone1 != null) { _clone1.Stop(); _clone1.transform.position = dest1; }

            await UniTask.Delay(100, cancellationToken: token);

            bool isLeft = (_clone2 != null && _clone2.transform.position.x < 0);
            Vector2 dest2 = new Vector2(isLeft ? screenX : -screenX, _clone2.transform.position.y);
            Vector2 dir2 = (dest2 - (Vector2)_clone2.transform.position).normalized;

            if (aController.ultDashSound != null) AudioManager.Instance.PlaySE(aController.ultDashSound);
            if (_clone2 != null) _clone2.Dash(dir2 * speed, true, aController.Status.GetScaledDamage(20));

            await UniTask.Delay(300, cancellationToken: token);
            if (_clone2 != null) { _clone2.Stop(); _clone2.transform.position = dest2; }

            await UniTask.Delay(System.TimeSpan.FromSeconds(Mathf.Max(0.1f, initialDelay - i * 0.05f)), cancellationToken: token);
        }

        await UniTask.Delay(300, cancellationToken: token);

        Vector2 startCross1 = new Vector2(screenX, screenY);
        Vector2 startCross2 = new Vector2(-screenX, screenY);

        if (_clone1 != null) _clone1.transform.position = startCross1;
        if (_clone2 != null) _clone2.transform.position = startCross2;

        await UniTask.Delay(500, cancellationToken: token);

        Vector2 endCross1 = new Vector2(-screenX, -screenY);
        Vector2 endCross2 = new Vector2(screenX, -screenY);

        Vector2 dirC1 = (endCross1 - startCross1).normalized;
        Vector2 dirC2 = (endCross2 - startCross2).normalized;

        if (aController.ultDashSound != null) AudioManager.Instance.PlaySE(aController.ultDashSound);

        float finalSpeed = 45f;
        if (_clone1 != null) _clone1.Dash(dirC1 * finalSpeed, true, aController.Status.GetScaledDamage(30));
        if (_clone2 != null) _clone2.Dash(dirC2 * finalSpeed, true, aController.Status.GetScaledDamage(30));

        await UniTask.Delay(200, cancellationToken: token);

        if (_clone1 != null) _clone1.Stop();
        if (_clone2 != null) _clone2.Stop();

        await UniTask.WhenAll(
            CreateSequentialExplosion(startCross1, endCross1, 12, token),
            CreateSequentialExplosion(startCross2, endCross2, 12, token)
        );

        await UniTask.Delay(1000, cancellationToken: token);

        aController.SetScreenDarken(false);
        if (_clone1 != null) _clone1.Vanish();
        if (_clone2 != null) _clone2.Vanish();

        if (_mainRenderer != null) _mainRenderer.enabled = true;
        aController.GetComponent<Collider2D>().enabled = true;
        aController.transform.position = Vector2.zero;

        aController.ChangeState(new AssassinIdleState(aController));
    }

    private async UniTask CreateSequentialExplosion(Vector2 start, Vector2 end, int count, CancellationToken token)
    {
        for (int i = 0; i <= count; i++)
        {
            Vector2 pos = Vector2.Lerp(start, end, (float)i / count);
            EffectManager.Instance.PlayEffect(aController.explosionEffect, pos, 2.0f);
            await UniTask.Delay(50, cancellationToken: token);
        }
    }

    public override void Exit()
    {
        aController.SetScreenDarken(false);
        if (_clone1 != null) _clone1.Vanish();
        if (_clone2 != null) _clone2.Vanish();
        if (_mainRenderer != null) _mainRenderer.enabled = true;
        aController.GetComponent<Collider2D>().enabled = true;
    }
}
