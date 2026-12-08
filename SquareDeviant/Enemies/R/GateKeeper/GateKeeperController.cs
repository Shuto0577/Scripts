using UnityEngine;
using System.Collections.Generic;
using System;
using Cysharp.Threading.Tasks;
using Random = UnityEngine.Random;
using System.Threading;

// TODO : リファクタリング対象。難易度による変数変化などを、専用関数を用いて行うようにする。
public class GateKeeperController : EnemyBaseController
{
    [Header("GateKeeper 設定")]
    [SerializeField] private GameObject bulletPrefab;
    [SerializeField] private GameObject explosiveBulletPrefab;
    [SerializeField] private GameObject hammerBulletPrefab;
    [SerializeField] private GameObject s3HammerPrefab;
    [SerializeField] private GameObject weapon;
    [SerializeField] private GameObject slashHitbox;
    [SerializeField] private GameObject rushHitbox;
    [SerializeField] private TrailRenderer hammerTrail;
    [SerializeField] private TrailRenderer characterTrail;
    [SerializeField] private EffectDataSO roarEffect;

    [Header("バリア設定")]
    [SerializeField] private List<GameObject> normalBarriers;
    [SerializeField] private List<GameObject> n2Barriers;
    [SerializeField] private List<GameObject> n3Barriers;

    [Header("バリアパターン設定")]
    [SerializeField] private BaseBarrierPatternSO n1MoveBarrierPattern;
    [SerializeField] private BaseBarrierPatternSO n2CannotBreakBarrierPattern;
    [SerializeField] private BaseBarrierPatternSO n3RowBarrierPattern;
    [SerializeField] private BaseBarrierPatternSO n4RadiusSquareBarrierPattern;
    [SerializeField] private BaseBarrierPatternSO n5RandomBarrierPattern;
    [SerializeField] private BaseBarrierPatternSO noneBarrierPattern;

    [Header("バリア詳細設定")]
    [SerializeField] private BarrierSettings n1BarrierSettings;
    [SerializeField] private BarrierSettings n2BarrierSettings;
    [SerializeField] private BarrierSettings n3BarrierSettings;
    [SerializeField] private BarrierSettings n4BarrierSettings;
    [SerializeField] private BarrierSettings n5BarrierSettings;
    [SerializeField] private BarrierSettings noneBarrierSettings;

    [Header("SE")]
    [SerializeField] private AudioClip roarSE;
    [SerializeField] private AudioClip throwSE;
    [SerializeField] private AudioClip battingSE;
    [SerializeField] private AudioClip rotationSE;
    [SerializeField] private AudioClip rushSE;
    [SerializeField] private AudioClip clashSE;
    [SerializeField] private AudioClip hammerBulletSE;

    private Transform player;
    private CharacterStatus playerStatus;
    private Animator anim;

    // N1突進時、物理挙動のめり込みを防止するためのレイキャスト結果キャッシュ
    private RaycastHit2D[] _rayResults = new RaycastHit2D[1];
    private ContactFilter2D _wallFilter;

    protected override void Start()
    {
        normalPatternMax = 5;
        specialPatternMax = 2;

        base.Start();

        GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
        if (playerObj != null)
        {
            player = playerObj.transform;
            playerStatus = playerObj.GetComponent<CharacterStatus>();
        }

        if (anim == null) anim = GetComponentInChildren<Animator>();

        if (hammerTrail != null) hammerTrail.enabled = false;
        if (characterTrail != null) characterTrail.enabled = false;
    }

