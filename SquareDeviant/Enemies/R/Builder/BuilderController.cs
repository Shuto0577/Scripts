using UnityEngine;
using Cysharp.Threading.Tasks;
using System.Collections.Generic;
using System.Threading;
using System;
using Random = UnityEngine.Random;

public class BuilderController : EnemyBaseController
{
    [Header("N1 : 設定")]
    [SerializeField] private List<GameObject> n1BarrierPrefabs;
    [SerializeField] private BaseBarrierPatternSO n1GridPattern;
    [SerializeField] private BarrierSettings n1BarrierSettings;
    [SerializeField] private GameObject n1BuzzsawPrefab;
    [SerializeField] private GameObject n1SparkBulletPrefab;
    [SerializeField] private float n1WarningDuration = 1.0f;
    [SerializeField] private float n1BuzzsawSpeed = 10f;
    [SerializeField] private float n1SparkInterval = 0.3f;
    [SerializeField] private int n1SparkCount = 3;
    [SerializeField] private float n1SparkSpreadPower = 2f;
    [SerializeField] private float n1SparkSpreadAngle = 60f;
    [SerializeField] private float n1SparkSpeed = 6f;
    [SerializeField] private int n1SparkDamage = 5;

    [Header("N2 : 設定")]
    [SerializeField] private List<GameObject> n2BarrierPrefabs;
    [SerializeField] private List<GameObject> n2BuilderSetBarrierPrefabs;
    [SerializeField] private BaseBarrierPatternSO n2RadiusCirclePattern;
    [SerializeField] private BaseBarrierPatternSO builderSetPattern;
    [SerializeField] private BarrierSettings n2RadiusCircleBarrierSettings;
    [SerializeField] private BarrierSettings builderSetBarrierSettings;
    [SerializeField] private float n2MoveDuration = 0.5f;
    [SerializeField] private float n2StopChance = 0.3f;

    [Header("N3 : 設定")]
    [SerializeField] private GameObject childPrefab;
    [SerializeField] private float n3SpawnInterval = 2.5f;
    [SerializeField] private AudioClip startSE;
    [SerializeField] private AudioClip casterSE;

    [Header("N4 : 設定")]
    [SerializeField] private BaseBarrierPatternSO n4ChaosPattern;
    [SerializeField] private BarrierSettings n4BarrierSettings;
    [SerializeField] private GameObject drillObject;
    [SerializeField] private WeaponHitbox drillHitbox;
    [SerializeField] private float n4TrackSpeed = 3.5f;
    [SerializeField] private AudioClip drillSE;

    [Header("N5 : 設定")]
    [SerializeField] private BaseBarrierPatternSO n5LineMovePattern;
    [SerializeField] private BarrierSettings n5BarrierSettings;
    [SerializeField] private GameObject plankPrefab;
    [SerializeField] private float n5PlankSpawnInterval = 0.6f;
    [SerializeField] private AudioClip fallPlankSE;

    [Header("バリア（共通）")]
    [SerializeField] private List<GameObject> barrierPrefabs;
    [SerializeField] private List<GameObject> specialBarrierPrefabs;
    [SerializeField] private BaseBarrierPatternSO nonePattern;
    [SerializeField] private BarrierSettings noneSettings;

    [Header("S1 : 巨大鉄球設定")]
    [SerializeField] private GameObject ironBallPrefab;
    [SerializeField] private BaseBarrierPatternSO s1BuilderRadiusBarrierPattern;
    [SerializeField] private List<GameObject> s1CannotBreakBarrierPrefabs;
    [SerializeField] private BaseBarrierPatternSO s1RandomBarrierPattern;
    [SerializeField] private BarrierSettings s1BarrierSettings;
    [SerializeField] private BarrierSettings randomBarrierSettings;
    [SerializeField] private float s1WarningDuration = 1.2f;
    [SerializeField] private float s1BarrierWaitBeforeSwing = 1.5f;
    [SerializeField] private AudioClip warningSE;
    [SerializeField] private AudioClip ballSwingSE;

    [Header("S2 : 鉄パイプ設定")]
    [SerializeField] private GameObject ironPipePrefab;
    [SerializeField] private Vector2 s2GapWidthRange = new Vector2(2f, 4f);
    [SerializeField] private float s2PipeInterval = 2.5f;
    [SerializeField] private float s2SafeDistance = 3.0f;
    [SerializeField] private float s2TimeAddedPerDist = 0.25f;
    [SerializeField] private float s2MaxAddedTime = 2.0f;
    [SerializeField] private AudioClip s2StartSE;
    [SerializeField] private AudioClip pipeRollingSE;
    [SerializeField] private float s2CameraShakeDuration = 0.6f;
    [SerializeField] private float s2CameraShakeStrength = 0.5f;

    [Header("S3 : 巨大丸ノコ設定")]
    [SerializeField] private BaseBarrierPatternSO s3RadiusSquarePattern;
    [SerializeField] private List<GameObject> s3HighHPBarrierPrefabs;
    [SerializeField] private BarrierSettings s3BarrierSettings;
    [SerializeField] private GameObject buzzsawPrefab;
    [SerializeField] private GameObject sparkBulletPrefab;
    [SerializeField] private float s3BuzzsawSpeed = 12f;
    [SerializeField] private float s3FireInterval = 0.15f;
    [SerializeField] private int s3SparkCount = 3;
    [SerializeField] private float s3SparkSpreadPower = 2f;
    [SerializeField] private float s3SparkSpreadAngle = 60f;
    [SerializeField] private float s3SparkSpeed = 6f;
    [SerializeField] private int s3SparkDamage = 5;


