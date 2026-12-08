using UnityEngine;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;

// TODO : リファクタリング対象。難易度による変数変化などを、専用関数を用いて行うようにする。
public class InterceptorController : EnemyBaseController
{
    [Header("基本設定")]
    [SerializeField] private GameObject bulletPrefab;
    [SerializeField] private GameObject explosiveBulletPrefab;
    [SerializeField] private TrailRenderer trail;

    [Header("バリア（プレハブ）")]
    [SerializeField] private List<GameObject> normalBarriers;
    [SerializeField] private List<GameObject> specialBarriers;

    [Header("バリア（パターン）")]
    [SerializeField] private BaseBarrierPatternSO noneBarrierPattern;
    [SerializeField] private BaseBarrierPatternSO n2CircleBarrierPattern;
    [SerializeField] private BaseBarrierPatternSO n3SurroundBarrierPattern;
    [SerializeField] private BaseBarrierPatternSO n4WallBarrierPattern;
    [SerializeField] private BaseBarrierPatternSO n5MovingRowBarrierPattern;
    [SerializeField] private BaseBarrierPatternSO s3SpecialBarrierPattern;

    [Header("バリア（詳細設定）")]
    [SerializeField] private BarrierSettings noneBarrierSettings;
    [SerializeField] private BarrierSettings n2BarrierSettings;
    [SerializeField] private BarrierSettings n3BarrierSettings;
    [SerializeField] private BarrierSettings n4BarrierSettings;
    [SerializeField] private BarrierSettings n5BarrierSettings;
    [SerializeField] private BarrierSettings s3BarrierSettings;

    [Header("SE・エフェクト設定")]
    [SerializeField] private AudioClip singleShotSE;
    [SerializeField] private AudioClip circleShotSE;
    [SerializeField] private AudioClip strafeShotSE;
    [SerializeField] private AudioClip explosiveBulletSE;
    [SerializeField] private AudioClip beamSE;
    [SerializeField] private AudioClip n4ShotSE;
    [SerializeField] private EffectDataSO teleportEffect;


    [Header("N1設定 (直線移動＆連射)")]
    [SerializeField] private float n1MoveDuration = 1.0f;
    [SerializeField] private float n1MainShotInterval = 0.5f;
    [SerializeField] private float n1SubShotInterval = 1.0f;

    [Header("N2設定 (自機追従＆爆発弾)")]
    [SerializeField] private float n2AimingInterval = 1.0f;
    [SerializeField] private float n2FreezeInterval = 0.5f;
    [SerializeField] private float n2ChaseSpeedMultiplier = 1.5f;

    [Header("N3設定 (移動＆距離発射)")]
    [SerializeField] private float n3MoveDuration = 1.5f;
    [SerializeField] private float n3NextFireDistance = 2.0f;

    [Header("N4設定 (3点移動＆首振り)")]
    [SerializeField] private float n4MoveInterval = 0.5f;
    [SerializeField] private float n4FreezeInterval = 1.0f;
    [SerializeField] private float n4ShotInterval = 0.033f;
    [SerializeField] private float n4MaxAngleOffset = 50f;

    [Header("N5設定 (テレポート)")]
    [SerializeField] private float n5WaitBeforeShot = 0.2f;
    [SerializeField] private float n5BaseWaitAfterShot = 0.05f;

    [Header("S1設定 (8の字移動)")]
    [SerializeField] private float s1MainShotInterval = 0.25f;
    [SerializeField] private float s1SubShotInterval = 0.05f;

    [Header("S2設定 (高速往復絨毯爆撃)")]
    [SerializeField] private float s2MoveDurationOneWay = 0.75f;
    [SerializeField] private float s2ShotInterval = 0.1f;