    protected override void Awake()
    {
        base.Awake();

        _wallFilter = new ContactFilter2D();
        _wallFilter.SetLayerMask(LayerMask.GetMask("EdgeWall", "Barrier"));
        _wallFilter.useTriggers = false;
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
            default: return Camera.main.ViewportToWorldPoint(new Vector3(0.5f, 0.75f, z));
        }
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
                case 0: await N1_ChargeAndSideFire(); break;
                case 1: await N2_HammerReflection(); break;
                case 2: await N3_RoarAndRain(); break;
                case 3: await N4_BatterUp(); break;
                case 4: await N5_SpinHammerChase(); break;
                default: await UniTask.Delay(500, cancellationToken: this.GetCancellationTokenOnDestroy()); break;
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
                case 0: await S1_SpinHammerExpandContract(); break;
                case 1: await S2_RoarSpiralRain(); break;
                case 2: await S3_GiantHammerPinch(); break;
                default: await UniTask.Delay(500, cancellationToken: this.GetCancellationTokenOnDestroy()); break;
            }
        }
        catch (OperationCanceledException) { }
    }

    protected override List<GameObject> GetBarrierPrefabs(int pattern, bool isSpecial)
    {
        switch (pattern, isSpecial)
        {
            case (0, false): return normalBarriers;
            case (1, false): return n2Barriers;
            case (2, false): return n3Barriers;
            case (3, false): return normalBarriers;
            case (4, false): return normalBarriers;
            default: return normalBarriers;
        }
    }

    protected override IBarrierPattern GetBarrierPattern(int pattern, bool isSpecial)
    {
        switch (pattern, isSpecial)
        {
            case (0, false): return n1MoveBarrierPattern;
            case (1, false): return n2CannotBreakBarrierPattern;
            case (2, false): return n3RowBarrierPattern;
            case (3, false): return n4RadiusSquareBarrierPattern;
            case (4, false): return n5RandomBarrierPattern;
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
            case (3, false): return n4BarrierSettings;
            case (4, false): return n5BarrierSettings;
            default: return noneBarrierSettings;
        }
    }

    protected override Vector3 GetBarrierSpawnPosition(int pattern, bool isSpecial)
    {
        if (pattern == 2 && !isSpecial) return transform.position + new Vector3(0, -5f, 0);
        return transform.position;
    }

    protected override Quaternion GetBarrierSpawnRotation(int pattern, bool isSpecial)
    {
        return Quaternion.identity;
    }

    private void SetHitboxActive(GameObject hitBox, bool active, int damage)
    {
        if (hitBox != null)
        {
            hitBox.SetActive(active);
            if (active)
            {
                var h = hitBox.GetComponent<WeaponHitbox>();
                if (h != null)
                {
                    h.Initialize(this, damage);
                }
            }
        }
    }
    
    private async UniTask N1_ChargeAndSideFire()
    {
        if (player == null) return;

        Vector2 targetPos = player.position;
        Vector2 startPos = transform.position;
        Vector2 dir = (targetPos - startPos).normalized;
        float elapsed = 0f;
        float aimDuration = 0.25f;

        switch (DifficultyManager.Instance.CurrentDifficulty)
        {
            case DifficultyManager.DifficultyLevel.Easy:
                aimDuration = 1f;
                break;
            case DifficultyManager.DifficultyLevel.Normal:
                aimDuration = 0.5f;
                break;
            case DifficultyManager.DifficultyLevel.Hard:
                aimDuration = 0.25f;
                break;
        }

        while (elapsed < aimDuration)
        {
            anim.SetTrigger("RushReady");
            elapsed += Time.deltaTime;
            // 突進開始直前までプレイヤーを正確に狙い続けることで回避の難易度を上げる
            if (player != null) dir = (player.position - (Vector3)rb.position).normalized;
            transform.rotation = Quaternion.Euler(0, 0, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg + 90f);
            await UniTask.Yield(PlayerLoopTiming.FixedUpdate, this.GetCancellationTokenOnDestroy());
        }

        float chargeSpeed = 20f;
        bool isCollision = false;

        SetHitboxActive(rushHitbox, true, status.AdjustedAttackPower);
        anim.SetBool("Rush", true);

        var token = this.GetCancellationTokenOnDestroy();

        float fireInterval = 0.1f;
        float fireTimer = 0f;

        int _playerLayer = LayerMask.NameToLayer("Player");
        int _enemyLayer = LayerMask.NameToLayer("Enemy");
        if (_playerLayer != -1 && _enemyLayer != -1)
            Physics2D.IgnoreLayerCollision(_playerLayer, _enemyLayer, true);

        if (characterTrail != null) characterTrail.enabled = true;
        if (hammerTrail != null) hammerTrail.enabled = true;

        rb.linearVelocity = dir * chargeSpeed;
        AudioManager.Instance.PlaySE(rushSE);

        try
        {
            while (!isCollision)
            {
                float checkDist = chargeSpeed * Time.fixedDeltaTime;

                int count = rb.Cast(dir, _wallFilter, _rayResults, checkDist);

                if (count > 0)
                {
                    isCollision = true;

                    rb.linearVelocity = Vector2.zero;

                    // 高速移動による物理演算のめり込みを防止し、壁際でのスタックを回避する
                    Vector2 hitPoint = _rayResults[0].point;
                    Vector2 normal = _rayResults[0].normal;
                    rb.MovePosition(hitPoint + normal * 0.5f);

                    if (normal == Vector2.zero) normal = -dir;
                    AudioManager.Instance.PlaySE(clashSE);
                    if (bulletPrefab != null)
                    {
                        int bulletAmount = 30;
                        switch (DifficultyManager.Instance.CurrentDifficulty)
                        {
                            case DifficultyManager.DifficultyLevel.Easy:
                                bulletAmount = 10;
                                break;
                            case DifficultyManager.DifficultyLevel.Normal:
                                bulletAmount = 30;
                                break;
                            case DifficultyManager.DifficultyLevel.Hard:
                                bulletAmount = 50;
                                break;
                        }

                        BulletPattern.FireGravitySpread(bulletPrefab, transform.position, normal, bulletAmount, 1f, 60f, 10f, status.AdjustedAttackPower, (obj) =>
                        {
                            var bullet = obj.GetComponent<BulletBase>();
                            if (bullet != null)
                            {
                                bullet.useGravity = true;
                                bullet.ApplyPhysicsSetting();
                            }
                        });
                    }
                    CameraShake.Instance?.Shake(0.5f, 0.2f);
                }

                if (!isCollision)
                {
                    fireTimer += Time.fixedDeltaTime;
                    if (fireTimer >= fireInterval)
                    {
                        fireTimer = 0f;
                        Vector2 right = new Vector2(dir.y, -dir.x);
                        Vector2 left = -right;
                        if (bulletPrefab != null && DifficultyManager.Instance.CurrentDifficulty != DifficultyManager.DifficultyLevel.Easy)
                        {
                            BulletPattern.FireLine(bulletPrefab, transform.position, 1, right, 10f, 0f, status.AdjustedAttackPower);
                            BulletPattern.FireLine(bulletPrefab, transform.position, 1, left, 10f, 0f, status.AdjustedAttackPower);
                        }
                    }
                }

                await UniTask.Yield(PlayerLoopTiming.FixedUpdate, token);
            }
        }
        finally
        {
            rb.linearVelocity = Vector2.zero;
            transform.rotation = Quaternion.identity;
            SetHitboxActive(rushHitbox, false, 0);
            anim.SetBool("Rush", false);
            if (characterTrail != null) characterTrail.enabled = false;
            if (hammerTrail != null) hammerTrail.enabled = false;

            if (_playerLayer != -1 && _enemyLayer != -1)
                Physics2D.IgnoreLayerCollision(_playerLayer, _enemyLayer, false);
        }

        await UniTask.Delay(500, cancellationToken: token);
    }

    private async UniTask N2_HammerReflection()
    {
        float waitTime = 2f;
        switch (DifficultyManager.Instance.CurrentDifficulty)
        {
            case DifficultyManager.DifficultyLevel.Easy:
                waitTime = 3f;
                break;
            case DifficultyManager.DifficultyLevel.Normal:
                waitTime = 1f;
                break;
            case DifficultyManager.DifficultyLevel.Hard:
                waitTime = 2f;
                break;
        }

        if (player == null || hammerBulletPrefab == null) return;

        try
        {
            anim.SetTrigger("Attack");

            await UniTask.Delay(300, cancellationToken: this.GetCancellationTokenOnDestroy());
            weapon.SetActive(false);

            AudioManager.Instance.PlaySE(throwSE);

            Vector2 dir = (player.position - transform.position).normalized;
            GameObject hammerObj = ObjectPoolManager.Instance.GetObject(hammerBulletPrefab, transform.position, Quaternion.identity);
            HammerBullet hammer = hammerObj.GetComponent<HammerBullet>();

            if (hammer != null)
            {
                hammer.Initialize(dir, 15f, status.AdjustedAttackPower);
                hammer.useReflection = true;
                hammer.usePenetration = true;
                hammer.maxBounceCount = 5;

                if (DifficultyManager.Instance.CurrentDifficulty == DifficultyManager.DifficultyLevel.Hard)
                {
                    hammer.OnReflectCallback = (pos) =>
                    {
                        // 反射地点からFireCircle
                        if (bulletPrefab != null)
                            BulletPattern.FireCircle(bulletPrefab, pos, 20, 15f, status.AdjustedAttackPower);
                    };
                }
            }

            // 投げてから少し待機
            await UniTask.Delay(TimeSpan.FromSeconds(waitTime), cancellationToken: this.GetCancellationTokenOnDestroy());
        }
        finally
        {
            if (weapon != null) weapon.SetActive(true);
        }
    }

    private async UniTask N3_RoarAndRain()
    {
        var token = this.GetCancellationTokenOnDestroy();

        // プレイヤーの視線を上に誘導しつつ、落下物による回避行動を強要する
        float elapsed = 0f;
        float interval = 0.075f;
        float timer = 0f;
        float roarTimer = 0f;

        switch (DifficultyManager.Instance.CurrentDifficulty)
        {
            case DifficultyManager.DifficultyLevel.Easy:
                interval = 0.25f;
                break;
            case DifficultyManager.DifficultyLevel.Normal:
                interval = 0.1f;
                break;
            case DifficultyManager.DifficultyLevel.Hard:
                interval = 0.075f;
                break;
        }

        float spawnY = maxScreenY - 1f;
        float leftX = minScreenX;
        float rightX = maxScreenX;

        while (elapsed < normalPhaseDuration / 2)
        {
            elapsed += Time.deltaTime;
            roarTimer += Time.deltaTime;
            timer += Time.deltaTime;

            if (roarEffect != null && roarTimer >= 0.5f)
            {
                roarTimer = 0f;
                CameraShake.Instance.Shake(1f, 0.05f);
                EffectManager.Instance.PlayEffect(roarEffect, transform.position, 5f);
            }

            if (timer >= interval)
            {
                timer = 0f;
                Vector3 spawnPos = new Vector3(Random.Range(leftX, rightX), spawnY, 0);

                GameObject prefab = (Random.value < 0.1f) ? explosiveBulletPrefab : bulletPrefab;

                BulletPattern.FireLine(prefab, spawnPos, 1, Vector2.down, Random.Range(5f, 10f), 0, status.AdjustedAttackPower, (obj) =>
                {
                    var b = obj.GetComponent<BulletBase>();
                    if (b != null)
                    {
                        b.useGravity = true;
                        b.useReflection = false;
                        b.ApplyPhysicsSetting();
                    }
                });
            }
            await UniTask.Yield(PlayerLoopTiming.Update, token);
        }
    }

    private async UniTask N4_BatterUp()
    {
        var token = this.GetCancellationTokenOnDestroy();

        if (player == null) return;

        float duration = normalPhaseDuration / 2f;
        float elapsed = 0f;

        try
        {
            while (elapsed < duration)
            {
                if (duration - elapsed < 2.0f) break;

                elapsed += 2.0f;
                Vector2 targetPos = player.position;
                Vector2 startPos = transform.position;
                Vector2 dir = (targetPos - startPos).normalized;
                transform.rotation = Quaternion.Euler(0, 0, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg + 90f);

                Vector3 diff = (player.position - transform.position).normalized * 2.0f;
                Vector3 ballPos = transform.position + diff;

                GameObject ballObj = ObjectPoolManager.Instance.GetObject(explosiveBulletPrefab, ballPos, Quaternion.identity);
                BulletExploder ball = ballObj.GetComponent<BulletExploder>();
                if (ball != null)
                {
                    ball.Initialize(Vector2.zero, 0f, status.AdjustedAttackPower * 2);
                }

                anim.SetTrigger("Attack");
                await UniTask.Delay(300, cancellationToken: token);

                if (ball != null && ball.gameObject.activeSelf)
                {
                    int smallBulletAmount = 20;
                    switch (DifficultyManager.Instance.CurrentDifficulty)
                    {
                        case DifficultyManager.DifficultyLevel.Easy:
                            smallBulletAmount = 5;
                            break;
                        case DifficultyManager.DifficultyLevel.Normal:
                            smallBulletAmount = 10;
                            break;
                        case DifficultyManager.DifficultyLevel.Hard:
                            smallBulletAmount = 20;
                            break;
                    }
                    AudioManager.Instance.PlaySE(battingSE);
                    SetHitboxActive(slashHitbox, true, status.AdjustedAttackPower);
                    Vector2 shotDir = (player.position - transform.position).normalized;
                    ball.Initialize(shotDir, 20f, status.AdjustedAttackPower * 2);
                    ball.Setting(amount: smallBulletAmount, speed: 10f, gravity: false, reflection: true, penetration: true, bounceAmount: 5);
                }

                SetHitboxActive(slashHitbox, false, 0);
                await UniTask.Delay(500, cancellationToken: token);
            }
        }
        finally
        {
            transform.rotation = Quaternion.identity;
            SetHitboxActive(slashHitbox, false, 0);
        }
    }

    private async UniTask N5_SpinHammerChase()
    {
        float waitDuration = 2f;
        float elapsed = 0f;
        var token = this.GetCancellationTokenOnDestroy();

        try
        {
            anim.SetTrigger("RushReady");
            await UniTask.Delay(TimeSpan.FromSeconds(waitDuration), cancellationToken: token);
            anim.SetBool("Rush", true);
            SetHitboxActive(rushHitbox, true, status.AdjustedAttackPower);
            hammerTrail.enabled = true;

            float rotateAngle = 0f;
            float fireTimer = 0f;
            float fireInterval = 0.005f;
            switch (DifficultyManager.Instance.CurrentDifficulty)
            {
                case DifficultyManager.DifficultyLevel.Easy:
                    fireInterval = 0.005f;
                    break;
                case DifficultyManager.DifficultyLevel.Normal:
                    fireInterval = 0.05f;
                    break;
                case DifficultyManager.DifficultyLevel.Hard:
                    fireInterval = 0.005f;
                    break;
            }

            AudioManager.Instance.SetLoopSound(rotationSE);
            while (elapsed < specialPhaseDuration - waitDuration)
            {
                float dt = Time.fixedDeltaTime;
                elapsed += dt;

                if (player != null)
                {
                    Vector2 dir = (player.position - transform.position).normalized;
                    rb.MovePosition(rb.position + dir * status.Data.moveSpeed * dt);
                }

                rotateAngle += 360f * dt * 3f;
                transform.rotation = Quaternion.Euler(0, 0, rotateAngle);

                if (elapsed % 0.2f < dt)
                {
                    if (rushHitbox != null)
                    {
                        var hb = rushHitbox.GetComponent<WeaponHitbox>();
                        if (hb != null) hb.ResetHit();
                    }
                }

                fireTimer += dt;
                if (fireTimer > fireInterval && DifficultyManager.Instance.CurrentDifficulty != DifficultyManager.DifficultyLevel.Easy)
                {
                    fireTimer = 0f;
                    BulletPattern.AngleChangingFire(bulletPrefab, transform.position, 1, 10f, rotateAngle, status.AdjustedAttackPower);
                }

                await UniTask.Yield(PlayerLoopTiming.FixedUpdate, token);
            }
        }
        finally
        {
            AudioManager.Instance.StopLoopSound(rotationSE);
            SetHitboxActive(rushHitbox, false, 0);
            if (anim != null) anim.SetBool("Rush", false);
            if (hammerTrail != null) hammerTrail.enabled = false;
            transform.rotation = Quaternion.identity;
        }
    }

    private async UniTask S1_SpinHammerExpandContract()
    {
        var token = this.GetCancellationTokenOnDestroy();

        int hammerCount = 6;

        switch (DifficultyManager.Instance.CurrentDifficulty)
        {
            case DifficultyManager.DifficultyLevel.Easy:
                hammerCount = 3;
                break;
            case DifficultyManager.DifficultyLevel.Normal:
                hammerCount = 5;
                break;
            case DifficultyManager.DifficultyLevel.Hard:
                hammerCount = 6;
                break;
        }
        GameObject[] hammers = new GameObject[hammerCount];
        float duration = specialPhaseDuration;
        float elapsed = 0f;

        void InitializeHammer(GameObject h)
        {
            var hb = h.GetComponent<BulletBase>();
            if (hb != null)
            {
                hb.Initialize(Vector2.zero, 0f, status.AdjustedAttackPower * 2);
                hb.useGravity = false;
                hb.useReflection = false;
                hb.usePenetration = true;
                hb.ApplyPhysicsSetting();
            }

            var hammer = h.GetComponent<HammerBullet>();
            if (hammer != null)
            {
                hammer.useReflectSE = false;
            }
        }

        for (int i = 0; i < hammerCount; i++)
        {
            hammers[i] = ObjectPoolManager.Instance.GetObject(hammerBulletPrefab, transform.position, Quaternion.identity);
            InitializeHammer(hammers[i]);
        }

        try
        {
            float radius = 1.0f;
            float currentAngle = 0f;
            float fireTimer = 0f;
            float fireInterval = 0.08f;

            float phaseTimer = 0f;

            while (elapsed < duration)
            {
                float dt = Time.fixedDeltaTime;
                elapsed += dt;
                phaseTimer += dt;

                float phaseCycle = 3f;
                float t = phaseTimer % phaseCycle;

                float maxRadius = 10f;
                float expandDuration = 1.5f;

                switch (DifficultyManager.Instance.CurrentDifficulty)
                {
                    case DifficultyManager.DifficultyLevel.Easy:
                        maxRadius = 5f;
                        expandDuration = 2f;
                        break;
                    case DifficultyManager.DifficultyLevel.Normal:
                        maxRadius = 7.5f;
                        expandDuration = 1.5f;
                        break;
                    case DifficultyManager.DifficultyLevel.Hard:
                        maxRadius = 7.5f;
                        expandDuration = 1.5f;
                        break;
                }

                if (t < expandDuration)
                {
                    radius = Mathf.Lerp(0f, maxRadius, t);
                }
                else if (t < phaseCycle)
                {
                    radius = Mathf.Lerp(maxRadius, 0f, t - expandDuration);
                }
                currentAngle += 60f * dt;

                fireTimer += dt;
                bool shouldFire = fireTimer >= fireInterval;
                if (shouldFire) fireTimer = 0f;

                for (int i = 0; i < hammerCount; i++)
                {
                    if (hammers[i] == null || !hammers[i].activeSelf)
                    {
                        hammers[i] = ObjectPoolManager.Instance.GetObject(hammerBulletPrefab, transform.position, Quaternion.identity);
                        InitializeHammer(hammers[i]);
                    }

                    float angle = currentAngle + 360f / hammerCount * i;
                    Vector3 offset = Quaternion.Euler(0, 0, angle) * Vector3.up * radius;
                    hammers[i].transform.position = transform.position + offset;

                    if (shouldFire && radius != 0f)
                    {
                        Vector2 targetDir = (transform.position - hammers[i].transform.position).normalized;
                        BulletPattern.FireLine(bulletPrefab, hammers[i].transform.position, 1, targetDir, 10f, 0f, status.AdjustedAttackPower);
                    }

                    if (fireTimer >= fireInterval * 4)
                    {
                        AudioManager.Instance.PlaySE(hammerBulletSE);
                    }
                }

                await UniTask.Yield(PlayerLoopTiming.FixedUpdate, token);
            }
        }
        finally
        {
            foreach (var h in hammers)
            {
                if (h != null && h.activeSelf) h.SetActive(false);
                var hammer = h.GetComponent<HammerBullet>();
                if (hammer != null)
                {
                    hammer.useReflectSE = true;
                }
            }
        }
    }

    private async UniTask S2_RoarSpiralRain()
    {
        var token = this.GetCancellationTokenOnDestroy();

        float duration = specialPhaseDuration;
        float elapsed = 0f;

        float orbitSpawnTimer = 0f;
        float orbitSpawnInterval = 0.5f;

        int bulletAmount = 20;

        switch (DifficultyManager.Instance.CurrentDifficulty)
        {
            case DifficultyManager.DifficultyLevel.Easy:
                orbitSpawnInterval = 1f;
                bulletAmount = 10;
                break;
            case DifficultyManager.DifficultyLevel.Normal:
                orbitSpawnInterval = 0.75f;
                bulletAmount = 20;
                break;
            case DifficultyManager.DifficultyLevel.Hard:
                orbitSpawnInterval = 0.5f;
                bulletAmount = 20;
                break;
        }

        float spawnY = maxScreenY - 1f;
        float leftX = minScreenX + 1f;
        float rightX = maxScreenX - 1f;

        while (elapsed < duration)
        {
            float dt = Time.fixedDeltaTime;
            elapsed += dt;
            orbitSpawnTimer += dt;

            CameraShake.Instance.Shake(0.1f, 0.1f);

            if (orbitSpawnTimer >= orbitSpawnInterval)
            {
                if (roarEffect != null) EffectManager.Instance.PlayEffect(roarEffect, transform.position, 5f);
                orbitSpawnTimer = 0f;
                FireExpandingOrbitBullets(bulletAmount);
            }
            await UniTask.Yield(PlayerLoopTiming.FixedUpdate, token);
        }
    }

    private async UniTask S3_GiantHammerPinch()
    {
        var token = this.GetCancellationTokenOnDestroy();

        if (s3HammerPrefab == null)
        {
            Debug.LogWarning("[GateKeeper] s3HammerPrefab が未設定です。");
            return;
        }

        await UniTask.WhenAll(
            S3_TopRoamLoop(specialPhaseDuration, token),
            ExecuteS3PinchSequence(token)
        );
    }

    private async UniTask ExecuteS3PinchSequence(System.Threading.CancellationToken token)
    {
        float duration = specialPhaseDuration;
        float elapsed = 0f;

        float topY = minScreenY;
        float bottomY = maxScreenY;
        float leftX = minScreenX - 2.5f;
        float rightX = maxScreenX + 2.5f;

        float segmentHeight = (topY - bottomY) / 4f;

        while (elapsed < duration)
        {
            if (duration - elapsed < 4.0f) break;

            int safeZoneIndex = Random.Range(0, 4);

            var activeHammers = new System.Collections.Generic.List<(GameObject obj, bool isLeft, float centerY)>();

            try
            {
                var hiddenXDict = new System.Collections.Generic.Dictionary<GameObject, float>();
                var peekXDict = new System.Collections.Generic.Dictionary<GameObject, float>();
                var rushXDict = new System.Collections.Generic.Dictionary<GameObject, float>();

                for (int j = 0; j < 4; j++)
                {
                    if (j == safeZoneIndex) continue;
                    float centerY = bottomY + segmentHeight * j + segmentHeight / 2f;

                    Vector3 leftPos = new Vector3(leftX - 5f, centerY, 0);
                    Vector3 rightPos = new Vector3(rightX + 5f, centerY, 0);

                    GameObject leftHammer = ObjectPoolManager.Instance.GetObject(s3HammerPrefab, leftPos, Quaternion.identity);
                    GameObject rightHammer = ObjectPoolManager.Instance.GetObject(s3HammerPrefab, rightPos, Quaternion.identity);

                    foreach (var hammerObj in new[] { leftHammer, rightHammer })
                    {
                        var gh = hammerObj.GetComponent<GiantHammerS3>();
                        if (gh != null) gh.Initialize(status.AdjustedAttackPower * 2, status);
                    }

                    var sr = leftHammer.GetComponent<SpriteRenderer>();
                    if (sr != null && sr.sprite != null)
                    {
                        float spriteSize = Mathf.Max(sr.sprite.bounds.size.x, sr.sprite.bounds.size.y);
                        float scaleFactor = spriteSize > 0f ? segmentHeight / spriteSize : 1f;
                        Vector3 baseScale = s3HammerPrefab.transform.localScale;

                        leftHammer.transform.localScale = baseScale * scaleFactor;
                        leftHammer.transform.rotation = Quaternion.Euler(0, 0, 90f);

                        rightHammer.transform.localScale = baseScale * scaleFactor;
                        rightHammer.transform.rotation = Quaternion.Euler(0, 0, -90f);
                    }

                    activeHammers.Add((leftHammer, true, centerY));
                    activeHammers.Add((rightHammer, false, centerY));
                }

                foreach (var h in activeHammers)
                {
                    float edgeOffsetX = 0f;
                    var boxCol = h.obj.GetComponent<BoxCollider2D>();
                    if (boxCol != null)
                    {
                        // 1フレーム目のbounds遅延対策: ローカルの4つ角をワールド座標にして正確な端のX座標を算出
                        Vector2 offset = boxCol.offset;
                        Vector2 extents = boxCol.size * 0.5f;
                        Vector2 p1 = offset + new Vector2(extents.x, extents.y);
                        Vector2 p2 = offset + new Vector2(extents.x, -extents.y);
                        Vector2 p3 = offset + new Vector2(-extents.x, extents.y);
                        Vector2 p4 = offset + new Vector2(-extents.x, -extents.y);

                        Transform tStr = h.obj.transform;
                        float maxX = Mathf.Max(
                            tStr.TransformPoint(p1).x,
                            tStr.TransformPoint(p2).x,
                            tStr.TransformPoint(p3).x,
                            tStr.TransformPoint(p4).x
                        );
                        float minX = Mathf.Min(
                            tStr.TransformPoint(p1).x,
                            tStr.TransformPoint(p2).x,
                            tStr.TransformPoint(p3).x,
                            tStr.TransformPoint(p4).x
                        );

                        edgeOffsetX = h.isLeft ? (maxX - tStr.position.x)
                                               : (minX - tStr.position.x);
                    }
                    else
                    {
                        var gh = h.obj.GetComponent<GiantHammerS3>();
                        if (gh != null && gh.FirePoint != null)
                            edgeOffsetX = gh.FirePoint.position.x - h.obj.transform.position.x;
                    }

                    float hiddenX = h.isLeft ? leftX - 5f : rightX + 5f;
                    hiddenXDict[h.obj] = hiddenX;

                    h.obj.transform.position = new Vector3(hiddenX, h.centerY, 0);

                    float peekTargetEdge = h.isLeft ? leftX + 3f : rightX - 3f;
                    peekXDict[h.obj] = peekTargetEdge - edgeOffsetX;

                    rushXDict[h.obj] = 0f - edgeOffsetX;
                }

                float peekDuration = 1.0f;
                float t = 0f;
                while (t < peekDuration)
                {
                    t += Time.deltaTime;
                    float progress = Mathf.Clamp01(t / peekDuration);
                    foreach (var h in activeHammers)
                    {
                        float startX = hiddenXDict[h.obj];
                        float endX = peekXDict[h.obj];
                        h.obj.transform.position = new Vector3(Mathf.Lerp(startX, endX, progress), h.centerY, 0);
                    }
                    await UniTask.Yield(PlayerLoopTiming.Update, token);
                }
                elapsed += peekDuration;

                await UniTask.Delay(1000, cancellationToken: token);
                elapsed += 1.0f;

                float rushDuration = 0.5f;
                t = 0f;
                while (t < rushDuration)
                {
                    t += Time.deltaTime;
                    float progress = Mathf.Clamp01(t / rushDuration);
                    foreach (var h in activeHammers)
                    {
                        float startX = peekXDict[h.obj];
                        float endX = rushXDict[h.obj];
                        h.obj.transform.position = new Vector3(Mathf.Lerp(startX, endX, progress), h.centerY, 0);
                    }
                    await UniTask.Yield(PlayerLoopTiming.Update, token);
                }
                elapsed += rushDuration;

                CameraShake.Instance?.Shake(0.5f, 0.5f);
                AudioManager.Instance.PlaySE(clashSE);
                await UniTask.Delay(TimeSpan.FromSeconds(1), cancellationToken: token);

                var fireTasks = new System.Collections.Generic.List<UniTask>();
                if (DifficultyManager.Instance.CurrentDifficulty != DifficultyManager.DifficultyLevel.Easy)
                {
                    for (int j = 0; j < 4; j++)
                    {
                        if (j == safeZoneIndex) continue;
                        float centerY = bottomY + segmentHeight * j + segmentHeight / 2f;

                        // 左側のハンマーから発射
                        GameObject leftH = activeHammers.Find(h => h.isLeft && Mathf.Abs(h.centerY - centerY) < 0.1f).obj;
                        var ghL = leftH != null ? leftH.GetComponent<GiantHammerS3>() : null;
                        Vector3 firePosL = (ghL != null && ghL.FirePoint != null) ? ghL.FirePoint.position : new Vector3(0f, centerY, 0f);
                        fireTasks.Add(S3_FirePinchBullets(firePosL, token));

                        // 右側のハンマーからも発射
                        GameObject rightH = activeHammers.Find(h => !h.isLeft && Mathf.Abs(h.centerY - centerY) < 0.1f).obj;
                        var ghR = rightH != null ? rightH.GetComponent<GiantHammerS3>() : null;
                        Vector3 firePosR = (ghR != null && ghR.FirePoint != null) ? ghR.FirePoint.position : new Vector3(0f, centerY, 0f);
                        fireTasks.Add(S3_FirePinchBullets(firePosR, token));
                    }
                }

                await UniTask.WhenAll(fireTasks);

                await UniTask.Delay(500, cancellationToken: token);
                elapsed += 1.5f;

                float pullDuration = 1.0f;
                t = 0f;
                while (t < pullDuration)
                {
                    t += Time.deltaTime;
                    float progress = Mathf.Clamp01(t / pullDuration);
                    foreach (var h in activeHammers)
                    {
                        float startX = rushXDict[h.obj]; // 衝突位置から引き返し開始
                        float endX = hiddenXDict[h.obj];
                        h.obj.transform.position = new Vector3(Mathf.Lerp(startX, endX, progress), h.centerY, 0);
                    }
                    await UniTask.Yield(PlayerLoopTiming.Update, token);
                }
                elapsed += pullDuration;
            }
            finally
            {
                foreach (var h in activeHammers)
                {
                    if (h.obj != null && h.obj.activeSelf)
                    {
                        h.obj.transform.localScale = s3HammerPrefab.transform.localScale;
                        h.obj.transform.rotation = Quaternion.identity;
                        ObjectPoolManager.Instance.Release(h.obj);
                    }
                }
            }
        }
    }

    private async UniTask S3_FirePinchBullets(Vector3 firePos, System.Threading.CancellationToken token)
    {
        int waveCount = 3;
        int baseBulletAmount = 8;
        int extraBulletAmount = 8;
        switch (DifficultyManager.Instance.CurrentDifficulty)
        {
            case DifficultyManager.DifficultyLevel.Easy:
                baseBulletAmount = 4;
                extraBulletAmount = 0;
                break;
            case DifficultyManager.DifficultyLevel.Normal:
                baseBulletAmount = 6;
                extraBulletAmount = 4;
                break;
            case DifficultyManager.DifficultyLevel.Hard:
                baseBulletAmount = 8;
                extraBulletAmount = 8;
                break;
        }
        for (int i = 0; i < waveCount; i++)
        {
            AudioManager.Instance.PlaySE(hammerBulletSE);
            if (bulletPrefab != null)
            {
                BulletPattern.FireCircle(bulletPrefab, firePos, baseBulletAmount * i + extraBulletAmount, 5f, status.AdjustedAttackPower, (obj) =>
                {
                    var b = obj.GetComponent<BulletBase>();
                    if (b != null)
                    {
                        b.useReflection = false;
                        b.usePenetration = false;
                        b.ApplyPhysicsSetting();
                    }
                });
            }

            await UniTask.Delay(300, cancellationToken: token);
        }
    }

    private async UniTask S3_TopRoamLoop(float duration, CancellationToken token)
    {
        float timer = 0f;
        float topY = maxScreenY - 1.5f;

        while (timer < duration && !token.IsCancellationRequested)
        {
            float targetX = Random.Range(minScreenX + 1.5f, maxScreenX - 1.5f);
            Vector3 startPos = transform.position;
            Vector3 dest = new Vector3(targetX, topY, 0);
            float moveDur = Random.Range(2.0f, 4.0f);
            float moveElapsed = 0f;

            while (moveElapsed < moveDur && timer < duration && !token.IsCancellationRequested)
            {
                float t = moveElapsed / moveDur;
                rb.MovePosition(Vector3.Lerp(startPos, dest, Mathf.SmoothStep(0f, 1f, t)));
                moveElapsed += Time.fixedDeltaTime;
                timer += Time.fixedDeltaTime;
                await UniTask.Yield(PlayerLoopTiming.FixedUpdate, token);
            }
        }
    }

    private void FireExpandingOrbitBullets(int count)
    {
        float currentAngle = Random.Range(0f, 360f);
        Vector3 startCenter = transform.position;
        float rotateSpeed = Random.Range(0, 2) == 0 ? 360f * 0.125f : -360f * 0.125f;
        for (int i = 0; i < count; i++)
        {
            GameObject bullet = ObjectPoolManager.Instance.GetObject(bulletPrefab, transform.position, Quaternion.identity);

            OrbitMover mover = bullet.GetComponent<OrbitMover>();
            if (mover == null) mover = bullet.AddComponent<OrbitMover>();

            var bb = bullet.GetComponent<BulletBase>();
            if (bb != null)
            {
                bb.Initialize(Vector2.zero, 0f, 10);
                bb.useGravity = false;
                bb.usePenetration = false;
                bb.ApplyPhysicsSetting();
            }

            float angle = currentAngle + (360f / count) * i;
            mover.Initialize(startCenter, angle, 0.5f, 5f, rotateSpeed);
        }
    }

    private void SpawnDebris(Vector3 pos)
    {
        BulletPattern.FireCircle(bulletPrefab, pos, 8, 5f, status.AdjustedAttackPower, (obj) =>
        {
            var b = obj.GetComponent<BulletBase>();
            if (b != null)
            {
                b.useGravity = true;
                b.useReflection = true;
                b.ApplyPhysicsSetting();
                var rb = b.GetComponent<Rigidbody2D>();
                if (rb != null)
                {
                    rb.AddForce(Random.insideUnitCircle * 5f, ForceMode2D.Impulse);
                }
            }
        });
    }
}