    private Transform _player;
    private List<BuilderPlank> _activePlanks = new List<BuilderPlank>();

    // 建設音（ループ＋フェードアウト）を鳴らすための専用スピーカー
    private AudioSource _builderAudioSource;

    protected override void Awake()
    {
        base.Awake();
        _builderAudioSource = gameObject.AddComponent<AudioSource>();
        _builderAudioSource.playOnAwake = false;
        _builderAudioSource.loop = true;
        _builderAudioSource.spatialBlend = 0f;
    }

    protected override void Start()
    {
        normalPatternMax = 5;
        specialPatternMax = 3;

        base.Start();

        var playerObj = GameObject.FindGameObjectWithTag("Player");
        if (playerObj != null) _player = playerObj.transform;

        SetDrillHitboxActive(false, 0);
    }


    protected override Vector3 GetNormalAttackStartPosition(int pattern)
    {
        return Camera.main.ViewportToWorldPoint(new Vector3(0.5f, 0.75f, Camera.main.nearClipPlane));
    }

    protected override Vector3 GetSpecialAttackStartPosition(int pattern)
    {
        return Camera.main.ViewportToWorldPoint(new Vector3(0.5f, 0.75f, Camera.main.nearClipPlane));
    }

    protected override async UniTask ExecuteNormalAttack(int pattern)
    {
        try
        {
            switch (pattern)
            {
                case 0: await N1_MiniBuzzsaw(); break;
                case 1: await N2_BarrierRoaming(); break;
                case 2: await N3_SpawnChildren(); break;
                case 3: await N4_DrillChase(); break;
                case 4: await N5_PlankFall(); break;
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
                case 0: await S1_IronBall(); break;
                case 1: await S2_IronPipe(); break;
                case 2: await S3_Buzzsaw(); break;
                default: await S1_IronBall(); break;
            }
        }
        catch (OperationCanceledException) { }
    }

    protected override IBarrierPattern GetBarrierPattern(int pattern, bool isSpecial)
    {
        switch (pattern, isSpecial)
        {
            case (0, false): return n1GridPattern;
            case (1, false): return n2RadiusCirclePattern;
            case (3, false): return n4ChaosPattern;
            case (4, false): return n5LineMovePattern;
            case (0, true): return s1BuilderRadiusBarrierPattern;
            case (2, true): return s3RadiusSquarePattern;
            default: return nonePattern;
        }
    }

    protected override List<GameObject> GetBarrierPrefabs(int pattern, bool isSpecial)
    {
        switch (pattern, isSpecial)
        {
            case (1, false): return n2BarrierPrefabs;
            case (3, false): return specialBarrierPrefabs;
            case (0, true): return s1CannotBreakBarrierPrefabs;
            case (2, true): return s3HighHPBarrierPrefabs;
            default: return barrierPrefabs;
        }
    }

    protected override Vector3 GetBarrierSpawnPosition(int pattern, bool isSpecial)
    {
        if (pattern == 3 && !isSpecial) return new Vector3(0, 0, 0);
        return transform.position;
    }

    protected override Quaternion GetBarrierSpawnRotation(int pattern, bool isSpecial)
    {
        return Quaternion.identity;
    }

    protected override BarrierSettings GetBarrierSettings(int pattern, bool isSpecial)
    {
        switch (pattern, isSpecial)
        {
            case (0, false): return n1BarrierSettings;
            case (1, false): return n2RadiusCircleBarrierSettings;
            case (3, false): return n4BarrierSettings;
            case (4, false): return n5BarrierSettings;
            case (0, true): return s1BarrierSettings;
            case (2, true): return s3BarrierSettings;
            default: return noneSettings;
        }
    }

