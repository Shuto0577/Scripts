using UnityEngine;
using Cysharp.Threading.Tasks;
using System.Collections.Generic;
using System;
using System.Threading;
using Random = UnityEngine.Random;

public class CleanerController : EnemyBaseController
{
    [Header("Cleaner 設定")]
    [SerializeField] private GameObject bubbleBulletPrefab;
    [SerializeField] private GameObject mopObject;
    [SerializeField] private WeaponHitbox mopHitbox;
    [SerializeField] private TrailRenderer trail;

    [Header("N2攻撃設定")]
    [SerializeField] private GameObject bugPrefab;

    [Header("S1攻撃設定")]
    [SerializeField] private GameObject extraCharPrefab;
    [SerializeField] private Sprite[] extraCharSprites;
    [SerializeField] private GameObject dustBulletPrefab;
    [SerializeField] private Sprite[] dustBulletSprites;

    [Header("S2攻撃設定")]
    [SerializeField] private LineRenderer pressureWasherBeam;
    [SerializeField] private GameObject WaterBeamEffect;
    [SerializeField] private GameObject WaterHitEffect;
    [SerializeField] private EffectDataSO s2WarningEffect;
    [SerializeField] private float s2WarningTime = 1.0f;
    [SerializeField] private float s2BeamExpandTime = 0.2f;
    [SerializeField] private float s2BeamDuration = 3.0f;
    [SerializeField] private float s2BeamShrinkTime = 0.5f;
    [SerializeField] private float s2BeamMaxWidth = 1.5f;
    private List<GameObject> _vacuumBullets = new List<GameObject>();

    [Header("S3攻撃設定")]
    [SerializeField] private GameObject subCleanersPrefab;
    [SerializeField] private int subCleanersCount = 3;
    [SerializeField] private float subCleanersWaitTime = 1f;  // 画面端に出現してから突進するまでの待ち時間
    [SerializeField] private float subCleanersSpeed = 10f;
    [SerializeField] private float rushIntervalMin = 1f;
    [SerializeField] private float rushIntervalMax = 3f;

    [Header("バリア設定")]
    [SerializeField] private List<GameObject> normalBarriers;
    [SerializeField] private List<GameObject> n2Barriers;
    [SerializeField] private List<GameObject> specialBarriers;

    [Header("バリアパターン設定")]
    [SerializeField] private BaseBarrierPatternSO n1GridMoveBarrierPattern;
    [SerializeField] private BaseBarrierPatternSO n2RandomBarrierPattern;
    [SerializeField] private BaseBarrierPatternSO n3CircleRadiusBarrierPattern;
    [SerializeField] private BaseBarrierPatternSO n5RowBarrierPattern;
    [SerializeField] private BaseBarrierPatternSO s1DoubleRadiusCircleBarrierPattern;
    [SerializeField] private BaseBarrierPatternSO noneBarrierPattern;

    [Header("バリア詳細設定")]
    [SerializeField] private BarrierSettings n1BarrierSettings;
    [SerializeField] private BarrierSettings n2BarrierSettings;
    [SerializeField] private BarrierSettings n3BarrierSettings;
    [SerializeField] private BarrierSettings n5BarrierSettings;
    [SerializeField] private BarrierSettings s1BarrierSettings;
    [SerializeField] private BarrierSettings noneBarrierSettings;

    [Header("SE")]
    [SerializeField] private AudioClip spraySE;
    [SerializeField] private AudioClip moppingSE;
    [SerializeField] private AudioClip extraCharSE;
    [SerializeField] private AudioClip dustBulletSE;
    [SerializeField] private AudioClip bubblingLoopSE;
    [SerializeField] private AudioClip vacuumSE;
    [SerializeField] private AudioClip dustSplashSE;
    [SerializeField] private AudioClip waterBeamSE;
    private Transform player;
    private CharacterStatus playerStatus;

    private CleanerBug _currentBug;

    private AudioSource _moppingAudio;
    private AudioSource _bubblingAudio;
    private AudioSource _extraCharAudio;
    private AudioSource _vacuumAudio;
    private AudioSource _waterBeamAudio;

    private bool _isMainCleanerRushing = false;

    protected override void Awake()
    {
        base.Awake();
        _moppingAudio = gameObject.AddComponent<AudioSource>(); _moppingAudio.loop = true; _moppingAudio.spatialBlend = 0f;
        _bubblingAudio = gameObject.AddComponent<AudioSource>(); _bubblingAudio.loop = true; _bubblingAudio.spatialBlend = 0f;
        _extraCharAudio = gameObject.AddComponent<AudioSource>(); _extraCharAudio.loop = true; _extraCharAudio.spatialBlend = 0f;
        _vacuumAudio = gameObject.AddComponent<AudioSource>(); _vacuumAudio.loop = true; _vacuumAudio.spatialBlend = 0f;
        _waterBeamAudio = gameObject.AddComponent<AudioSource>(); _waterBeamAudio.loop = true; _waterBeamAudio.spatialBlend = 0f;
    }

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

        if (mopObject != null && mopHitbox != null)
        {
            SetMopActive(false);
        }

