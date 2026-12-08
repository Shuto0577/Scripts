using UnityEngine;
using Cysharp.Threading.Tasks;

public abstract class S_RifleistState : S_EnemyState
{
    protected S_RifleistController rifleist;

    public S_RifleistState(S_RifleistController controller) : base(controller)
    {
        rifleist = controller;
    }

    // 画面端を避ける処理 (DilatorWaitState等から移植)
    protected Vector2 AvoidEdges(Vector2 currentDir)
    {
        Vector2 pos = rifleist.transform.position;
        float margin = 1.5f;
        Vector2 avoidDir = Vector2.zero;

        if (pos.x < rifleist.minScreenX + margin) avoidDir.x = 1;
        else if (pos.x > rifleist.maxScreenX - margin) avoidDir.x = -1;

        if (pos.y < rifleist.minScreenY + margin) avoidDir.y = 1;
        else if (pos.y > rifleist.maxScreenY - margin) avoidDir.y = -1;

        if (avoidDir != Vector2.zero)
        {
            return (currentDir + avoidDir).normalized;
        }
        return currentDir;
    }

    protected void HandleMovementAndAim(out Vector2 facingDir)
    {
        if (rifleist.target == null)
        {
            facingDir = Vector2.down;
            rifleist.Rb.linearVelocity = Vector2.zero;
            return;
        }

        Vector2 diff = rifleist.target.position - rifleist.transform.position;
        float absX = Mathf.Abs(diff.x);
        float absY = Mathf.Abs(diff.y);

        Vector2 moveDir = Vector2.zero;
        facingDir = Vector2.down;
        float alignThreshold = 0.5f;

        if (absX < absY)
        {
            facingDir = diff.y > 0 ? Vector2.up : Vector2.down;
            if (absX > alignThreshold)
            {
                // X軸を合わせるために左右移動
                moveDir.x = diff.x > 0 ? 1 : -1;
            }
            else
            {
                if (absY < rifleist.optimalDistance - 1f) moveDir.y = diff.y > 0 ? -1 : 1;
                else if (absY > rifleist.optimalDistance + 1f) moveDir.y = diff.y > 0 ? 1 : -1;
            }
        }
        else
        {
            facingDir = diff.x > 0 ? Vector2.right : Vector2.left;
            if (absY > alignThreshold)
            {
                // Y軸を合わせるために上下移動
                moveDir.y = diff.y > 0 ? 1 : -1;
            }
            else
            {
                if (absX < rifleist.optimalDistance - 1f) moveDir.x = diff.x > 0 ? -1 : 1;
                else if (absX > rifleist.optimalDistance + 1f) moveDir.x = diff.x > 0 ? 1 : -1;
            }
        }

        moveDir = AvoidEdges(moveDir);
        rifleist.ForceFacing(facingDir);
        rifleist.Rb.linearVelocity = moveDir * rifleist.moveSpeed;
    }
}

public class Rifleist_N1State : S_RifleistState
{
    private float _fireTimer;

    public Rifleist_N1State(S_RifleistController controller) : base(controller) { }

    public override void Enter()
    {
        _fireTimer = 0f;
    }

    public override void Update()
    {
        HandleMovementAndAim(out Vector2 facingDir);

        _fireTimer += Time.deltaTime;
        if (_fireTimer >= rifleist.fireRate)
        {
            _fireTimer = 0f;
            rifleist.FireStraightShot(facingDir);
        }
    }
}

public class Rifleist_N2State : S_RifleistState
{
    private float _fireTimer;

    public Rifleist_N2State(S_RifleistController controller) : base(controller) { }

    public override void Enter()
    {
        _fireTimer = 0f;
    }

    public override void Update()
    {
        HandleMovementAndAim(out Vector2 facingDir);

        _fireTimer += Time.deltaTime;
        if (_fireTimer >= rifleist.fireRate)
        {
            _fireTimer = 0f;
            rifleist.FireStraightShot(facingDir);
            rifleist.FireWideShot(facingDir);
        }
    }
}

public class Rifleist_S1State : S_RifleistState
{
    private float _fireTimer;

    public Rifleist_S1State(S_RifleistController controller) : base(controller) { }