    private async UniTask N1_MiniBuzzsaw()
    {
        var token = this.GetCancellationTokenOnDestroy();
        float totalDuration = normalPhaseDuration / 2f;
        float timer = 0f;

        var standPos = new List<Vector3>();
        standPos.Add(Camera.main.ViewportToWorldPoint(new Vector3(0.5f, 0.8f, Camera.main.nearClipPlane)));
        standPos.Add(Camera.main.ViewportToWorldPoint(new Vector3(0.5f, 0.2f, Camera.main.nearClipPlane)));
        standPos.Add(Camera.main.ViewportToWorldPoint(new Vector3(0.3f, 0.5f, Camera.main.nearClipPlane)));
        standPos.Add(Camera.main.ViewportToWorldPoint(new Vector3(0.7f, 0.5f, Camera.main.nearClipPlane)));

        switch (DifficultyManager.Instance.CurrentDifficulty)
        {
            case DifficultyManager.DifficultyLevel.Easy:
                n1SparkInterval = 0.3f;
                n1SparkCount = 1;
                break;
            case DifficultyManager.DifficultyLevel.Normal:
                n1SparkInterval = 0.3f;
                n1SparkCount = 2;
                break;
            case DifficultyManager.DifficultyLevel.Hard:
                n1SparkInterval = 0.1f;
                n1SparkCount = 1;
                break;
        }

        while (timer < totalDuration && !token.IsCancellationRequested)
        {
            Vector3 targetPos = standPos[Random.Range(0, standPos.Count)];
            Vector3 startPos = transform.position;
            float moveDuration = 1.0f;
            float moveElapsed = 0f;
            
            while (moveElapsed < moveDuration && !token.IsCancellationRequested)
            {
                float t = moveElapsed / moveDuration;
                rb.MovePosition(Vector3.Lerp(startPos, targetPos, Mathf.SmoothStep(0, 1, t)));
                moveElapsed += Time.fixedDeltaTime;
                await UniTask.Yield(PlayerLoopTiming.FixedUpdate, token);
            }
            rb.MovePosition(targetPos);
            
            await UniTask.Delay(System.TimeSpan.FromSeconds(0.2f), cancellationToken: token);
            if (token.IsCancellationRequested) break;
            timer += 1.2f;

            // 警告線表示フェーズ
            bool isVerticalSplit = Random.value < 0.5f;
            int splitCount = Random.Range(2, 6); // 2~5分割
            int lineCount = splitCount - 1;

            List<GameObject> warningObjs = new List<GameObject>();
            List<Vector2> startPoints = new List<Vector2>();
            List<Vector2> endPoints = new List<Vector2>();

            if (warningSE != null) AudioManager.Instance.PlaySE(warningSE);

            float length = isVerticalSplit ? maxScreenX - minScreenX : maxScreenY - minScreenY;
            float step = length / splitCount;
            float baseValue = isVerticalSplit ? minScreenX : minScreenY;

            for (int i = 1; i <= lineCount; i++)
            {
                float posVal = baseValue + step * i;
                
                Vector2 p1 = isVerticalSplit ? new Vector2(posVal, minScreenY) : new Vector2(minScreenX, posVal);
                Vector2 p2 = isVerticalSplit ? new Vector2(posVal, maxScreenY) : new Vector2(maxScreenX, posVal);

                startPoints.Add(p1);
                endPoints.Add(p2);

                GameObject warningObj = new GameObject("N1_WarningLine");
                var warningLr = warningObj.AddComponent<LineRenderer>();
                warningLr.startWidth = 0.5f;
                warningLr.endWidth = 0.5f;
                warningLr.material = new Material(Shader.Find("Sprites/Default"));
                warningLr.positionCount = 2;
                warningLr.SetPosition(0, p1);
                warningLr.SetPosition(1, p2);
                warningLr.startColor = new Color(1f, 0f, 0f, 0.5f);
                warningLr.endColor = new Color(1f, 0f, 0f, 0.5f);
                warningLr.sortingOrder = -5;
                
                warningObjs.Add(warningObj);
                FadeWarning(warningLr, n1WarningDuration, token).Forget();
            }

            await UniTask.Delay(System.TimeSpan.FromSeconds(n1WarningDuration), cancellationToken: token);
            timer += n1WarningDuration;
            
            foreach (var obj in warningObjs)
            {
                if (obj != null) Destroy(obj);
            }
            
            if (token.IsCancellationRequested) break;

            // 丸鋸攻撃フェーズ
            if (n1BuzzsawPrefab != null)
            {
                bool startFromRightOrTop = Random.value < 0.5f;
                List<UniTask> sawTasks = new List<UniTask>();

                for (int i = 0; i < lineCount; i++)
                {
                    bool fromRightOrTop = startFromRightOrTop;
                    if (i % 2 != 0) fromRightOrTop = !startFromRightOrTop;

                    Vector2 sp = fromRightOrTop ? endPoints[i] : startPoints[i];
                    Vector2 ep = fromRightOrTop ? startPoints[i] : endPoints[i];

                    GameObject sawObj = ObjectPoolManager.Instance.GetObject(n1BuzzsawPrefab, sp, Quaternion.identity);
                    if (sawObj != null)
                    {
                        var buzzsaw = sawObj.GetComponent<BuilderN1Buzzsaw>();
                        if (buzzsaw != null)
                        {
                            bool isClockwise = Random.value < 0.5f;
                            sawTasks.Add(buzzsaw.RunBuzzsawStraight(
                                sp, ep, 0.5f, n1BuzzsawSpeed, isClockwise, n1SparkBulletPrefab,
                                n1SparkInterval, n1SparkCount, n1SparkSpreadPower, n1SparkSpreadAngle,
                                n1SparkSpeed, n1SparkDamage, token
                            ));
                        }
                    }
                }
                
                if (sawTasks.Count > 0)
                {
                    await UniTask.WhenAll(sawTasks);
                }
                timer += (isVerticalSplit ? maxScreenY - minScreenY : maxScreenX - minScreenX) / n1BuzzsawSpeed + 1.0f;
            }
        }
    }