    [Header("S3設定 (ブラスト・チェイサー)")]
    [SerializeField] private float s3AttackInterval = 3.0f;
    [SerializeField] private float s3WarningTime = 1.0f;
    [SerializeField] private float s3BeamFadeTime = 0.5f;
    [SerializeField] private float s3WarningWidth = 0.05f;
    [SerializeField] private float s3BeamWidth = 1.5f;
    [SerializeField] private int s3BeamDamage = 20;
    [SerializeField] private int s3ExplosionCount = 6;
    [SerializeField] private float s3DistanceStep = 3.5f;
    [SerializeField] private float s3DelayBetween = 0.08f;
    [SerializeField] private GameObject s3WarningLinePrefab;
    [SerializeField] private EffectDataSO s3WarningEffect;
    [SerializeField] private EffectDataSO s3ExplosionEffect;
    [SerializeField] private int s3ExplosionDamage = 30;
    [SerializeField] private float s3ExplosionRadius = 5f;


    // 親クラスの ScreenBoundary を用いて動的に計算するプロパティに変更（解像度バグ回避）
    private float BoundMinX => minScreenX + 1f;
    private float BoundMaxX => maxScreenX - 1f;
    private float BoundMinY => minScreenY + (maxScreenY - minScreenY) * 0.4f;
    private float BoundMaxY => maxScreenY - 1f;

    private Transform player;
    private CharacterStatus playerStatus;

    protected override void Start()
    {
        normalPatternMax = 5;
        specialPatternMax = 3;

        base.Start();

        GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
        if (playerObj != null)
        {
            player = playerObj.transform;
            playerStatus = playerObj.GetComponent<CharacterStatus>();
        }

        if (trail != null) trail.enabled = false;
    }

    protected override Vector3 GetNormalAttackStartPosition(int pattern)
    {
        return Camera.main.ScreenToWorldPoint(
            new Vector3(Screen.width / 2, Screen.height - Screen.height / 4, Camera.main.nearClipPlane)
        );
    }

    protected override Vector3 GetSpecialAttackStartPosition(int pattern)
    {
        if (pattern == 2)
        {
            return Camera.main.ScreenToWorldPoint(
                new Vector3(Screen.width / 2, Screen.height - Screen.height / 6, Camera.main.nearClipPlane)
            );
        }
        return Camera.main.ScreenToWorldPoint(
            new Vector3(Screen.width / 2, Screen.height - Screen.height / 4, Camera.main.nearClipPlane)
        );
    }

    protected override async UniTask ExecuteNormalAttack(int pattern)
    {
        switch (pattern)
        {
            case 0: await LinearMoveAndFire(); break;
            case 1: await TrackingAndFire(); break;
            case 2: await MoveAndFireLoop(); break;
            case 3: await ThreePosintStopAndShot(); break;
            case 4: await TeleportAndShot(); break;
            default: await UniTask.Delay(1000, cancellationToken: LoopToken); break;
        }
    }

    protected override async UniTask ExecuteSpecialAttack(int pattern)
    {
        switch (pattern)
        {
            case 0: await FigureOfEightMovingShot(); break;
            case 1: await StrafeRunShot(); break;
            case 2: await BlastChaser(); break;
            default: await UniTask.Delay(1000, cancellationToken: LoopToken); break;
        }
    }

    protected override List<GameObject> GetBarrierPrefabs(int pattern, bool isSpecial)
    {
        return isSpecial ? specialBarriers : normalBarriers;
    }

    protected override IBarrierPattern GetBarrierPattern(int pattern, bool isSpecial)
    {
        switch (pattern, isSpecial)
        {
            case (0, false): return noneBarrierPattern;
            case (1, false): return n2CircleBarrierPattern;
            case (2, false): return n3SurroundBarrierPattern;
            case (3, false): return n4WallBarrierPattern;
            case (4, false): return n5MovingRowBarrierPattern;
            case (2, true): return s3SpecialBarrierPattern;
            default: return noneBarrierPattern;
        }
    }

    protected override BarrierSettings GetBarrierSettings(int pattern, bool isSpecial)
    {
        switch (pattern, isSpecial)
        {
            case (0, false): return noneBarrierSettings;
            case (1, false): return n2BarrierSettings;
            case (2, false): return n3BarrierSettings;
            case (3, false): return n4BarrierSettings;
            case (4, false): return n5BarrierSettings;
            case (2, true): return s3BarrierSettings;
            default: return noneBarrierSettings;
        }
    }