    public override void Enter()
    {
        _fireTimer = 0f;

        Vector2 facingDir = rifleist.GetFacingVector();
        if (rifleist.target != null)
        {
            Vector2 diff = rifleist.target.position - rifleist.transform.position;
            if (Mathf.Abs(diff.x) < Mathf.Abs(diff.y)) facingDir = diff.y > 0 ? Vector2.up : Vector2.down;
            else facingDir = diff.x > 0 ? Vector2.right : Vector2.left;
        }

        if (rifleist.barrierBreakerPrefab != null && rifleist.currentBarrierBreaker == null)
        {
            AudioManager.Instance.PlaySE(rifleist.bbGenerateSE);
            rifleist.currentBarrierBreaker = Object.Instantiate(rifleist.barrierBreakerPrefab, rifleist.transform.position + (Vector3)facingDir, Quaternion.identity);

            var bbCtrl = rifleist.currentBarrierBreaker.GetComponent<BarrierBreakerController>();
            if (bbCtrl != null)
            {
                bbCtrl.Initialize(rifleist.gameObject, true, () =>
                {
                    rifleist.currentBarrierBreaker = null;
                });
            }

            var bbCol = rifleist.currentBarrierBreaker.GetComponent<Collider2D>();
            var myCol = rifleist.GetComponent<Collider2D>();
            if (bbCol != null && myCol != null) Physics2D.IgnoreCollision(bbCol, myCol);
        }

        if (rifleist.reflectorPrefab != null && rifleist.currentReflector == null)
        {
            Vector3 spawnPos = rifleist.transform.position + (Vector3)(facingDir * rifleist.reflectorOffset);
            float angle = Mathf.Atan2(facingDir.y, facingDir.x) * Mathf.Rad2Deg;

            rifleist.currentReflector = Object.Instantiate(rifleist.reflectorPrefab, spawnPos, Quaternion.Euler(0, 0, angle + 90f));
            rifleist.currentReflector.transform.SetParent(rifleist.transform);
        }
    }

    public override void Update()
    {
        HandleMovementAndAim(out Vector2 facingDir);

        if (rifleist.currentReflector != null)
        {
            rifleist.currentReflector.transform.position = rifleist.transform.position + (Vector3)(facingDir * rifleist.reflectorOffset);
            float currentAngle = Mathf.Atan2(facingDir.y, facingDir.x) * Mathf.Rad2Deg;
            rifleist.currentReflector.transform.rotation = Quaternion.Euler(0, 0, currentAngle + 90f);
        }

        _fireTimer += Time.deltaTime;
        if (_fireTimer >= rifleist.fireRate)
        {
            _fireTimer = 0f;
            rifleist.FireStraightShot(facingDir);
            rifleist.FireWideShot(facingDir);
        }
    }

    public override void Exit()
    {
        if (rifleist.currentReflector != null)
        {
            Object.Destroy(rifleist.currentReflector);
            rifleist.currentReflector = null;
        }
        // BarrierBreakerは破壊されるかそのままになるかはゲーム仕様次第だが、ここでは放置か必要に応じて消す
    }
}

public class Rifleist_S2State : S_RifleistState
{
    public Rifleist_S2State(S_RifleistController controller) : base(controller) { }

    public override void Enter()
    {
        rifleist.Rb.linearVelocity = Vector2.zero;
        ExecuteS2Async().Forget();
    }

    private async UniTaskVoid ExecuteS2Async()
    {
        var token = rifleist.GetCancellationTokenOnDestroy();

        for (int i = 0; i < rifleist.s2LaserCount; i++)
        {
            if (rifleist.target == null) break;

            Vector2 aimDir = (rifleist.target.position - rifleist.transform.position).normalized;
            rifleist.ForceFacing(aimDir); // S2では斜めもあり得るため直接方向指定、もし4方向限定なら調整が必要

            if (Mathf.Abs(aimDir.x) < Mathf.Abs(aimDir.y)) aimDir = aimDir.y > 0 ? Vector2.up : Vector2.down;
            else aimDir = aimDir.x > 0 ? Vector2.right : Vector2.left;
            rifleist.ForceFacing(aimDir);

            if (rifleist.laserLineRenderer != null)
            {
                rifleist.laserLineRenderer.gameObject.SetActive(true);
                rifleist.laserLineRenderer.startWidth = 0.1f;
                rifleist.laserLineRenderer.endWidth = 0.1f;
                rifleist.laserLineRenderer.SetPosition(0, rifleist.firePoint.position);
                rifleist.laserLineRenderer.SetPosition(1, rifleist.firePoint.position + (Vector3)aimDir * 50f);

                AudioManager.Instance.PlaySE(rifleist.laserWarningSE);
            }

            await UniTask.Delay(System.TimeSpan.FromSeconds(rifleist.s2LaserChargeTime), cancellationToken: token);

            if (rifleist.laserLineRenderer != null)
            {
                rifleist.laserLineRenderer.startWidth = 1.5f;
                rifleist.laserLineRenderer.endWidth = 1.5f;
                AudioManager.Instance.PlaySE(rifleist.laserFireSE);

                RaycastHit2D hit = Physics2D.Raycast(rifleist.firePoint.position, aimDir, 50f, rifleist.laserHitLayers);
                if (hit.collider != null)
                {
                    rifleist.laserLineRenderer.SetPosition(1, hit.point);
                    if (hit.collider.CompareTag("Player"))
                    {
                        var damageable = hit.collider.GetComponent<IDamageable>();
                        if (damageable != null) damageable.TakeDamage(rifleist.Status.GetScaledDamage(rifleist.s2LaserDamage));
                    }
                }
            }

            await UniTask.Delay(System.TimeSpan.FromSeconds(rifleist.s2LaserDuration), cancellationToken: token);

            if (rifleist.laserLineRenderer != null)
            {
                rifleist.laserLineRenderer.gameObject.SetActive(false);
            }

            await UniTask.Delay(System.TimeSpan.FromSeconds(0.2f), cancellationToken: token);
        }

        rifleist.StartN2();
    }