    private async UniTask N2_BarrierRoaming()
    {
        var token = this.GetCancellationTokenOnDestroy();


        float phaseTimer = 0f;
        float totalDuration = normalPhaseDuration / 2f;
        float moveDuration = n2MoveDuration;

        switch (DifficultyManager.Instance.CurrentDifficulty)
        {
            case DifficultyManager.DifficultyLevel.Easy:
                moveDuration = n2MoveDuration * 5f;
                break;
            case DifficultyManager.DifficultyLevel.Normal:
                moveDuration = n2MoveDuration * 2f;
                break;
            case DifficultyManager.DifficultyLevel.Hard:
                moveDuration = n2MoveDuration * 1f;
                break;
        }

        while (phaseTimer < totalDuration && !token.IsCancellationRequested)
        {
            Vector3 startPos = transform.position;
            Vector3 dest = GetRandomScreenPos();
            float moveElapsed = 0f;

            while (moveElapsed < moveDuration && !token.IsCancellationRequested)
            {
                float t = moveElapsed / moveDuration;
                rb.MovePosition(Vector3.Lerp(startPos, dest, t));

                moveElapsed += Time.fixedDeltaTime;
                phaseTimer += Time.fixedDeltaTime;

                if (phaseTimer >= totalDuration) break;

                await UniTask.Yield(PlayerLoopTiming.FixedUpdate, cancellationToken: token);
            }

            // ズレ防止のために最終位置を目的地にピッタリ合わせる
            rb.MovePosition(dest);

            if (Random.value < n2StopChance && barrierManager != null && builderSetPattern != null)
            {
                await EffectManager.Instance.PlayBarrierWarningForPattern(
                    barrierWarningDuration / 2f, builderSetPattern,
                    transform.position, Quaternion.Euler(0f, 0f, 90f),
                    builderSetBarrierSettings, n2BuilderSetBarrierPrefabs, token);

                barrierManager.SpawnPattern(transform.position, Quaternion.Euler(0f, 0f, 90f), builderSetPattern, builderSetBarrierSettings, n2BuilderSetBarrierPrefabs, false);

                await UniTask.Delay(400, cancellationToken: token);
                phaseTimer += 0.4f;
            }
        }
    }

    private async UniTask N3_SpawnChildren()
    {
        var token = this.GetCancellationTokenOnDestroy();
        float totalDuration = normalPhaseDuration / 2f;

        var moveTask = N3_BuilderMoveLoop(totalDuration, token);
        var spawnTask = N3_SpawnLoop(totalDuration, token);

        await UniTask.WhenAll(moveTask, spawnTask);
    }

    private async UniTask N3_BuilderMoveLoop(float duration, CancellationToken token)
    {
        float timer = 0f;
        while (timer < duration && !token.IsCancellationRequested)
        {
            float elapsed = 0f;
            float moveInterval = 2.0f;
            Vector3 startPos = transform.position;
            Vector3 targetPos = GetRandomScreenPos();

            while (elapsed < moveInterval && !token.IsCancellationRequested)
            {
                float t = elapsed / moveInterval;
                rb.MovePosition(Vector3.Lerp(startPos, targetPos, t));
                elapsed += Time.fixedDeltaTime;
                timer += Time.fixedDeltaTime;

                if (timer >= duration) break;

                await UniTask.Yield(PlayerLoopTiming.FixedUpdate, cancellationToken: token);
            }
            rb.MovePosition(targetPos);
        }
    }

    private async UniTask N3_SpawnLoop(float duration, CancellationToken token)
    {
        if (startSE != null)
        {
            AudioManager.Instance.PlaySE(startSE);
        }
        if (casterSE != null)
            BuilderChildController.StartCasterSE(casterSE);

        float timer = 0f;
        float spawnInterval = n3SpawnInterval;

        switch (DifficultyManager.Instance.CurrentDifficulty)
        {
            case DifficultyManager.DifficultyLevel.Easy:
                spawnInterval = n3SpawnInterval * 2f;
                break;
            case DifficultyManager.DifficultyLevel.Normal:
                spawnInterval = n3SpawnInterval * 1.5f;
                break;
            case DifficultyManager.DifficultyLevel.Hard:
                spawnInterval = n3SpawnInterval * 1f;
                break;
        }
        try
        {
            while (timer < duration && !token.IsCancellationRequested)
            {
                SpawnChildFromEdge();

                await UniTask.Delay(System.TimeSpan.FromSeconds(spawnInterval), cancellationToken: token);
                timer += spawnInterval;
            }
        }
        finally
        {
            BuilderChildController.StopCasterSE();
        }
    }

    private void SpawnChildFromEdge()
    {
        if (childPrefab == null) return;

        // 4辺のどこから出るか
        int edge = Random.Range(0, 4);
        Vector3 spawnPos;
        Vector2 baseDir;
        float margin = 1f;

        switch (edge)
        {
            case 0:
                spawnPos = new Vector3(Random.Range(minScreenX, maxScreenX), minScreenY - margin, 0);
                baseDir = Vector2.up;
                break;
            case 1:
                spawnPos = new Vector3(Random.Range(minScreenX, maxScreenX), maxScreenY + margin, 0);
                baseDir = Vector2.down;
                break;
            case 2:
                spawnPos = new Vector3(minScreenX - margin, Random.Range(minScreenY, maxScreenY), 0);
                baseDir = Vector2.right;
                break;
            default:
                spawnPos = new Vector3(maxScreenX + margin, Random.Range(minScreenY, maxScreenY), 0);
                baseDir = Vector2.left;
                break;
        }

        // 垂直方向から ±30° で方向をランダムに傾ける
        float angleOffset = Random.Range(-30f, 30f);
        Quaternion rot = Quaternion.AngleAxis(angleOffset, Vector3.forward);
        Vector2 moveDir = (rot * baseDir).normalized;

        GameObject obj = ObjectPoolManager.Instance.GetObject(childPrefab, spawnPos, Quaternion.identity);
        if (obj == null) return;

        var child = obj.GetComponent<BuilderChildController>();
        if (child != null)
        {
            child.moveDirection = moveDir;
            child.StartBehavior();
        }
    }