    protected override Vector3 GetBarrierSpawnPosition(int pattern, bool isSpecial)
    {
        if (pattern == 3 && !isSpecial)
            return transform.position + new Vector3(0, -3f, 0);

        return transform.position;
    }

    protected override Quaternion GetBarrierSpawnRotation(int pattern, bool isSpecial)
    {
        return Quaternion.identity;
    }

    private Vector3 GetRandomPosition()
    {
        Vector3 pos;
        float difference;
        do
        {
            pos = new Vector3(
                Random.Range(BoundMinX, BoundMaxX),
                Random.Range(BoundMinY, BoundMaxY),
                transform.position.z
            );
            difference = Mathf.Abs(transform.position.x - pos.x);
        } while (difference < (BoundMaxX - BoundMinX) * 0.2f);

        return pos;
    }

    protected override int GetNormalAttackInterval(int pattern)
    {
        if (pattern == 0) return 0;
        return 1000;
    }

    protected async UniTask LinearMoveAndFire()
    {
        if (player == null) return;

        Vector3 startPos = rb.position;
        Vector3 targetPos = GetRandomPosition();

        float distance = Vector3.Distance(startPos, targetPos);
        float speed = distance / n1MoveDuration;

        float elapsed = 0f;
        float mainShotElapsed = 0f;
        float subShotElapsed = 0f;
        var token = LoopToken;

        while (elapsed < n1MoveDuration)
        {
            float dt = Time.fixedDeltaTime;
            float step = speed * dt;
            Vector2 newPos = Vector2.MoveTowards(rb.position, targetPos, step);
            rb.MovePosition(newPos);

            elapsed += dt;

            if (DifficultyManager.Instance.CurrentDifficulty == DifficultyManager.DifficultyLevel.Hard || DifficultyManager.Instance.CurrentDifficulty == DifficultyManager.DifficultyLevel.Normal)
            {
                UpdateShotTimer(ref mainShotElapsed, n1MainShotInterval, dt, () =>
                {
                    AudioManager.Instance.PlaySE(explosiveBulletSE);
                    BulletPattern.AimingShot(explosiveBulletPrefab, transform.position, player, 10.0f, status.AdjustedAttackPower, (obj) =>
                    {
                        BulletExploder exploder = obj.GetComponent<BulletExploder>();
                        if (exploder != null)
                            exploder.Setting(amount: 15, speed: 7.5f, gravity: false, reflection: false, penetration: true, bounceAmount: 0);
                    });
                });
            }

            if (DifficultyManager.Instance.CurrentDifficulty == DifficultyManager.DifficultyLevel.Hard || DifficultyManager.Instance.CurrentDifficulty == DifficultyManager.DifficultyLevel.Easy)
            {
                UpdateShotTimer(ref subShotElapsed, n1SubShotInterval, dt, () =>
                {
                    if (player != null)
                    {
                        Vector2 dir = (player.position - transform.position).normalized;
                        BulletPattern.FireFan(bulletPrefab, transform.position, dir, 8, 100f, 15f, status.AdjustedAttackPower);
                        AudioManager.Instance.PlaySE(singleShotSE);
                    }
                });
            }

            await UniTask.Yield(PlayerLoopTiming.FixedUpdate, cancellationToken: token);
        }

        rb.MovePosition(targetPos);
    }