    public override void Exit()
    {
        if (rifleist.laserLineRenderer != null)
        {
            rifleist.laserLineRenderer.gameObject.SetActive(false);
        }
    }
}

public class Rifleist_SpecialState : S_RifleistState
{
    private HyperBeam _activeBeam;

    public Rifleist_SpecialState(S_RifleistController controller) : base(controller) { }

    public override void Enter()
    {
        rifleist.Rb.linearVelocity = Vector2.zero;
        ExecuteSpecialAsync().Forget();
    }

    private async UniTaskVoid ExecuteSpecialAsync()
    {
        var token = rifleist.GetCancellationTokenOnDestroy();

        Vector3 startPos = rifleist.transform.position;
        Vector3 centerPos = Vector3.zero;
        float moveTime = 1.5f;
        float elapsed = 0f;

        while (elapsed < moveTime)
        {
            elapsed += Time.deltaTime;
            rifleist.transform.position = Vector3.Lerp(startPos, centerPos, elapsed / moveTime);
            await UniTask.Yield(PlayerLoopTiming.Update, token);
        }
        rifleist.transform.position = centerPos;

        if (rifleist.hyperBeamPrefab != null)
        {
            _activeBeam = Object.Instantiate(rifleist.hyperBeamPrefab, rifleist.transform.position, Quaternion.identity);
            _activeBeam.transform.SetParent(rifleist.transform); // 一緒に回転させるため

            _activeBeam.SetOwner(true);

            _activeBeam.ExecuteBeam(rifleist.specialBeamDuration).Forget();
        }

        elapsed = 0f;
        float wallFireInterval = 0.2f;
        float nextWallFire = 0f;

        while (elapsed < rifleist.specialBeamDuration)
        {
            elapsed += Time.deltaTime;
            nextWallFire -= Time.deltaTime;

            rifleist.transform.Rotate(0, 0, rifleist.specialRotationSpeed * Time.deltaTime);

            if (nextWallFire <= 0f)
            {
                nextWallFire = wallFireInterval;
                SpawnBulletFromWall();
            }

            await UniTask.Yield(PlayerLoopTiming.Update, token);
        }

        rifleist.transform.rotation = Quaternion.identity;
        rifleist.StartN2();
    }

    private void SpawnBulletFromWall()
    {
        if (rifleist.wallBulletPrefab == null) return;

        Vector2 beamDir = rifleist.transform.up;

        int wallLayerMask = LayerMask.GetMask("EdgeWall", "Default");
        RaycastHit2D hit = Physics2D.Raycast(rifleist.transform.position, beamDir, 100f, wallLayerMask);

        if (hit.collider != null)
        {
            Vector2 toPlayer = Vector2.down;
            if (rifleist.target != null)
            {
                toPlayer = ((Vector2)rifleist.target.position - hit.point).normalized;
            }

            BulletPattern.FireLine(
                rifleist.wallBulletPrefab,
                hit.point,
                1,
                toPlayer,
                rifleist.specialWallBulletSpeed,
                0f,
                rifleist.Status.GetScaledDamage(rifleist.specialWallBulletDamage),
                (obj) =>
                {
                    var pBullet = obj.GetComponent<PlayerBullet>();
                    if (pBullet != null) pBullet.SetOwner(true);
                }
            );
        }
    }
}