    private async UniTask N4_DrillChase()
    {
        float respawnPerPhase = 4f;

        switch (DifficultyManager.Instance.CurrentDifficulty)
        {
            case DifficultyManager.DifficultyLevel.Easy:
                break;
            case DifficultyManager.DifficultyLevel.Normal:
                break;
            case DifficultyManager.DifficultyLevel.Hard:
                respawnPerPhase = 8f;
                break;
        }

        float speed = n4TrackSpeed;
        switch (DifficultyManager.Instance.CurrentDifficulty)
        {
            case DifficultyManager.DifficultyLevel.Easy:
                speed = n4TrackSpeed * 0.75f;
                break;
            case DifficultyManager.DifficultyLevel.Normal:
                break;
            case DifficultyManager.DifficultyLevel.Hard:
                speed = n4TrackSpeed * 1.25f;
                break;
        }

        var token = this.GetCancellationTokenOnDestroy();
        try
        {
            float respawnInterval = normalPhaseDuration / respawnPerPhase;
            float n4BarrierRespawnTimer = 0f;

            float elapsed = 0f;
            float dt = Time.fixedDeltaTime;

            if (drillSE != null && _builderAudioSource != null)
            {
                _builderAudioSource.clip = drillSE;
                _builderAudioSource.volume = 1f;
                _builderAudioSource.Play();
            }

            SetDrillHitboxActive(true, status.AdjustedAttackPower * 2);
            while (elapsed < normalPhaseDuration / 2f && !token.IsCancellationRequested)
            {
                elapsed += dt;

                n4BarrierRespawnTimer += Time.deltaTime;
                if (n4BarrierRespawnTimer > respawnInterval && DifficultyManager.Instance.CurrentDifficulty != DifficultyManager.DifficultyLevel.Easy)
                {
                    RespawnN4Barrier().Forget();
                    n4BarrierRespawnTimer = 0f;
                }

                if (_player != null)
                {
                    Vector3 dir = (_player.position - transform.position).normalized;
                    rb.linearVelocity = (Vector2)dir * speed;

                    if (drillObject != null)
                    {
                        float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
                        drillObject.transform.rotation = Quaternion.Euler(0, 0, angle + 90f);
                    }
                    if (elapsed % 0.2f < dt)
                    {
                        if (drillHitbox != null)
                        {
                            var hb = drillHitbox.GetComponent<WeaponHitbox>();
                            if (hb != null) hb.ResetHit();
                        }
                    }
                }
                await UniTask.Yield(PlayerLoopTiming.FixedUpdate, token);
            }

            if (drillSE != null && _builderAudioSource != null)
            {
                _builderAudioSource.Stop();
            }

            rb.linearVelocity = Vector2.zero;
            SetDrillHitboxActive(false, 0);
        }
        finally
        {
            if (_builderAudioSource != null && _builderAudioSource.isPlaying)
            {
                _builderAudioSource.Stop();
            }
            SetDrillHitboxActive(false, 0);
        }
    }

    private void SetDrillHitboxActive(bool active, int damage)
    {
        if (drillObject != null) drillObject.SetActive(active);
        if (drillHitbox != null)
        {
            drillHitbox.gameObject.SetActive(active);
            if (active)
            {
                var h = drillHitbox.GetComponent<WeaponHitbox>();
                if (h != null)
                {
                    h.Initialize(this, damage);
                }
            }
        }
    }

    private async UniTaskVoid RespawnN4Barrier()
    {
        var token = this.GetCancellationTokenOnDestroy();
        float warningTime = 1f;

        Vector3 centerPos = new Vector3(0, 0, 0);
        if (barrierManager != null && n4ChaosPattern != null)
        {
            await EffectManager.Instance.PlayBarrierWarningForPattern(
                        warningTime, n4ChaosPattern,
                        centerPos, Quaternion.identity,
                        n4BarrierSettings, specialBarrierPrefabs, token);

            barrierManager.SpawnPattern(centerPos, Quaternion.identity,
                n4ChaosPattern, n4BarrierSettings, specialBarrierPrefabs);
        }
    }


    private async UniTask N5_PlankFall()
    {
        var token = this.GetCancellationTokenOnDestroy();
        float duration = normalPhaseDuration / 2f;

        _activePlanks.Clear();

        await N5_SpawnPlanksLoop(duration, token);
    }

    private async UniTask N5_SpawnPlanksLoop(float duration, CancellationToken token)
    {
        float timer = 0f;
        Camera cam = Camera.main;
        float topY = cam != null
            ? cam.ScreenToWorldPoint(new Vector3(0, Screen.height, cam.nearClipPlane)).y + 1f
            : maxScreenY + 1f;

        float spawnInterval = n5PlankSpawnInterval;
        switch (DifficultyManager.Instance.CurrentDifficulty)
        {
            case DifficultyManager.DifficultyLevel.Easy:
                spawnInterval = n5PlankSpawnInterval * 1.5f;
                break;
            case DifficultyManager.DifficultyLevel.Normal:
                break;
            case DifficultyManager.DifficultyLevel.Hard:
                spawnInterval = n5PlankSpawnInterval * 0.75f;
                break;
        }

        while (timer < duration && !token.IsCancellationRequested)
        {
            float spawnX = Random.Range(minScreenX + 1f, maxScreenX - 1f);
            Vector3 spawnPos = new Vector3(spawnX, topY, 0);

            GameObject obj = ObjectPoolManager.Instance.GetObject(plankPrefab, spawnPos, Quaternion.identity);
            if (obj != null)
            {
                var plank = obj.GetComponent<BuilderPlank>();
                if (plank != null) _activePlanks.Add(plank);
            }

            AudioManager.Instance.PlaySE(fallPlankSE);
            await UniTask.Delay(System.TimeSpan.FromSeconds(spawnInterval), cancellationToken: token);
            timer += spawnInterval;
        }
    }