        trail.enabled = false;
    }

    private async UniTaskVoid FadeOutAudio(AudioSource source, float duration, CancellationToken token)
    {
        if (source == null || !source.isPlaying) return;
        float startVol = source.volume;
        float elapsed = 0f;
        while (elapsed < duration && !token.IsCancellationRequested)
        {
            elapsed += Time.deltaTime;
            source.volume = Mathf.Lerp(startVol, 0f, elapsed / duration);
            await UniTask.Yield(PlayerLoopTiming.Update, token);
        }
        source.Stop();
        source.volume = startVol;
    }

    protected override Vector3 GetNormalAttackStartPosition(int pattern)
    {
        float z = -Camera.main.transform.position.z;
        return Camera.main.ViewportToWorldPoint(new Vector3(0.5f, 0.75f, z));
    }

    protected override Vector3 GetSpecialAttackStartPosition(int pattern)
    {
        float z = -Camera.main.transform.position.z;
        switch (pattern)
        {
            case 0: return Camera.main.ViewportToWorldPoint(new Vector3(0.5f, 0.5f, z));
            case 1: return Camera.main.ViewportToWorldPoint(new Vector3(0.5f, 0.75f, z));
            case 2: return Camera.main.ViewportToWorldPoint(new Vector3(0.5f, 0.75f, z));
            default: return transform.position;
        }
    }

    private Vector3 GetRandomPos()
    {
        return new Vector3(
            Random.Range(minScreenX, maxScreenX),
            Random.Range(minScreenY, maxScreenY),
            0
        );
    }

    protected override int GetNormalAttackInterval(int pattern)
    {
        return 1000;
    }

    protected override async UniTask ExecuteNormalAttack(int pattern)
    {
        try
        {
            switch (pattern)
            {
                case 0: await N1_SlowChaseFire(); break;
                case 1: await N2_ChaseBug(); break;
                case 2: await N3_RandomStopSpinFire(); break;
                case 3: await N4_MopClean(); break;
                case 4: await N5_SideTrackingFire(); break;
                default: await UniTask.Delay(1000, cancellationToken: this.GetCancellationTokenOnDestroy()); break;
            }
        }
        catch (OperationCanceledException) { }
    }

    protected override async UniTask ExecuteSpecialAttack(int pattern)
    {
        try
        {
            switch (pattern)
            {
                case 0: await S1_VacuumCleaner(); break;
                case 1: await S2_PressureWasher(); break;
                case 2: await S3_GroupRush(); break;
                default: await UniTask.Delay(1000, cancellationToken: this.GetCancellationTokenOnDestroy()); break;
            }
        }
        catch (OperationCanceledException) { }
    }

    protected override List<GameObject> GetBarrierPrefabs(int pattern, bool isSpecial)
    {
        return isSpecial ? specialBarriers : normalBarriers;
    }

    protected override IBarrierPattern GetBarrierPattern(int pattern, bool isSpecial)
    {
        switch (pattern, isSpecial)
        {
            case (0, false): return n1GridMoveBarrierPattern;
            case (1, false): return n2RandomBarrierPattern;
            case (2, false): return n3CircleRadiusBarrierPattern;
            case (4, false): return n5RowBarrierPattern;
            case (0, true): return s1DoubleRadiusCircleBarrierPattern;
            default: return noneBarrierPattern;
        }
    }

    protected override BarrierSettings GetBarrierSettings(int pattern, bool isSpecial)
    {
        switch (pattern, isSpecial)
        {
            case (0, false): return n1BarrierSettings;
            case (1, false): return n2BarrierSettings;
            case (2, false): return n3BarrierSettings;
            case (4, false): return n5BarrierSettings;
            case (0, true): return s1BarrierSettings;
            default: return noneBarrierSettings;
        }
    }

    protected override Vector3 GetBarrierSpawnPosition(int pattern, bool isSpecial)
    {
        switch (pattern, isSpecial)
        {
            case (0, false): return transform.position;
            case (1, false): return transform.position;
            case (2, false): return transform.position;
            case (4, false): return transform.position + new Vector3(0, -3f, 0);
            case (0, true): return transform.position;
            default: return transform.position;
        }
    }

    protected override Quaternion GetBarrierSpawnRotation(int pattern, bool isSpecial)
    {
        return Quaternion.identity;
    }

    private async UniTask N1_SlowChaseFire()
    {
        var token = this.GetCancellationTokenOnDestroy();
        float duration = normalPhaseDuration / 2;
        float elapsed = 0f;
        float fireTimer = 0f;

        float fireInterval = 1f;

        switch (DifficultyManager.Instance.CurrentDifficulty)
        {
            case DifficultyManager.DifficultyLevel.Easy:
                fireInterval *= 2f;
                break;
            case DifficultyManager.DifficultyLevel.Normal:
                break;
            case DifficultyManager.DifficultyLevel.Hard:
                fireInterval *= 0.75f;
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
                bulletAmount = 15;
                break;
        }

        while (elapsed < duration)
        {
            elapsed += Time.fixedDeltaTime;
            fireTimer += Time.fixedDeltaTime;

            if (player != null)
            {
                Vector3 dir = (player.position - transform.position).normalized;
                rb.linearVelocity = dir * moveSpeed;

                float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
                transform.rotation = Quaternion.Euler(0, 0, angle - 90f);
            }

            if (fireTimer >= fireInterval)
            {
                fireTimer = 0f;
                Vector2 aimDir = (player != null) ? (Vector2)(player.position - transform.position).normalized : Vector2.down;
                BulletPattern.FireGravitySpread(bubbleBulletPrefab, transform.position, aimDir, bulletAmount, 0.5f, 45f, 10f, status.AdjustedAttackPower, (obj) =>
                {
                    var b = obj.GetComponent<BulletBase>();
                    if (b != null)
                    {
                        b.useGravity = false;
                        b.ApplyPhysicsSetting();
                    }
                });

                AudioManager.Instance.PlaySE(spraySE);
            }

            await UniTask.Yield(PlayerLoopTiming.FixedUpdate, token);
        }
        rb.linearVelocity = Vector2.zero;
    }

    private async UniTask N2_ChaseBug()
    {
        var token = this.GetCancellationTokenOnDestroy();
        float duration = normalPhaseDuration / 2;
        float elapsed = 0f;
        float speed = 4.5f;
        float fireTimer = 0f;
        float fireInterval = 0.5f;

        switch (DifficultyManager.Instance.CurrentDifficulty)
        {
            case DifficultyManager.DifficultyLevel.Easy:
                fireInterval *= 2f;
                break;
            case DifficultyManager.DifficultyLevel.Normal:
                break;
            case DifficultyManager.DifficultyLevel.Hard:
                fireInterval *= 0.75f;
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
                bulletAmount = 15;
                break;
        }

        if (bugPrefab != null)
        {
            GameObject bugObj = Instantiate(bugPrefab, GetRandomEdgePos(), Quaternion.identity);
            _currentBug = bugObj.GetComponent<CleanerBug>();
        }

        await UniTask.Delay(1000);

        try
        {
            while (elapsed < duration)
            {
                elapsed += Time.fixedDeltaTime;
                fireTimer += Time.fixedDeltaTime;

                if (_currentBug != null)
                {
                    Vector3 dir = (_currentBug.transform.position - transform.position).normalized;
                    rb.linearVelocity = dir * speed;

                    float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
                    transform.rotation = Quaternion.Euler(0, 0, angle - 90f);

                    if (fireTimer >= fireInterval)
                    {
                        fireTimer = 0f;
                        BulletPattern.FireGravitySpread(bubbleBulletPrefab, transform.position, dir, bulletAmount, 0.5f, 45f, 10f, status.AdjustedAttackPower, (obj) =>
                        {
                            var b = obj.GetComponent<BulletBase>();
                            if (b != null)
                            {
                                b.useGravity = true;
                                b.ApplyPhysicsSetting();
                            }
                        });
                        AudioManager.Instance.PlaySE(spraySE);
                    }
                }
                else
                {
                    if (player != null)
                    {
                        Vector3 dir = (player.position - transform.position).normalized;
                        rb.linearVelocity = dir * speed;
                    }
                }

                await UniTask.Yield(PlayerLoopTiming.FixedUpdate, token);
            }
        }
        finally
        {
            if (_currentBug != null)
            {
                _currentBug.Vanish();
                _currentBug = null;
            }
            rb.linearVelocity = Vector2.zero;
        }
    }

    private async UniTask N3_RandomStopSpinFire()
    {
        var token = this.GetCancellationTokenOnDestroy();
        float duration = normalPhaseDuration / 2;
        float elapsed = 0f;
        while (elapsed < duration)
        {
            Vector3 targetPos = GetRandomPos();
            float moveInterval = 0.5f;
            await LerpMoveToPosition(targetPos, token, moveInterval);

            float spinDuration = 1f;
            float spinElapsed = 0f;
            float fireTimer = 0f;
            float currentAngle = transform.rotation.eulerAngles.z;

            float fireInterval = 0.1f;

            switch (DifficultyManager.Instance.CurrentDifficulty)
            {
                case DifficultyManager.DifficultyLevel.Easy:
                    fireInterval *= 2f;
                    break;
                case DifficultyManager.DifficultyLevel.Normal:
                    break;
                case DifficultyManager.DifficultyLevel.Hard:
                    fireInterval *= 0.75f;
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
                    bulletAmount = 15;
                    break;
            }

            while (spinElapsed < spinDuration)
            {
                float dt = Time.fixedDeltaTime;
                spinElapsed += dt;
                fireTimer += dt;
                elapsed += dt;

                currentAngle += 180f * dt;
                transform.rotation = Quaternion.Euler(0, 0, currentAngle);

                if (fireTimer >= fireInterval)
                {
                    fireTimer = 0f;
                    Vector2 dir = transform.up;
                    BulletPattern.FireGravitySpread(bubbleBulletPrefab, transform.position, dir, bulletAmount, 0.5f, 45f, 10f, status.AdjustedAttackPower, (obj) =>
                    {
                        var b = obj.GetComponent<BulletBase>();
                        if (b != null)
                        {
                            b.useGravity = false;
                            b.ApplyPhysicsSetting();
                        }
                    });
                    AudioManager.Instance.PlaySE(spraySE);
                }

                await UniTask.Yield(PlayerLoopTiming.FixedUpdate, token);
                if (elapsed >= duration) break;
            }
        }
        rb.linearVelocity = Vector2.zero;
    }

    // N4: モップ掛け。ランダム方向に直進、壁際でストップ。直進中、両サイドから泡弾
    private async UniTask N4_MopClean()
    {
        var token = this.GetCancellationTokenOnDestroy();
        float duration = normalPhaseDuration / 2;
        float elapsed = 0f;
        SetMopActive(true);
        trail.enabled = true;

        try
        {
            while (elapsed < duration)
            {
                Vector3 targetPos;
                int retryCount = 0;
                do
                {
                    targetPos = GetRandomEdgePos();
                    retryCount++;
                } while (Vector3.Distance(transform.position, targetPos) < 7.5f && retryCount < 10);

                Vector3 startPos = transform.position;
                Vector3 dir = (targetPos - startPos).normalized;
                dir.z = 0;
                float speed = 15f;

                switch (DifficultyManager.Instance.CurrentDifficulty)
                {
                    case DifficultyManager.DifficultyLevel.Easy:
                        speed *= 0.75f;
                        break;
                    case DifficultyManager.DifficultyLevel.Normal:
                        break;
                    case DifficultyManager.DifficultyLevel.Hard:
                        speed *= 1.5f;
                        break;
                }

                // 速度から「到着にかかる時間」を逆算する
                float distance = Vector2.Distance(startPos, targetPos);
                float timeToMove = distance / speed;
                float moveTimer = 0f;

                float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
                transform.rotation = Quaternion.Euler(0, 0, angle + 90f);

                float fireInterval = 0.1f;
                float fireTimer = 0f;

                if (moppingSE != null) { _moppingAudio.clip = moppingSE; _moppingAudio.volume = 1f; _moppingAudio.Play(); }

                while (moveTimer < timeToMove)
                {
                    float dt = Time.fixedDeltaTime;
                    moveTimer += dt;
                    elapsed += dt;
                    fireTimer += dt;

                    float t = moveTimer / timeToMove;
                    rb.MovePosition(Vector3.Lerp(startPos, targetPos, t));

                    if (fireTimer >= fireInterval)
                    {
                        fireTimer = 0f;

                        Vector2 rightBase = new Vector2(dir.y, -dir.x);
                        Vector2 leftBase = new Vector2(-dir.y, dir.x);

                        Vector2 right = (rightBase + (Vector2)dir * Random.Range(-0.5f, 0.5f)).normalized;
                        Vector2 left = (leftBase + (Vector2)dir * Random.Range(-0.5f, 0.5f)).normalized;

                        if (bubbleBulletPrefab != null)
                        {
                            BulletPattern.FireLine(bubbleBulletPrefab, transform.position, 2, right, 5f, 0f, status.AdjustedAttackPower, (obj) =>
                            {
                                var b = obj.GetComponent<BulletBase>();
                                if (b != null) { b.useGravity = false; b.ApplyPhysicsSetting(); }
                            });
                            BulletPattern.FireLine(bubbleBulletPrefab, transform.position, 2, left, 5f, 0f, status.AdjustedAttackPower, (obj) =>
                            {
                                var b = obj.GetComponent<BulletBase>();
                                if (b != null) { b.useGravity = false; b.ApplyPhysicsSetting(); }
                            });
                        }
                    }

                    await UniTask.Yield(PlayerLoopTiming.FixedUpdate, token);
                    if (elapsed >= duration) break;
                }

                rb.linearVelocity = Vector2.zero;
                rb.MovePosition(targetPos);

                _moppingAudio.Stop();

                await UniTask.Delay(TimeSpan.FromSeconds(0.5f), cancellationToken: token);
                if (elapsed >= duration) break;
            }
        }
        finally
        {
            _moppingAudio.Stop();
            SetMopActive(false);
            trail.enabled = false;
            rb.linearVelocity = Vector2.zero;
        }
    }

    private Vector3 GetRandomEdgePos()
    {
        int side = Random.Range(0, 4);
        switch (side)
        {
            case 0: return new Vector3(minScreenX, Random.Range(minScreenY, maxScreenY), 0);
            case 1: return new Vector3(maxScreenX, Random.Range(minScreenY, maxScreenY), 0);
            case 2: return new Vector3(Random.Range(minScreenX, maxScreenX), maxScreenY, 0);
            case 3: return new Vector3(Random.Range(minScreenX, maxScreenX), minScreenY, 0);
            default: return transform.position;
        }
    }

    private async UniTask N5_SideTrackingFire()
    {
        var token = this.GetCancellationTokenOnDestroy();
        float duration = normalPhaseDuration / 2;
        float elapsed = 0f;
        float fireTimer = 0f;
        float fireInterval = 0.25f;

        switch (DifficultyManager.Instance.CurrentDifficulty)
        {
            case DifficultyManager.DifficultyLevel.Easy:
                fireInterval *= 2f;
                break;
            case DifficultyManager.DifficultyLevel.Normal:
                fireInterval *= 1f;
                break;
            case DifficultyManager.DifficultyLevel.Hard:
                fireInterval *= 0.75f;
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
                bulletAmount = 15;
                break;
        }

        if (bubblingLoopSE != null) { _bubblingAudio.clip = bubblingLoopSE; _bubblingAudio.volume = 1f; _bubblingAudio.Play(); }

        try
        {
            while (elapsed < duration)
            {
                float dt = Time.fixedDeltaTime;
                elapsed += dt;
                fireTimer += dt;

                if (player != null)
                {
                    float playerX = player.position.x;
                    float currentX = transform.position.x;
                    float xDir = Mathf.Sign(playerX - currentX);
                    float playerSpeed = (playerStatus != null && playerStatus.Data != null) ? playerStatus.Data.moveSpeed : 10.0f;

                    if (Mathf.Abs(playerX - currentX) < 0.2f) xDir = 0;

                    rb.linearVelocity = new Vector2(xDir * playerSpeed * 1.5f, 0);
                }

                transform.rotation = Quaternion.identity;

                if (fireTimer >= fireInterval)
                {
                    fireTimer = 0f;
                    BulletPattern.FireGravitySpread(bubbleBulletPrefab, transform.position, Vector2.up, bulletAmount, 0.5f, 45f, 5f, status.AdjustedAttackPower, (obj) =>
                    {
                        var b = obj.GetComponent<BulletBase>();
                        if (b != null)
                        {
                            b.useGravity = true;
                            b.ApplyPhysicsSetting();
                        }
                    });
                }
                await UniTask.Yield(PlayerLoopTiming.FixedUpdate, token);
            }
        }
        finally
        {
            rb.linearVelocity = Vector2.zero;
            _bubblingAudio.Stop();
        }
    }

    public void RegisterVacuumBullet(GameObject bullet)
    {
        if (bullet != null) _vacuumBullets.Add(bullet);
    }

    private async UniTask S1_VacuumCleaner()
    {
        var token = this.GetCancellationTokenOnDestroy();

        float duration = specialPhaseDuration;
        int loopCount = 3;
        float loopDuration = duration / loopCount;

        try
        {
            for (int loop = 0; loop < loopCount; loop++)
            {
                if (token.IsCancellationRequested) break;

                int exCharCount = 7;
                switch (DifficultyManager.Instance.CurrentDifficulty)
                {
                    case DifficultyManager.DifficultyLevel.Easy:
                        exCharCount = 5;
                        break;
                    case DifficultyManager.DifficultyLevel.Normal:
                        exCharCount = 7;
                        break;
                    case DifficultyManager.DifficultyLevel.Hard:
                        exCharCount = 10;
                        break;
                }
                List<ExtraCharacter> exChars = new List<ExtraCharacter>();
                _vacuumBullets.Clear();

                try
                {
                    if (extraCharSE != null) { _extraCharAudio.clip = extraCharSE; _extraCharAudio.volume = 1f; _extraCharAudio.Play(); }

                    float spawnTotalTime = loopDuration * 0.14f;
                    float spawnInterval = spawnTotalTime / exCharCount;
                    float roamTime = loopDuration * 0.25f;
                    float leaveWaitTime = loopDuration * 0.16f;
                    float suckMoveTime = loopDuration * 0.1f;
                    float suckWaitTime = loopDuration * 0.25f;
                    float endWaitTime = loopDuration * 0.1f;

                    float moveTimer = 0f;
                    Vector3 targetPos = GetRandomPos();
                    float roamSpeed = 5f;

                    float spawnElapsed = 0f;
                    int spawnedCount = 0;
                    bool hasLeft = false;

                    float totalRoamTime = spawnTotalTime + roamTime + leaveWaitTime;
                    float elapsedRoam = 0f;

                    while (elapsedRoam < totalRoamTime)
                    {
                        if (token.IsCancellationRequested) break;
                        float dt = Time.fixedDeltaTime;
                        elapsedRoam += dt;
                        moveTimer -= dt;

                        if (moveTimer <= 0 || Vector2.Distance(transform.position, targetPos) < 1f)
                        {
                            targetPos = GetRandomPos();
                            moveTimer = Random.Range(1f, 2f);
                        }

                        rb.linearVelocity = (targetPos - transform.position).normalized * roamSpeed;

                        if (spawnedCount < exCharCount)
                        {
                            spawnElapsed += dt;
                            if (spawnElapsed >= spawnInterval)
                            {
                                spawnElapsed -= spawnInterval;
                                spawnedCount++;
                                if (extraCharPrefab != null)
                                {
                                    Vector3 spawnPos = GetRandomEdgePos();
                                    GameObject exCharObj = Instantiate(extraCharPrefab, spawnPos, Quaternion.identity);
                                    var exChar = exCharObj.GetComponent<ExtraCharacter>();
                                    if (exChar != null)
                                    {
                                        exChar.Initialize(minScreenX, maxScreenX, minScreenY, maxScreenY, dustBulletSprites);
                                        if (extraCharSprites != null && extraCharSprites.Length > 0)
                                        {
                                            exChar.SetSprite(extraCharSprites[Random.Range(0, extraCharSprites.Length)]);
                                        }
                                        exChars.Add(exChar);
                                    }
                                }
                            }
                        }

                        if (!hasLeft && elapsedRoam >= spawnTotalTime + roamTime)
                        {
                            hasLeft = true;
                            foreach (var exChar in exChars)
                            {
                                if (exChar != null) exChar.LeaveScreen();
                            }
                            FadeOutAudio(_extraCharAudio, leaveWaitTime * 0.8f, token).Forget();
                        }

                        await UniTask.Yield(PlayerLoopTiming.FixedUpdate, cancellationToken: token);
                    }
                    rb.linearVelocity = Vector2.zero;

                    if (token.IsCancellationRequested) break;

                    if (vacuumSE != null) { _vacuumAudio.clip = vacuumSE; _vacuumAudio.volume = 1f; _vacuumAudio.Play(); }

                    rb.linearVelocity = Vector2.zero;
                    rb.angularVelocity = 0f;

                    int collectedCount = 0;
                    _vacuumBullets.RemoveAll(item => item == null || !item.activeInHierarchy);

                    foreach (var bulletObj in _vacuumBullets)
                    {
                        if (bulletObj == null) continue;

                        var coll = bulletObj.GetComponent<Collider2D>();
                        if (coll != null) coll.enabled = true;

                        var vac = bulletObj.GetComponent<VacuumBullet>();
                        if (vac == null) vac = bulletObj.AddComponent<VacuumBullet>();

                        vac.StartVacuum(transform, () =>
                        {
                            collectedCount++;
                        });
                    }

                    float vacuumElapsed = 0f;
                    while (_vacuumBullets.Count > 0)
                    {
                        _vacuumBullets.RemoveAll(item => item == null || !item.activeInHierarchy);
                        if (_vacuumBullets.Count == 0) break;

                        vacuumElapsed += Time.deltaTime;
                        await UniTask.Yield(PlayerLoopTiming.Update, token);
                    }

                    FadeOutAudio(_vacuumAudio, endWaitTime * 0.5f, token).Forget();
                    await UniTask.Delay(System.TimeSpan.FromSeconds(suckWaitTime), cancellationToken: token);

                    int shotCount = Mathf.Max(10, collectedCount);
                    Vector2 fireDir = Vector2.down;
                    if (player != null)
                    {
                        fireDir = (player.position - transform.position).normalized;
                        float targetAngle = Mathf.Atan2(fireDir.y, fireDir.x) * Mathf.Rad2Deg;
                        transform.rotation = Quaternion.Euler(0, 0, targetAngle - 90f);
                    }
                    float burstInitialSpeed = 25f;
                    float burstFinalSpeed = 5f;
                    float burstDecelDuration = 1f;

                    AudioManager.Instance.PlaySE(dustSplashSE);

                    float fireInterval = 0.001f;
                    float fireTimer = fireInterval;
                    int shotsFired = 0;

                    float emitStartTime = Time.time;

                    while (shotsFired < shotCount && !token.IsCancellationRequested)
                    {
                        float dt = Time.deltaTime;
                        fireTimer += dt;

                        if (fireTimer >= fireInterval)
                        {
                            fireTimer -= fireInterval;
                            shotsFired++;

                            float angleOffset = Random.Range(-30f, 30f);
                            Vector2 dir = Quaternion.Euler(0, 0, angleOffset) * fireDir;
                            float speedMod = burstInitialSpeed * Random.Range(0.8f, 1.2f);

                            BulletPattern.FireLine(dustBulletPrefab, transform.position, 1, dir, speedMod, 0f, status.AdjustedAttackPower, (obj) =>
                            {
                                var b = obj.GetComponent<BulletBase>();
                                if (b != null)
                                {
                                    b.useGravity = false;
                                    b.ApplyPhysicsSetting();

                                    var vac = obj.GetComponent<VacuumBullet>();
                                    if (vac == null) vac = obj.AddComponent<VacuumBullet>();
                                    vac.LaunchBurst(dir, speedMod, burstFinalSpeed, burstDecelDuration);

                                    if (dustBulletSprites != null && dustBulletSprites.Length > 0)
                                    {
                                        var sr = b.GetComponent<SpriteRenderer>();
                                        if (sr != null) sr.sprite = dustBulletSprites[Random.Range(0, dustBulletSprites.Length)];
                                    }
                                }
                            });
                        }

                        await UniTask.Yield(PlayerLoopTiming.Update, token);
                    }

                    float emitTime = Time.time - emitStartTime;
                    float remainEndWait = endWaitTime - emitTime;
                    if (remainEndWait > 0)
                    {
                        await UniTask.Delay(System.TimeSpan.FromSeconds(remainEndWait), cancellationToken: token);
                    }
                }
                finally
                {
                    if (token.IsCancellationRequested)
                    {
                        foreach (var exChar in exChars)
                        {
                            if (exChar != null) Destroy(exChar.gameObject);
                        }
                    }
                }
            }
        }
        finally
        {
            _extraCharAudio.Stop();
            _vacuumAudio.Stop();
            rb.linearVelocity = Vector2.zero;
        }
    }

    private async UniTask S2_PressureWasher()
    {
        var token = this.GetCancellationTokenOnDestroy();
        float duration = specialPhaseDuration;
        float startTime = Time.time;

        LineRenderer activeBeam = null;
        GameObject activeWaterBeamEffect = null;

        try
        {
            while (Time.time - startTime < duration && !token.IsCancellationRequested)
            {
                float aimElapsed = 0f;
                float lineLength = 30f;

                if (bubblingLoopSE != null) { _bubblingAudio.clip = bubblingLoopSE; _bubblingAudio.volume = 1f; if (!_bubblingAudio.isPlaying) _bubblingAudio.Play(); }

                GameObject warningObj = null;
                BeamWarning beamWarning = null;

                if (s2WarningEffect != null)
                {
                    Vector3 endPos = transform.position + transform.up * lineLength;

                    var result = EffectManager.Instance.PlayBeamWarning(s2WarningEffect, transform.position, endPos, s2WarningTime, s2BeamMaxWidth);
                    warningObj = result as GameObject;

                    if (warningObj != null)
                    {
                        beamWarning = warningObj.GetComponent<BeamWarning>();
                    }
                }

                while (aimElapsed < s2WarningTime)
                {
                    float dt = Time.fixedDeltaTime;
                    aimElapsed += dt;

                    UpdateCleanerMovement(6.0f, moveSpeed);

                    if (player != null)
                    {
                        Vector3 targetDir = (player.position - transform.position).normalized;
                        float targetAngle = Mathf.Atan2(targetDir.y, targetDir.x) * Mathf.Rad2Deg;
                        transform.rotation = Quaternion.Euler(0, 0, targetAngle - 90f);
                    }

                    if (beamWarning != null)
                    {
                        beamWarning.UpdatePositions(transform.position, transform.position + transform.up * lineLength);
                    }

                    await UniTask.Yield(PlayerLoopTiming.FixedUpdate, token);
                }

                if (Time.time - startTime >= duration || token.IsCancellationRequested)
                {
                    break;
                }
                await UniTask.Delay(TimeSpan.FromSeconds(0.1f), cancellationToken: token);
                activeBeam = null;
                activeWaterBeamEffect = null;

                FadeOutAudio(_bubblingAudio, 0.5f, token).Forget();

                if (waterBeamSE != null) { _waterBeamAudio.clip = waterBeamSE; _waterBeamAudio.volume = 1f; _waterBeamAudio.Play(); }

                if (pressureWasherBeam != null)
                {
                    GameObject beamObj = ObjectPoolManager.Instance.GetObject(pressureWasherBeam.gameObject, Vector3.zero, Quaternion.identity);
                    activeBeam = beamObj.GetComponent<LineRenderer>();
                    activeBeam.enabled = true;
                    activeBeam.positionCount = 2;
                    activeBeam.useWorldSpace = true;
                    activeBeam.startWidth = 0f;
                    activeBeam.endWidth = 0f;
                }

                if (WaterBeamEffect != null)
                {
                    activeWaterBeamEffect = ObjectPoolManager.Instance.GetObject(WaterBeamEffect, transform.position, transform.rotation);
                    activeWaterBeamEffect.SetActive(true);
                }

                int layerMask = LayerMask.GetMask("Player", "EdgeWall", "Barrier");
                float hitEffectTimer = 0f;
                float totalBeamTime = s2BeamExpandTime + s2BeamDuration + s2BeamShrinkTime;
                float beamElapsed = 0f;
                bool isFadingOut = false;

                while (beamElapsed < totalBeamTime && !token.IsCancellationRequested)
                {
                    float dt = Time.fixedDeltaTime;
                    beamElapsed += dt;

                    UpdateCleanerMovement(6.0f, moveSpeed);

                    if (beamElapsed >= s2BeamExpandTime + s2BeamDuration && !isFadingOut)
                    {
                        isFadingOut = true;
                        FadeOutAudio(_waterBeamAudio, s2BeamShrinkTime, token).Forget();
                    }

                    float currentWidth = 0f;
                    if (beamElapsed < s2BeamExpandTime)
                    {
                        currentWidth = Mathf.Lerp(0f, s2BeamMaxWidth, beamElapsed / s2BeamExpandTime);
                    }
                    else if (beamElapsed < s2BeamExpandTime + s2BeamDuration)
                    {
                        currentWidth = s2BeamMaxWidth;
                    }
                    else
                    {
                        float shrinkElapsed = beamElapsed - (s2BeamExpandTime + s2BeamDuration);
                        currentWidth = Mathf.Lerp(s2BeamMaxWidth, 0f, shrinkElapsed / s2BeamShrinkTime);
                    }

                    if (activeBeam != null)
                    {
                        activeBeam.startWidth = currentWidth;
                        activeBeam.endWidth = currentWidth;
                    }

                    Vector3 origin = transform.position;
                    Vector3 dir = transform.up;

                    if (player != null)
                    {
                        Vector3 targetDir = (player.position - transform.position).normalized;
                        float currentAngle = transform.rotation.eulerAngles.z + 90f;
                        float targetAngle = Mathf.Atan2(targetDir.y, targetDir.x) * Mathf.Rad2Deg;
                        float nextAngle = Mathf.MoveTowardsAngle(currentAngle, targetAngle, 60f * dt);
                        transform.rotation = Quaternion.Euler(0, 0, nextAngle - 90f);

                        dir = transform.up;
                        if (activeWaterBeamEffect != null) activeWaterBeamEffect.transform.rotation = transform.rotation;
                    }

                    bool isHit = false;
                    Vector2 currentEndPoint = (Vector2)origin + (Vector2)dir * lineLength;

                    if (currentWidth > 0.1f)
                    {
                        RaycastHit2D hit = Physics2D.Raycast(origin, dir, lineLength, layerMask);

                        if (hit.collider != null)
                        {
                            currentEndPoint = hit.point;
                            isHit = true;

                            if (hit.collider.CompareTag("Player"))
                            {
                                var damageable = hit.collider.GetComponent<IDamageable>();
                                if (damageable != null) damageable.TakeDamage(status.AdjustedAttackPower / 2);
                            }
                            else if (hit.collider.CompareTag("EdgeWall") || hit.collider.CompareTag("Barrier"))
                            {
                                int bulletAmount = 3;

                                switch (DifficultyManager.Instance.CurrentDifficulty)
                                {
                                    case DifficultyManager.DifficultyLevel.Easy:
                                        bulletAmount = 1;
                                        break;
                                    case DifficultyManager.DifficultyLevel.Normal:
                                        bulletAmount = 3;
                                        break;
                                    case DifficultyManager.DifficultyLevel.Hard:
                                        bulletAmount = 5;
                                        break;
                                }
                                if (Time.frameCount % 5 == 0)
                                {
                                    Vector2 normal = hit.normal;
                                    BulletPattern.FireGravitySpread(bubbleBulletPrefab, hit.point, normal, bulletAmount, 0.5f, 60f, 5f, status.AdjustedAttackPower, (obj) =>
                                    {
                                        var b = obj.GetComponent<BulletBase>();
                                        if (b != null) { b.useGravity = true; b.ApplyPhysicsSetting(); }
                                    });
                                }
                            }
                        }
                    }

                    if (activeBeam != null)
                    {
                        activeBeam.SetPosition(0, origin);
                        activeBeam.SetPosition(1, currentEndPoint);
                    }

                    if (activeWaterBeamEffect != null)
                    {
                        activeWaterBeamEffect.transform.position = origin;
                    }

                    hitEffectTimer += dt;
                    if (WaterHitEffect != null && isHit && currentWidth > 0.1f)
                    {
                        if (hitEffectTimer >= 0.1f)
                        {
                            hitEffectTimer = 0f;
                            GameObject hitObj = ObjectPoolManager.Instance.GetObject(WaterHitEffect, currentEndPoint, Quaternion.identity);
                            ObjectPoolManager.Instance.Release(hitObj, 1f);
                        }
                    }

                    await UniTask.Yield(PlayerLoopTiming.FixedUpdate, token);
                }

                if (activeBeam != null)
                {
                    ObjectPoolManager.Instance.Release(activeBeam.gameObject);
                    activeBeam = null;
                }
                if (activeWaterBeamEffect != null)
                {
                    ObjectPoolManager.Instance.Release(activeWaterBeamEffect);
                    activeWaterBeamEffect = null;
                }

                rb.linearVelocity = Vector2.zero;

                await UniTask.Delay(1000, cancellationToken: token);
            }
        }
        finally
        {
            _bubblingAudio.Stop();
            _waterBeamAudio.Stop();
            rb.linearVelocity = Vector2.zero;

            if (activeBeam != null) ObjectPoolManager.Instance.Release(activeBeam.gameObject);
            if (activeWaterBeamEffect != null) ObjectPoolManager.Instance.Release(activeWaterBeamEffect);
        }
    }

    private void UpdateCleanerMovement(float targetDistance, float speed)
    {
        if (player == null)
        {
            rb.linearVelocity = Vector2.zero;
            return;
        }

        Vector2 pos = rb.position;
        Vector2 playerPos = player.position;
        Vector2 toPlayer = playerPos - pos;
        float distance = toPlayer.magnitude;
        Vector2 dirToPlayer = distance > 0.001f ? toPlayer.normalized : Vector2.down;

        Vector2 moveDir = Vector2.zero;
        if (distance > targetDistance + 0.5f) moveDir = dirToPlayer;
        else if (distance < targetDistance - 0.5f) moveDir = -dirToPlayer;

        // 2. 画面端からの反発と横へのスライド（回り込み）計算
        float margin = 2.0f;
        float pushX = 0f, pushY = 0f;
        if (pos.x < minScreenX + margin) pushX = (minScreenX + margin) - pos.x;
        if (pos.x > maxScreenX - margin) pushX = (maxScreenX - margin) - pos.x;
        if (pos.y < minScreenY + margin) pushY = (minScreenY + margin) - pos.y;
        if (pos.y > maxScreenY - margin) pushY = (maxScreenY - margin) - pos.y;

        Vector2 wallPush = new Vector2(pushX, pushY);

        if (wallPush.sqrMagnitude > 0.01f)
        {
            // 壁から遠ざかる（壁の反発力と同じ向きの）接線を選んで横にスライドする
            Vector2 tangent1 = new Vector2(-dirToPlayer.y, dirToPlayer.x);
            Vector2 tangent2 = new Vector2(dirToPlayer.y, -dirToPlayer.x);

            float dot1 = Vector2.Dot(tangent1, wallPush);
            float dot2 = Vector2.Dot(tangent2, wallPush);
            Vector2 evadeDir = (dot1 > dot2) ? tangent1 : tangent2;

            moveDir = (moveDir + wallPush * 1.5f + evadeDir * 2.0f).normalized;
        }
        else
        {
            if (moveDir != Vector2.zero) moveDir.Normalize();
        }

        rb.linearVelocity = moveDir * speed;
    }

    private async UniTask S3_GroupRush()
    {
        var token = this.GetCancellationTokenOnDestroy();
        float duration = specialPhaseDuration;
        float elapsed = 0f;
        float returnDuration = 2f;

        try
        {
            SetMopActive(true);
            // 位置ズレバグの防止のためフラグを初期化
            _isMainCleanerRushing = false;

            Vector3 hidePos = new Vector3(0, maxScreenY + 5f, 0);
            await LerpMoveToPosition(hidePos, token, returnDuration);

            float returnTravelTime = 3f;

            var runningRushes = new List<UniTask>();

            if (moppingSE != null) { _moppingAudio.clip = moppingSE; _moppingAudio.volume = 1f; if (!_moppingAudio.isPlaying) _moppingAudio.Play(); }

            float minInterval = rushIntervalMin;
            float maxInterval = rushIntervalMax;

            switch (DifficultyManager.Instance.CurrentDifficulty)
            {
                case DifficultyManager.DifficultyLevel.Easy:
                    minInterval *= 2f;
                    maxInterval *= 2f;
                    break;
                case DifficultyManager.DifficultyLevel.Normal:
                    minInterval *= 1f;
                    maxInterval *= 1f;
                    break;
                case DifficultyManager.DifficultyLevel.Hard:
                    minInterval *= 0.75f;
                    maxInterval *= 0.75f;
                    break;
            }
            while (elapsed < duration - returnTravelTime)
            {
                float interval = Random.Range(minInterval, maxInterval);

                bool hasMainCleaner = false;
                if (!_isMainCleanerRushing && Random.value < 0.33f)
                {
                    hasMainCleaner = true;
                    _isMainCleanerRushing = true;
                }

                runningRushes.Add(S3_SingleGroupRush(0f, hasMainCleaner, token));

                await UniTask.Delay(TimeSpan.FromSeconds(interval), cancellationToken: token);
                elapsed += interval;

                if (token.IsCancellationRequested) return;
            }

            await UniTask.WhenAll(runningRushes);

            _isMainCleanerRushing = false;

            float z = -Camera.main.transform.position.z;
            Vector3 returnPos = Camera.main.ViewportToWorldPoint(new Vector3(0.5f, 0.75f, z));

            if (trail != null) trail.enabled = false;
            transform.position = new Vector3(returnPos.x, maxScreenY + 5f, 0);
            _moppingAudio.Stop();
            SetMopActive(false);

            await LerpMoveToPosition(returnPos, token, returnDuration);
        }
        finally
        {
            _moppingAudio.Stop();
            SetMopActive(false);
            _isMainCleanerRushing = false;
            if (trail != null) trail.enabled = false;
            if (rb != null) rb.linearVelocity = Vector2.zero;
        }
    }

    private async UniTask S3_SingleGroupRush(float initialDelay, bool hasMainCleaner, CancellationToken token)
    {
        try
        {
            await UniTask.Delay(TimeSpan.FromSeconds(initialDelay), cancellationToken: token);

            int edge = Random.Range(0, 4);
            Vector3 centerPos = Vector3.zero;
            Vector3 rushDir = Vector3.zero;
            Vector3 lineDir = Vector3.zero;

            float margin = 2f;
            switch (edge)
            {
                case 0:
                    centerPos = new Vector3(Random.Range(minScreenX + 2f, maxScreenX - 2f), maxScreenY + margin, 0);
                    rushDir = Vector3.down;
                    lineDir = Vector3.right;
                    break;
                case 1:
                    centerPos = new Vector3(Random.Range(minScreenX + 2f, maxScreenX - 2f), minScreenY - margin, 0);
                    rushDir = Vector3.up;
                    lineDir = Vector3.right;
                    break;
                case 2:
                    centerPos = new Vector3(minScreenX - margin, Random.Range(minScreenY + 2f, maxScreenY - 2f), 0);
                    rushDir = Vector3.right;
                    lineDir = Vector3.up;
                    break;
                case 3:
                    centerPos = new Vector3(maxScreenX + margin, Random.Range(minScreenY + 2f, maxScreenY - 2f), 0);
                    rushDir = Vector3.left;
                    lineDir = Vector3.up;
                    break;
            }

            float spacing = 1.0f;
            int totalMembers = hasMainCleaner ? (1 + subCleanersCount) : (subCleanersCount + 1);
            int halfCount = totalMembers / 2;
            float offsetStart = -((totalMembers - 1) * spacing) / 2f;

            var spawnedCleaners = new List<CleanerSubController>();

            for (int i = 0; i < totalMembers; i++)
            {
                Vector3 spawnPos = centerPos + lineDir * (offsetStart + i * spacing);

                if (hasMainCleaner && i == halfCount)
                {
                    if (trail != null) trail.enabled = false;
                    transform.position = spawnPos;
                    float angle = Mathf.Atan2(rushDir.y, rushDir.x) * Mathf.Rad2Deg;
                    transform.rotation = Quaternion.Euler(0, 0, angle + 90f);
                }
                else
                {
                    if (subCleanersPrefab != null)
                    {
                        GameObject subObj = ObjectPoolManager.Instance.GetObject(subCleanersPrefab, spawnPos, Quaternion.identity);
                        if (subObj != null)
                        {
                            var subCtrl = subObj.GetComponent<CleanerSubController>();
                            if (subCtrl != null)
                            {
                                spawnedCleaners.Add(subCtrl);
                            }
                        }
                    }
                }
            }

            foreach (var sub in spawnedCleaners)
            {
                sub.InitializeAndRush(rushDir, subCleanersSpeed, subCleanersWaitTime, status.AdjustedAttackPower);
            }

            if (hasMainCleaner)
            {
                await UniTask.Delay(TimeSpan.FromSeconds(subCleanersWaitTime), cancellationToken: token);

                if (trail != null)
                {
                    trail.Clear();
                    trail.enabled = true;
                }

                float fireInterval = 0.3f;
                float fireTimer = 0f;
                while (true)
                {
                    float dt = Time.fixedDeltaTime;
                    rb.linearVelocity = rushDir * subCleanersSpeed;
                    fireTimer += dt;

                    if (fireTimer >= fireInterval && bubbleBulletPrefab != null)
                    {
                        fireTimer = 0f;

                        Vector2 rightBase = new Vector2(rushDir.y, -rushDir.x);
                        Vector2 leftBase = new Vector2(-rushDir.y, rushDir.x);

                        Vector2 right = (rightBase + (Vector2)rushDir * Random.Range(-0.5f, 0.5f)).normalized;
                        Vector2 left = (leftBase + (Vector2)rushDir * Random.Range(-0.5f, 0.5f)).normalized;

                        BulletPattern.FireLine(bubbleBulletPrefab, transform.position, 1, right, 5f, 0f, status.AdjustedAttackPower, (obj) =>
                        {
                            var b = obj.GetComponent<BulletBase>();
                            if (b != null) { b.useGravity = false; b.ApplyPhysicsSetting(); }
                        });
                        BulletPattern.FireLine(bubbleBulletPrefab, transform.position, 1, left, 5f, 0f, status.AdjustedAttackPower, (obj) =>
                        {
                            var b = obj.GetComponent<BulletBase>();
                            if (b != null) { b.useGravity = false; b.ApplyPhysicsSetting(); }
                        });
                    }

                    await UniTask.Yield(PlayerLoopTiming.FixedUpdate, token);

                    Vector3 pos = transform.position;
                    if (pos.x < minScreenX - 3f || pos.x > maxScreenX + 3f ||
                        pos.y < minScreenY - 3f || pos.y > maxScreenY + 3f)
                    {
                        break;
                    }
                }
                trail.enabled = false;
                rb.linearVelocity = Vector2.zero;

                if (trail != null) trail.enabled = false;
                rb.linearVelocity = Vector2.zero;
                _isMainCleanerRushing = false;
                transform.position = new Vector3(0, maxScreenY + 5f, 0);
                transform.rotation = Quaternion.identity;
            }
        }
        finally
        {
            trail.enabled = false;
            rb.linearVelocity = Vector2.zero;
        }
    }

    private void SetMopActive(bool isActive)
    {
        if (mopObject != null)
        {
            mopObject.SetActive(isActive);
            if (isActive)
            {
                var h = mopHitbox.GetComponent<WeaponHitbox>();
                if (h != null)
                {
                    h.Initialize(this, status.AdjustedAttackPower * 2);
                }
            }
        }
    }
}