    protected async UniTask TrackingAndFire()
    {
        if (player == null) return;

        float elapsed = 0f;
        var token = LoopToken;

        float playerSpeed = (playerStatus != null && playerStatus.Data != null) ? playerStatus.Data.moveSpeed : 5.0f;
        float chaseSpeed = playerSpeed * n2ChaseSpeedMultiplier;

        while (elapsed <= n2AimingInterval)
        {
            float dt = Time.fixedDeltaTime;
            Vector2 playerPosX = new Vector2(player.position.x, rb.position.y);
            float step = chaseSpeed * dt;
            Vector2 newPos = Vector2.MoveTowards(rb.position, playerPosX, step);
            newPos.x = Mathf.Clamp(newPos.x, minScreenX + 2f, maxScreenX - 2f);
            rb.MovePosition(newPos);

            elapsed += dt;
            await UniTask.Yield(PlayerLoopTiming.FixedUpdate, cancellationToken: token);
        }

        float freezeElapsed = 0f;
        bool hasFired = false;
        int expBulletAmount = 10;
        int smallBulletAmount = 20;
        switch (DifficultyManager.Instance.CurrentDifficulty)
        {
            case DifficultyManager.DifficultyLevel.Easy:
                expBulletAmount = 5;
                smallBulletAmount = 10;
                break;
            case DifficultyManager.DifficultyLevel.Normal:
                expBulletAmount = 10;
                smallBulletAmount = 20;
                break;
            case DifficultyManager.DifficultyLevel.Hard:
                expBulletAmount = 20;
                smallBulletAmount = 20;
                break;
        }

        while (freezeElapsed <= n2FreezeInterval)
        {
            freezeElapsed += Time.deltaTime;

            if (!hasFired && freezeElapsed >= n2FreezeInterval / 2f)
            {
                BulletPattern.FireUpward(explosiveBulletPrefab, transform.position, expBulletAmount, 2f, 30f, 5f, status.AdjustedAttackPower, (obj) =>
                {
                    BulletExploder exploder = obj.GetComponent<BulletExploder>();
                    if (exploder != null)
                        exploder.Setting(amount: smallBulletAmount, speed: 10f, gravity: true, reflection: false, penetration: true, bounceAmount: 0);
                });
                hasFired = true;
                AudioManager.Instance.PlaySE(explosiveBulletSE);
            }

            await UniTask.Yield(PlayerLoopTiming.FixedUpdate, cancellationToken: token);
        }
    }

    protected async UniTask MoveAndFireLoop()
    {
        Vector3 startPos = rb.position;
        Vector3 targetPos = GetRandomPosition();

        float nextFireDistance = n3NextFireDistance;
        float traveledDistance = 0f;

        float elapsed = 0f;
        var token = LoopToken;

        int bulletAmount = 10;
        switch (DifficultyManager.Instance.CurrentDifficulty)
        {
            case DifficultyManager.DifficultyLevel.Easy:
                bulletAmount = 10;
                break;
            case DifficultyManager.DifficultyLevel.Normal:
                bulletAmount = 20;
                break;
            case DifficultyManager.DifficultyLevel.Hard:
                bulletAmount = 40;
                break;
        }

        while (elapsed < n3MoveDuration)
        {
            elapsed += Time.fixedDeltaTime;
            float t = Mathf.Clamp01(elapsed / n3MoveDuration);
            float easedT = Mathf.SmoothStep(0f, 1f, t);

            Vector2 newPos = Vector3.Lerp(startPos, targetPos, easedT);
            traveledDistance = Vector3.Distance(startPos, newPos);
            rb.MovePosition(newPos);

            if (traveledDistance >= nextFireDistance)
            {
                if (player != null)
                {
                    BulletPattern.FireCircle(bulletPrefab, transform.position, bulletAmount, 5.0f, status.AdjustedAttackPower);
                    AudioManager.Instance.PlaySE(circleShotSE);
                }
                nextFireDistance += n3NextFireDistance;
            }

            await UniTask.Yield(PlayerLoopTiming.FixedUpdate, cancellationToken: token);
        }
    }