    private async UniTask S1_IronBall()
    {
        var token = this.GetCancellationTokenOnDestroy();
        float totalDuration = specialPhaseDuration;
        bool fromLeft = Random.value < 0.5f;

        var moveTask = S1_BuilderTopRoamLoop(totalDuration, token);
        var swingTask = S1_SwingLoop(totalDuration, fromLeft, token);

        await UniTask.WhenAll(moveTask, swingTask);
    }

    private async UniTask S1_BuilderTopRoamLoop(float duration, CancellationToken token)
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

    private async UniTask S1_SwingLoop(float duration, bool fromLeft, CancellationToken token)
    {
        float timer = 0f;
        int swingCount = 0;

        GameObject warningObj = new GameObject("IronBallWarning");
        var warningLr = warningObj.AddComponent<LineRenderer>();

        warningLr.startWidth = 3.6f;
        warningLr.endWidth = 3.6f;
        warningLr.material = new Material(Shader.Find("Sprites/Default"));
        warningObj.SetActive(false);

        int generateBarrierRoundTrip = 2;
        switch (DifficultyManager.Instance.CurrentDifficulty)
        {
            case DifficultyManager.DifficultyLevel.Easy:
                generateBarrierRoundTrip = 4;
                break;
            case DifficultyManager.DifficultyLevel.Normal:
                generateBarrierRoundTrip = 3;
                break;
            case DifficultyManager.DifficultyLevel.Hard:
                generateBarrierRoundTrip = 2;
                break;
        }

        try
        {
            AudioManager.Instance.PlaySE(warningSE);
            while (timer < duration && !token.IsCancellationRequested)
            {
                if (swingCount % generateBarrierRoundTrip == 0 && barrierManager != null && s1RandomBarrierPattern != null)
                {
                    Vector3 barrierPos = new Vector3(
                        Random.Range(minScreenX + 1f, maxScreenX - 1f),
                        Random.Range(minScreenY + 1f, maxScreenY - 3f), 0);

                    await EffectManager.Instance.PlayBarrierWarningForPattern(
                        barrierWarningDuration / 2f, s1RandomBarrierPattern,
                        barrierPos, Quaternion.identity,
                        randomBarrierSettings, specialBarrierPrefabs, token);

                    barrierManager.SpawnPattern(barrierPos, Quaternion.identity,
                        s1RandomBarrierPattern, randomBarrierSettings, specialBarrierPrefabs, false);
                }

                await UniTask.Delay(System.TimeSpan.FromSeconds(s1BarrierWaitBeforeSwing), cancellationToken: token);
                timer += s1BarrierWaitBeforeSwing;
                if (timer >= duration || token.IsCancellationRequested) break;

                float pivotX = (minScreenX + maxScreenX) / 2f;
                float pivotY = maxScreenY + 5f;

                float targetY = _player != null ? _player.position.y : 0f;
                float armLength = pivotY - targetY;
                if (armLength < 1f) armLength = 1f;

                float maxAngle = 85f * Mathf.Deg2Rad;
                float startAngle = fromLeft ? -maxAngle : maxAngle;
                float endAngle = fromLeft ? maxAngle : -maxAngle;

                warningObj.SetActive(true);
                warningLr.positionCount = 30;
                warningLr.startColor = new Color(1f, 0f, 0f, 0.5f);
                warningLr.endColor = new Color(1f, 0f, 0f, 0.5f);

                for (int i = 0; i < 30; i++)
                {
                    float t = (float)i / 29f;
                    float ang = Mathf.Lerp(startAngle, endAngle, t);
                    Vector3 pos = new Vector3(pivotX + Mathf.Sin(ang) * armLength, pivotY - Mathf.Cos(ang) * armLength, 0);
                    warningLr.SetPosition(i, pos);
                }

                FadeWarning(warningLr, s1WarningDuration, token).Forget();

                await UniTask.Delay(System.TimeSpan.FromSeconds(s1WarningDuration), cancellationToken: token);
                timer += s1WarningDuration;
                if (timer >= duration || token.IsCancellationRequested) break;

                warningObj.SetActive(false);

                if (ironBallPrefab != null)
                {
                    float spawnX = pivotX + Mathf.Sin(startAngle) * armLength;
                    float spawnY = pivotY - Mathf.Cos(startAngle) * armLength;

                    GameObject ballObj = null;
                    try
                    {
                        ballObj = ObjectPoolManager.Instance.GetObject(
                            ironBallPrefab,
                            new Vector3(spawnX, spawnY, 0),
                            Quaternion.identity);

                        if (ballObj != null)
                        {
                            var ball = ballObj.GetComponent<BuilderIronBall>();
                            if (ball != null)
                            {
                                bool swingDone = false;
                                ball.OnSwingComplete = () => swingDone = true;

                                ball.SwingParams(pivotX, pivotY, armLength, startAngle, endAngle, token).Forget();
                                AudioManager.Instance.PlaySE(ballSwingSE);
                                float swingTimer = 0f;
                                float swingTimeout = 5f;
                                while (!swingDone && swingTimer < swingTimeout && timer < duration && !token.IsCancellationRequested)
                                {
                                    swingTimer += Time.deltaTime;
                                    timer += Time.deltaTime;
                                    await UniTask.Yield(PlayerLoopTiming.Update, token);
                                }
                            }
                        }
                    }
                    finally
                    {
                        if (ballObj != null && ballObj.activeInHierarchy)
                        {
                            ObjectPoolManager.Instance.Release(ballObj);
                        }
                    }
                }

                fromLeft = !fromLeft;
                swingCount++;
            }
        }
        finally
        {
            if (warningObj != null) Destroy(warningObj);
        }
    }

    private async UniTaskVoid FadeWarning(LineRenderer lr, float duration, CancellationToken token)
    {
        float elapsed = 0f;
        while (elapsed < duration && !token.IsCancellationRequested)
        {
            elapsed += Time.deltaTime;
            float alpha = Mathf.Lerp(0.8f, 0f, elapsed / duration);
            lr.startColor = new Color(1f, 0f, 0f, alpha);
            lr.endColor = new Color(1f, 0f, 0f, alpha);
            await UniTask.Yield(PlayerLoopTiming.Update, token);
        }
    }

    private async UniTask S2_IronPipe()
    {
        var token = this.GetCancellationTokenOnDestroy();

        if (s2StartSE != null)
            AudioManager.Instance.PlaySE(s2StartSE);
        CameraShake.Instance.Shake(s2CameraShakeDuration, s2CameraShakeStrength);

        Vector3 waitPos = new Vector3(0f, maxScreenY - 1.5f, 0);
        Vector3 startPos = transform.position;
        float moveElapsed = 0f;
        float moveDur = 0.8f;
        while (moveElapsed < moveDur && !token.IsCancellationRequested)
        {
            rb.MovePosition(Vector3.Lerp(startPos, waitPos, moveElapsed / moveDur));
            moveElapsed += Time.fixedDeltaTime;
            await UniTask.Yield(PlayerLoopTiming.FixedUpdate, token);
        }
        rb.MovePosition(waitPos);

        float timer = 0f;
        float totalDuration = specialPhaseDuration;
        float topY = maxScreenY + 1f;

        float realMinX = Camera.main.ViewportToWorldPoint(new Vector3(0, 0, Camera.main.nearClipPlane)).x - 1.0f;
        float realMaxX = Camera.main.ViewportToWorldPoint(new Vector3(1, 0, Camera.main.nearClipPlane)).x + 1.0f;

        List<float> prevGapCenters = new List<float>();

        try
        {
            if (pipeRollingSE != null && _builderAudioSource != null)
            {
                _builderAudioSource.clip = pipeRollingSE;
                _builderAudioSource.volume = 1f;
                _builderAudioSource.Play();
            }
            while (timer < totalDuration && !token.IsCancellationRequested)
            {
                if (ironPipePrefab != null)
                {
                    int gapCount = Random.Range(1, 3);
                    List<float> currentGapCenters = new List<float>();
                    List<Vector2> rawGaps = new List<Vector2>();

                    if (gapCount == 1)
                    {
                        currentGapCenters.Add(Random.Range(minScreenX, maxScreenX));
                    }
                    else
                    {
                        float midX = (minScreenX + maxScreenX) / 2f;
                        currentGapCenters.Add(Random.Range(minScreenX, midX));
                        currentGapCenters.Add(Random.Range(midX, maxScreenX));
                    }

                    foreach (float center in currentGapCenters)
                    {
                        float margin = Random.Range(s2GapWidthRange.x, s2GapWidthRange.y);
                        rawGaps.Add(new Vector2(center - margin, center + margin));
                    }

                    rawGaps.Sort((a, b) => a.x.CompareTo(b.x));

                    List<Vector2> mergedGaps = new List<Vector2>();
                    foreach (var gap in rawGaps)
                    {
                        if (mergedGaps.Count == 0)
                        {
                            mergedGaps.Add(gap);
                        }
                        else
                        {
                            var last = mergedGaps[mergedGaps.Count - 1];
                            if (gap.x <= last.y)
                            {
                                last.y = Mathf.Max(last.y, gap.y);
                                mergedGaps[mergedGaps.Count - 1] = last;
                            }
                            else
                            {
                                mergedGaps.Add(gap);
                            }
                        }
                    }

                    float currentInterval = s2PipeInterval;
                    switch (DifficultyManager.Instance.CurrentDifficulty)
                    {
                        case DifficultyManager.DifficultyLevel.Easy:
                            currentInterval *= 1.5f;
                            break;
                        case DifficultyManager.DifficultyLevel.Normal:
                            currentInterval *= 1.25f;
                            break;
                        case DifficultyManager.DifficultyLevel.Hard:
                            currentInterval *= 1f;
                            break;
                    }

                    if (prevGapCenters.Count > 0 && gapCount == 1)
                    {
                        float shortestDistance = float.MaxValue;
                        foreach (float prev in prevGapCenters)
                        {
                            foreach (float curr in currentGapCenters)
                            {
                                float dist = Mathf.Abs(curr - prev);
                                if (dist < shortestDistance) shortestDistance = dist;
                            }
                        }

                        if (shortestDistance > s2SafeDistance)
                        {
                            float extraTime = (shortestDistance - s2SafeDistance) * s2TimeAddedPerDist;
                            extraTime = Mathf.Min(extraTime, s2MaxAddedTime);
                            currentInterval += extraTime;
                        }
                    }

                    await UniTask.Delay(System.TimeSpan.FromSeconds(currentInterval), cancellationToken: token);
                    timer += currentInterval;

                    if (timer >= totalDuration || token.IsCancellationRequested) break;

                    float currentPipeStart = realMinX;
                    foreach (var gap in mergedGaps)
                    {
                        SpawnAndFitPipe(currentPipeStart, gap.x, topY);
                        currentPipeStart = gap.y;
                    }
                    SpawnAndFitPipe(currentPipeStart, realMaxX, topY);

                    prevGapCenters = new List<float>(currentGapCenters);
                }
                else
                {
                    await UniTask.Yield(PlayerLoopTiming.Update, token);
                }
            }
        }
        finally
        {
            if (_builderAudioSource != null && _builderAudioSource.isPlaying)
            {
                _builderAudioSource.Stop();
            }
        }
    }