    protected async UniTask ThreePosintStopAndShot()
    {
        var token = LoopToken;

        float posX;
        int randomX = Random.Range(0, 3);
        float center = (BoundMinX + BoundMaxX) / 2f;
        float width = BoundMaxX - BoundMinX;

        switch (randomX)
        {
            case 0: posX = BoundMinX + width * 0.25f; break;
            case 1: posX = center; break;
            default: posX = BoundMaxX - width * 0.25f; break;
        }

        Vector3 targetPos = new Vector3(posX, BoundMinY + (BoundMaxY - BoundMinY) * 0.8f, transform.position.z);
        Vector3 startPos = rb.position;

        float elapsed = 0f;
        while (elapsed < n4MoveInterval)
        {
            float t = elapsed / n4MoveInterval;
            rb.MovePosition(Vector3.Lerp(startPos, targetPos, t));
            elapsed += Time.fixedDeltaTime;
            await UniTask.Yield(PlayerLoopTiming.FixedUpdate, cancellationToken: token);
        }
        rb.MovePosition(targetPos);

        float freezeElapsed = 0f;
        float shotElapsed = 0f;
        float shotAngle = -90f;
        float angleDir = 1f;

        AudioManager.Instance.PlaySE(n4ShotSE);
        while (freezeElapsed < n4FreezeInterval)
        {
            float dt = Time.deltaTime;
            freezeElapsed += dt;
            shotElapsed += dt;

            shotAngle += angleDir * 360f * dt;
            if (shotAngle >= -90f + n4MaxAngleOffset) { shotAngle = -90f + n4MaxAngleOffset; angleDir = -1f; }
            else if (shotAngle <= -90f - n4MaxAngleOffset) { shotAngle = -90f - n4MaxAngleOffset; angleDir = 1f; }

            if (shotElapsed >= n4ShotInterval)
            {
                BulletPattern.AngleChangingFire(bulletPrefab, transform.position, 1, 15f, shotAngle, status.AdjustedAttackPower);
                shotElapsed = 0f;
            }
            await UniTask.Yield(PlayerLoopTiming.Update, cancellationToken: token);
        }
    }

    protected async UniTask TeleportAndShot()
    {
        Vector3 targetPos = GetRandomPosition();
        rb.MovePosition(targetPos);

        float waitTimeAfterShot = n5BaseWaitAfterShot;
        switch (DifficultyManager.Instance.CurrentDifficulty)
        {
            case DifficultyManager.DifficultyLevel.Easy:
                waitTimeAfterShot = n5BaseWaitAfterShot * 10f;
                break;
            case DifficultyManager.DifficultyLevel.Normal:
                waitTimeAfterShot = n5BaseWaitAfterShot * 5f;
                break;
            case DifficultyManager.DifficultyLevel.Hard:
                waitTimeAfterShot = n5BaseWaitAfterShot;
                break;
        }

        int bulletAmount = 10;
        switch (DifficultyManager.Instance.CurrentDifficulty)
        {
            case DifficultyManager.DifficultyLevel.Easy:
                bulletAmount = 5;
                break;
            case DifficultyManager.DifficultyLevel.Normal:
                bulletAmount = 10;
                break;
            case DifficultyManager.DifficultyLevel.Hard:
                bulletAmount = 10;
                break;
        }

        EffectManager.Instance.PlayEffect(teleportEffect, transform.position);

        await WaitWithStunCheck(n5WaitBeforeShot, LoopToken);

        if (player != null)
        {
            Vector2 dir = ((Vector2)(player.transform.position - transform.position)).normalized;
            BulletPattern.FireLine(bulletPrefab, transform.position, bulletAmount, dir, 5, 2, status.AdjustedAttackPower, (obj) =>
            {
                var bullet = obj.GetComponent<BulletBase>();
                if (bullet != null)
                {
                    bullet.usePenetration = true;
                    bullet.useReflection = true;
                    bullet.ApplyPhysicsSetting();
                }
            });
            AudioManager.Instance.PlaySE(strafeShotSE);
        }

        await WaitWithStunCheck(waitTimeAfterShot, LoopToken);
    }