    private void SpawnAndFitPipe(float startX, float endX, float spawnY)
    {
        float width = endX - startX;
        if (width <= 0) return;

        GameObject pipeObj = ObjectPoolManager.Instance.GetObject(
            ironPipePrefab,
            Vector3.zero,
            Quaternion.identity);

        if (pipeObj == null) return;

        pipeObj.transform.localScale = ironPipePrefab.transform.localScale;

        var sr = pipeObj.GetComponentInChildren<SpriteRenderer>();
        if (sr != null && sr.sprite != null)
        {
            float pivotX = sr.sprite.pivot.x / sr.sprite.rect.width;
            float targetX = Mathf.Lerp(startX, endX, pivotX);
            pipeObj.transform.position = new Vector3(targetX, spawnY, 0);

            if (sr.drawMode == SpriteDrawMode.Sliced || sr.drawMode == SpriteDrawMode.Tiled)
            {
                sr.size = new Vector2(width, sr.size.y);

                var col = pipeObj.GetComponent<BoxCollider2D>();
                if (col == null) col = pipeObj.AddComponent<BoxCollider2D>();
                col.isTrigger = true;
                col.size = new Vector2(width, 0.4f);
                col.offset = new Vector2((0.5f - pivotX) * width, col.offset.y);
            }
            else
            {
                float unscaledWidth = sr.sprite.bounds.size.x;
                float scaleX = width / unscaledWidth;

                pipeObj.transform.localScale = new Vector3(scaleX, ironPipePrefab.transform.localScale.y, ironPipePrefab.transform.localScale.z);

                var col = pipeObj.GetComponent<BoxCollider2D>();
                if (col == null) col = pipeObj.AddComponent<BoxCollider2D>();
                col.isTrigger = true;
                col.size = new Vector2(unscaledWidth, 0.4f);
                col.offset = new Vector2((0.5f - pivotX) * unscaledWidth, col.offset.y);
            }
        }
    }

    private async UniTask S3_Buzzsaw()
    {
        var token = this.GetCancellationTokenOnDestroy();

        bool usePairZeroTwo = Random.value < 0.5f;
        int cornerA = usePairZeroTwo ? 0 : 1;
        int cornerB = usePairZeroTwo ? 2 : 3;

        bool isClockwise = Random.value < 0.5f;

        float fireInterval = s3FireInterval;
        switch (DifficultyManager.Instance.CurrentDifficulty)
        {
            case DifficultyManager.DifficultyLevel.Easy:
                fireInterval = s3FireInterval * 3f;
                break;
            case DifficultyManager.DifficultyLevel.Normal:
                fireInterval = s3FireInterval * 2f;
                break;
            case DifficultyManager.DifficultyLevel.Hard:
                fireInterval = s3FireInterval * 1f;
                break;
        }

        if (buzzsawPrefab != null)
        {
            GameObject sawA = ObjectPoolManager.Instance.GetObject(buzzsawPrefab, Vector3.zero, Quaternion.identity);
            GameObject sawB = ObjectPoolManager.Instance.GetObject(buzzsawPrefab, Vector3.zero, Quaternion.identity);

            if (sawA != null && sawB != null)
            {
                var scriptA = sawA.GetComponent<BuilderBuzzsaw>();
                var scriptB = sawB.GetComponent<BuilderBuzzsaw>();

                if (scriptA != null && scriptB != null)
                {
                    var taskA = scriptA.RunBuzzsaw(
                        minScreenX, maxScreenX, minScreenY, maxScreenY,
                        cornerA, isClockwise, specialPhaseDuration,
                        sparkBulletPrefab, s3BuzzsawSpeed, fireInterval,
                        s3SparkCount, s3SparkSpreadPower, s3SparkSpreadAngle, s3SparkSpeed, Mathf.RoundToInt(s3SparkDamage * (DifficultyManager.Instance != null ? DifficultyManager.Instance.GetEnemyDamageMultiplier() : 1f)), token);

                    var taskB = scriptB.RunBuzzsaw(
                        minScreenX, maxScreenX, minScreenY, maxScreenY,
                        cornerB, isClockwise, specialPhaseDuration,
                        sparkBulletPrefab, s3BuzzsawSpeed, fireInterval,
                        s3SparkCount, s3SparkSpreadPower, s3SparkSpreadAngle, s3SparkSpeed, Mathf.RoundToInt(s3SparkDamage * (DifficultyManager.Instance != null ? DifficultyManager.Instance.GetEnemyDamageMultiplier() : 1f)), token);

                    await UniTask.WhenAll(taskA, taskB);
                }
            }
        }
        else
        {
            await UniTask.Delay(System.TimeSpan.FromSeconds(specialPhaseDuration), cancellationToken: token);
        }
    }


    private Vector3 GetRandomScreenPos(float margin = 1.5f)
    {
        return new Vector3(
            Random.Range(minScreenX + margin, maxScreenX - margin),
            Random.Range(minScreenY + margin, maxScreenY - margin),
            0);
    }


}