    protected async UniTask FigureOfEightMovingShot()
    {
        if (trail != null) trail.enabled = true;

        float elapsed = 0f;
        float shotAngle = 0f;
        float mainShotElapsed = 0f;
        float subShotElapsed = 0f;

        Vector3 startPos = rb.position;
        var token = this.GetCancellationTokenOnDestroy();

        while (elapsed < specialPhaseDuration)
        {
            float dt = Time.fixedDeltaTime;
            elapsed += dt;

            float x = Mathf.Sin(elapsed) * 6f;
            float y = Mathf.Sin(elapsed * 2f) * 3f;
            Vector3 offset = new Vector3(x, y, 0f);
            rb.MovePosition(startPos + offset);

            int mainBulletAmount = 20;
            switch (DifficultyManager.Instance.CurrentDifficulty)
            {
                case DifficultyManager.DifficultyLevel.Easy:
                    mainBulletAmount = 15;
                    break;
                case DifficultyManager.DifficultyLevel.Normal:
                    mainBulletAmount = 15;
                    break;
                case DifficultyManager.DifficultyLevel.Hard:
                    mainBulletAmount = 20;
                    break;
            }

            int subBulletShotAmount = 2;
            switch (DifficultyManager.Instance.CurrentDifficulty)
            {
                case DifficultyManager.DifficultyLevel.Easy:
                    subBulletShotAmount = 0;
                    break;
                case DifficultyManager.DifficultyLevel.Normal:
                    subBulletShotAmount = 1;
                    break;
                case DifficultyManager.DifficultyLevel.Hard:
                    subBulletShotAmount = 2;
                    break;
            }
            UpdateShotTimer(ref mainShotElapsed, s1MainShotInterval, dt, () =>
            {
                AudioManager.Instance.PlaySE(circleShotSE);
                BulletPattern.FireCircle(bulletPrefab, transform.position, mainBulletAmount, 17.5f, status.AdjustedAttackPower);
            });

            if (DifficultyManager.Instance.CurrentDifficulty == DifficultyManager.DifficultyLevel.Hard || DifficultyManager.Instance.CurrentDifficulty == DifficultyManager.DifficultyLevel.Normal)
            {
                UpdateShotTimer(ref subShotElapsed, s1SubShotInterval, dt, () =>
                {
                    shotAngle += 2.5f * 360f * dt;
                    BulletPattern.AngleChangingFire(bulletPrefab, transform.position, subBulletShotAmount, 7.5f, shotAngle, status.AdjustedAttackPower);
                });
            }

            await UniTask.Yield(PlayerLoopTiming.FixedUpdate, cancellationToken: token);
        }
        if (trail != null) trail.enabled = false;
    }

    protected async UniTask StrafeRunShot()
    {
        if (trail != null) trail.enabled = true;

        float duration = specialPhaseDuration;
        float elapsed = 0f;
        float offset = 5.0f;

        Vector3 leftViewport = new Vector3(0, 0, -Camera.main.transform.position.z);
        Vector3 rightViewport = new Vector3(1, 0, -Camera.main.transform.position.z);

        float leftOut = Camera.main.ViewportToWorldPoint(leftViewport).x - offset;
        float rightOut = Camera.main.ViewportToWorldPoint(rightViewport).x + offset;

        bool startFromLeft = Random.value < 0.5f;
        Vector3 startPos = new Vector3(startFromLeft ? leftOut : rightOut, Random.Range(BoundMinY, BoundMaxY), transform.position.z);

        rb.MovePosition(startPos);
        await UniTask.Yield(PlayerLoopTiming.FixedUpdate);

        float shotElapsed = 0f;
        var token = LoopToken;

        while (elapsed < duration)
        {
            bool movingRight = rb.position.x < (BoundMinX + BoundMaxX) / 2f;
            float targetX = movingRight ? rightOut : leftOut;
            float targetY = Random.Range(BoundMinY, BoundMaxY);

            Vector3 targetPos = new Vector3(targetX, targetY, transform.position.z);
            Vector3 currentStartPos = rb.position;

            float shotInterval = s2ShotInterval;
            switch (DifficultyManager.Instance.CurrentDifficulty)
            {
                case DifficultyManager.DifficultyLevel.Easy:
                    shotInterval = s2ShotInterval * 2.5f;
                    break;
                case DifficultyManager.DifficultyLevel.Normal:
                    shotInterval = s2ShotInterval * 1.5f;
                    break;
                case DifficultyManager.DifficultyLevel.Hard:
                    shotInterval = s2ShotInterval;
                    break;
            }

            int smallBulletAmount = 8;
            switch (DifficultyManager.Instance.CurrentDifficulty)
            {
                case DifficultyManager.DifficultyLevel.Easy:
                    smallBulletAmount = 8;
                    break;
                case DifficultyManager.DifficultyLevel.Normal:
                    smallBulletAmount = 8;
                    break;
                case DifficultyManager.DifficultyLevel.Hard:
                    smallBulletAmount = 10;
                    break;
            }

            float moveElapsed = 0f;
            while (moveElapsed < s2MoveDurationOneWay)
            {
                float dt = Time.fixedDeltaTime;
                elapsed += dt;
                moveElapsed += dt;
                shotElapsed += dt;

                float t = moveElapsed / s2MoveDurationOneWay;
                Vector3 newPos = Vector3.Lerp(currentStartPos, targetPos, t);
                rb.MovePosition(newPos);

                while (shotElapsed >= shotInterval)
                {
                    BulletPattern.FireUpward(explosiveBulletPrefab, transform.position, 3, 2f, 10f, 5f, status.AdjustedAttackPower, (obj) =>
                    {
                        var exploder = obj.GetComponent<BulletExploder>();
                        if (exploder != null)
                            exploder.Setting(amount: smallBulletAmount, speed: 6f, gravity: true, reflection: false, penetration: false, bounceAmount: 0);
                    });
                    AudioManager.Instance.PlaySE(explosiveBulletSE);
                    shotElapsed -= shotInterval;
                }

                if (elapsed >= duration) break;
                await UniTask.Yield(PlayerLoopTiming.FixedUpdate, cancellationToken: token);
            }

            if (elapsed >= duration) break;

            float nextY = Random.Range(BoundMinY, BoundMaxY);
            Vector3 resetPos = new Vector3(rb.position.x, nextY, 0);
            rb.MovePosition(resetPos);
            await WaitWithStunCheck(0.2f, token);
        }
        if (trail != null) trail.enabled = false;
    }

    protected async UniTask BlastChaser()
    {
        if (trail != null) trail.enabled = true;
        var token = LoopToken;
        float duration = specialPhaseDuration;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            if (player == null) break;

            Vector3 startPos = transform.position;
            Vector2 dir = (player.position - transform.position).normalized;
            float lineLength = 30f;
            Vector3 endPos = startPos + (Vector3)dir * lineLength;

            EffectManager.Instance.PlayBeamWarning(s3WarningEffect, startPos, endPos, s3WarningTime, s3WarningWidth);

            await UniTask.Delay(System.TimeSpan.FromSeconds(s3WarningTime), cancellationToken: token);
            elapsed += s3WarningTime;

            if (token.IsCancellationRequested) break;

            GameObject beamObj = null;
            LineRenderer beamLr = null;

            AudioManager.Instance.PlaySE(beamSE);

            if (s3WarningLinePrefab != null)
            {
                beamObj = Instantiate(s3WarningLinePrefab, Vector3.zero, Quaternion.identity);
                beamLr = beamObj.GetComponent<LineRenderer>();

                if (beamLr != null)
                {
                    beamLr.positionCount = 2;
                    beamLr.SetPosition(0, startPos);
                    beamLr.SetPosition(1, endPos);
                    beamLr.startWidth = s3BeamWidth;
                    beamLr.endWidth = s3BeamWidth;
                }
            }

            if (beamLr != null)
            {
                float fadeElapsed = 0f;
                HashSet<Collider2D> damagedTargets = new HashSet<Collider2D>();

                while (fadeElapsed < s3BeamFadeTime && !token.IsCancellationRequested)
                {
                    fadeElapsed += Time.deltaTime;
                    float width = Mathf.Lerp(s3BeamWidth, 0f, fadeElapsed / s3BeamFadeTime);
                    beamLr.startWidth = width;
                    beamLr.endWidth = width;

                    if (width > 0.1f)
                    {
                        RaycastHit2D[] hits = Physics2D.CircleCastAll(startPos, width / 2f, dir, lineLength);
                        foreach (var hit in hits)
                        {
                            if (hit.collider != null && hit.collider.CompareTag("Player") && !damagedTargets.Contains(hit.collider))
                            {
                                var damageable = hit.collider.GetComponent<IDamageable>();
                                if (damageable != null)
                                {
                                    damageable.TakeDamage(Mathf.RoundToInt(s3BeamDamage * (DifficultyManager.Instance != null ? DifficultyManager.Instance.GetEnemyDamageMultiplier() : 1f)));
                                    damagedTargets.Add(hit.collider);
                                }
                            }
                        }
                    }

                    elapsed += Time.deltaTime;
                    await UniTask.Yield(PlayerLoopTiming.Update, cancellationToken: token);
                }
            }
            else
            {
                await UniTask.Delay(System.TimeSpan.FromSeconds(s3BeamFadeTime), cancellationToken: token);
                elapsed += s3BeamFadeTime;
            }

            if (beamObj != null) Destroy(beamObj);

            if (token.IsCancellationRequested) break;

            for (int i = 1; i <= s3ExplosionCount; i++)
            {
                Vector3 blastPos = startPos + (Vector3)dir * (i * s3DistanceStep);

                if (blastPos.x < minScreenX - 3f || blastPos.x > maxScreenX + 3f || blastPos.y < minScreenY - 3f || blastPos.y > maxScreenY + 3f)
                {
                    continue;
                }

                if (s3ExplosionEffect != null) EffectManager.Instance.PlayEffect(s3ExplosionEffect, blastPos);
                if (explosiveBulletSE != null) AudioManager.Instance.PlaySE(explosiveBulletSE);

                Collider2D[] hitPlayers = Physics2D.OverlapCircleAll(blastPos, s3ExplosionRadius);
                foreach (var hit in hitPlayers)
                {
                    if (hit != null && hit.CompareTag("Player"))
                    {
                        var damageable = hit.GetComponent<IDamageable>();
                        if (damageable != null)
                        {
                            damageable.TakeDamage(Mathf.RoundToInt(s3ExplosionDamage * (DifficultyManager.Instance != null ? DifficultyManager.Instance.GetEnemyDamageMultiplier() : 1f)));
                        }
                    }
                }

                int bulletAmount = 20;
                float bulletSpeed = 6.0f;

                switch (DifficultyManager.Instance.CurrentDifficulty)
                {
                    case DifficultyManager.DifficultyLevel.Easy:
                        bulletAmount = 10;
                        bulletSpeed = 6.0f;
                        break;
                    case DifficultyManager.DifficultyLevel.Normal:
                        bulletAmount = 20;
                        bulletSpeed = 6.0f;
                        break;
                    case DifficultyManager.DifficultyLevel.Hard:
                        bulletAmount = 30;
                        bulletSpeed = 6.0f;
                        break;
                }

                BulletPattern.FireCircle(bulletPrefab, blastPos, bulletAmount, bulletSpeed, status.AdjustedAttackPower);

                await UniTask.Delay(System.TimeSpan.FromSeconds(s3DelayBetween), cancellationToken: token);
                elapsed += s3DelayBetween;
            }

            float restTime = s3AttackInterval - s3WarningTime - s3BeamFadeTime - (s3ExplosionCount * s3DelayBetween);
            if (restTime > 0)
            {
                float moveElapsed = 0f;
                Vector3 currentPos = transform.position;
                Vector3 targetPos = GetRandomPosition();

                while (moveElapsed < restTime && elapsed < duration && !token.IsCancellationRequested)
                {
                    float dt = Time.fixedDeltaTime;
                    moveElapsed += dt;
                    elapsed += dt;

                    float t = Mathf.SmoothStep(0f, 1f, moveElapsed / restTime);
                    rb.MovePosition(Vector3.Lerp(currentPos, targetPos, t));

                    await UniTask.Yield(PlayerLoopTiming.FixedUpdate, cancellationToken: token);
                }
            }
        }

        if (trail != null) trail.enabled = false;
    }

    private void UpdateShotTimer(ref float timer, float interval, float dt, System.Action fireAction)
    {
        timer += dt;
        if (timer >= interval)
        {
            fireAction?.Invoke();
            timer = 0f;
        }
    }
}
