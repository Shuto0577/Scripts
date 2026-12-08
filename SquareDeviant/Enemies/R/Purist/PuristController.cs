using UnityEngine;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using Random = UnityEngine.Random;


public class PuristController : EnemyBaseController
{
    [Header("Purist 設定")]
    [SerializeField] private GameObject scatterBulletPrefab;
    [SerializeField] private GameObject lightEffectPrefab;
    [SerializeField] private GameObject oilBulletPrefab;
    [SerializeField] private GameObject lightRingBulletPrefab;
    [SerializeField] private GameObject explosiveLightBulletPrefab;

    [SerializeField] private GameObject mazeBlockPrefab;
    [SerializeField] private GameObject fishBulletPrefab;
    [SerializeField] private GameObject breadBulletPrefab;
    [SerializeField] private GameObject sheepAreaPrefab;
    [SerializeField] private GameObject goatAreaPrefab;
    [SerializeField] private GameObject fireEffectPrefab;

    [Header("バリアパターン設定")]
    [SerializeField] private BaseBarrierPatternSO normalBarrierPattern;
    [SerializeField] private BaseBarrierPatternSO specialBarrierPattern;
    [SerializeField] private BarrierSettings normalBarrierSettings;
    [SerializeField] private BarrierSettings specialBarrierSettings;

    [Header("バリア設定")]
    [SerializeField] private List<GameObject> normalBarriers;
    [SerializeField] private List<GameObject> specialBarriers;

    [Header("攻撃設定")]
    [SerializeField] private int scatterBulletCount = 16;
    [SerializeField] private float scatterBulletSpeed = 6f;
    [SerializeField] private int oilBulletCount = 12;
    [SerializeField] private float oilBulletInterval = 0.2f;
    [SerializeField] private float ringSpeed = 5f;
    [SerializeField] private float dashSpeed = 40f;
    [SerializeField] private int explosiveBulletCount = 12;
    [SerializeField] private float fishBulletSpeed = 4f;

    private float MinX;
    private float MaxX;
    private float MinY;
    private float MaxY;

    private Transform _player;

    private readonly List<GameObject> _fishBullets = new List<GameObject>();

    protected override void Start()
    {
        normalPatternMax = 4;
        specialPatternMax = 3;

        base.Start();

        var playerObj = GameObject.FindGameObjectWithTag("Player");
        if (playerObj != null) _player = playerObj.transform;

        MinX = Camera.main.ScreenToWorldPoint(new Vector3(Screen.width / 3.5f, 0, Camera.main.nearClipPlane)).x;
        MaxX = Camera.main.ScreenToWorldPoint(new Vector3(Screen.width - Screen.width / 3.5f, 0, Camera.main.nearClipPlane)).x;
        MinY = Camera.main.ScreenToWorldPoint(new Vector3(0, 0, Camera.main.nearClipPlane)).y;
        MaxY = Camera.main.ScreenToWorldPoint(new Vector3(0, Screen.height, Camera.main.nearClipPlane)).y;
    }



    protected override Vector3 GetNormalAttackStartPosition(int pattern)
    {
        return Camera.main.ScreenToWorldPoint(
            new Vector3(Screen.width * 0.5f, Screen.height * 0.75f, Camera.main.nearClipPlane));
    }

    protected override Vector3 GetSpecialAttackStartPosition(int pattern)
    {
        switch (pattern)
        {
            case 0:
                return Camera.main.ScreenToWorldPoint(
                    new Vector3(Screen.width * 0.5f, Screen.height * 0.8f, Camera.main.nearClipPlane));
            default:
                return Camera.main.ScreenToWorldPoint(
                    new Vector3(Screen.width * 0.5f, Screen.height * 0.75f, Camera.main.nearClipPlane));
        }
    }

    protected override List<GameObject> GetBarrierPrefabs(int pattern, bool isSpecial)
    {
        return isSpecial ? specialBarriers : normalBarriers;
    }

    protected override IBarrierPattern GetBarrierPattern(int pattern, bool isSpecial)
    {
        return isSpecial ? specialBarrierPattern : normalBarrierPattern;
    }

    protected override BarrierSettings GetBarrierSettings(int pattern, bool isSpecial)
    {
        return isSpecial ? specialBarrierSettings : normalBarrierSettings;
    }

    protected override Vector3 GetBarrierSpawnPosition(int pattern, bool isSpecial)
    {
        return transform.position;
    }

    protected override Quaternion GetBarrierSpawnRotation(int pattern, bool isSpecial)
    {
        return Quaternion.identity;
    }

    protected override int GetNormalAttackInterval(int pattern) => 1200;

    protected override async UniTask ExecuteNormalAttack(int pattern)
    {
        switch (pattern)
        {
            case 0: await N1_LightScatter(); break;
            case 1: await N2_OilRain(); break;
            case 2: await N3_LightRing(); break;
            case 3: await N4_DashAndBlast(); break;
            default: await UniTask.Delay(500); break;
        }
    }

    protected override async UniTask ExecuteSpecialAttack(int pattern)
    {
        switch (pattern)
        {
            case 0: await S1_MazeBlock(); break;
            case 1: await S2_FishBreed(); break;
            case 2: await S3_SheepGoat(); break;
            default: await UniTask.Delay(500); break;
        }
    }


    private async UniTask N1_LightScatter()
    {
        var token = this.GetCancellationTokenOnDestroy();

        rb.linearVelocity = Vector2.zero;

        if (lightEffectPrefab != null)
        {
            var eff = ObjectPoolManager.Instance.GetObject(lightEffectPrefab, transform.position, Quaternion.identity);
            ObjectPoolManager.Instance.Release(eff, 1.0f);
        }

        if (scatterBulletPrefab != null)
        {
            for (int i = 0; i < scatterBulletCount; i++)
            {
                float angle = Random.Range(0f, 360f);
                Vector2 dir = new Vector2(Mathf.Cos(angle * Mathf.Deg2Rad), Mathf.Sin(angle * Mathf.Deg2Rad));
                BulletPattern.FireFan(scatterBulletPrefab, transform.position, dir, 1, 0f, scatterBulletSpeed);
            }
        }

        await WaitWithStunCheck(0.5f, token);
    }


    private async UniTask N2_OilRain()
    {
        var token = this.GetCancellationTokenOnDestroy();

        rb.linearVelocity = Vector2.zero;

        float topY = Camera.main.ScreenToWorldPoint(
            new Vector3(0, Screen.height, Camera.main.nearClipPlane)).y - 1f;

        for (int i = 0; i < oilBulletCount; i++)
        {
            if (oilBulletPrefab != null)
            {
                float x = Random.Range(MinX, MaxX);
                Vector3 spawnPos = new Vector3(x, topY, 0f);

                BulletPattern.FireFan(oilBulletPrefab, spawnPos, Vector2.down, 1, 0f, 5f);
            }
            await UniTask.Delay(System.TimeSpan.FromSeconds(oilBulletInterval), cancellationToken: token);
        }

        await WaitWithStunCheck(1.5f, token);
    }


    private async UniTask N3_LightRing()
    {
        var token = this.GetCancellationTokenOnDestroy();

        rb.linearVelocity = Vector2.zero;

        if (lightRingBulletPrefab == null)
        {
            await WaitWithStunCheck(1f, token);
            return;
        }

        LightRingBullet.ExpandMode mode = (LightRingBullet.ExpandMode)Random.Range(0, 3);
        // 4辺に隙間なく配置するため、SpriteのBoundsから弾数を計算する。
        float bulletDiameter = 0.5f;
        {
            var probe = ObjectPoolManager.Instance.GetObject(lightRingBulletPrefab, Vector3.zero, Quaternion.identity);
            var sr = probe.GetComponent<SpriteRenderer>();
            if (sr != null) bulletDiameter = Mathf.Max(sr.bounds.size.x, sr.bounds.size.y);
            ObjectPoolManager.Instance.Release(probe);
        }

        float sideLen = 1.0f;
        float perimiter = sideLen * 2 * 4f;
        int totalCount = Mathf.Max(4, Mathf.FloorToInt(perimiter / bulletDiameter));
        int perSide = totalCount / 4;

        var bullets = new List<LightRingBullet>();

        for (int side = 0; side < 4; side++)
        {
            for (int j = 0; j < perSide; j++)
            {
                // 辺の両端から内側に配置するため、各辺の中心を通るようにtを計算する。
                float t = (j + 0.5f) / perSide;
                Vector3 pos = CalcSquarePos(side, t, sideLen) + transform.position;
                var obj = ObjectPoolManager.Instance.GetObject(lightRingBulletPrefab, pos, Quaternion.identity);
                var bulb = obj.GetComponent<LightRingBullet>();
                if (bulb != null)
                {
                    Vector2 localPos = (Vector2)(pos - transform.position);
                    bulb.SetupRing(mode, transform.position, localPos, sideLen, ringSpeed);
                    var rb2 = obj.GetComponent<Rigidbody2D>();
                    if (rb2 != null) rb2.linearVelocity = Vector2.zero;
                    bullets.Add(bulb);
                }
            }
        }

        const float fadeDuration = 0.5f;
        const float holdDuration = 1.0f;
        var fadeTasks = new List<UniTask>();
        foreach (var b in bullets)
            fadeTasks.Add(b.FadeInThenExpand(fadeDuration, token));
        await UniTask.WhenAll(fadeTasks);

        await WaitWithStunCheck(holdDuration, token);

        await WaitWithStunCheck(0.3f, token);
    }

    private Vector3 CalcSquarePos(int side, float t, float half)
    {
        switch (side)
        {
            case 0: return new Vector3(Mathf.Lerp(-half, half, t), half, 0);
            case 1: return new Vector3(half, Mathf.Lerp(half, -half, t), 0);
            case 2: return new Vector3(Mathf.Lerp(half, -half, t), -half, 0);
            default: return new Vector3(-half, Mathf.Lerp(-half, half, t), 0);
        }
    }


    private async UniTask N4_DashAndBlast()
    {
        var token = this.GetCancellationTokenOnDestroy();

        // Tween的な連続ダッシュで振動が生じるのを防ぐため、自前で補間ダッシュを行い到達後にvelocityを強制ゼロにする。
        for (int i = 0; i < 3; i++)
        {
            Vector3 randomPos = new Vector3(
                Random.Range(MinX, MaxX),
                Random.Range(MinY, MaxY),
                0f);

            Vector2 startPos = rb.position;
            Vector2 targetPos = randomPos;
            float dist = Vector2.Distance(startPos, targetPos);
            float duration = dist / dashSpeed;
            float t = 0;
            while (t < duration)
            {
                t += Time.deltaTime;
                float normalizedTime = Mathf.Clamp01(t / duration);
                rb.MovePosition(Vector2.Lerp(startPos, targetPos, normalizedTime));
                await UniTask.Yield(PlayerLoopTiming.FixedUpdate, token);
            }
            rb.MovePosition(targetPos);
            rb.linearVelocity = Vector2.zero;

            await WaitWithStunCheck(0.3f, token);
        }

        rb.linearVelocity = Vector2.zero;
        await WaitWithStunCheck(0.2f, token);

        if (explosiveLightBulletPrefab != null)
        {
            int attackType = Random.Range(0, 4);
            Vector2 toPlayer = _player != null
                ? ((Vector2)(_player.position - transform.position)).normalized
                : Vector2.down;

            switch (attackType)
            {
                case 0:
                    BulletPattern.AngleChangingFire(explosiveLightBulletPrefab, transform.position,
                        explosiveBulletCount, 5f, Random.Range(0f, 360f));
                    break;
                case 1:
                    BulletPattern.FireCircle(explosiveLightBulletPrefab, transform.position,
                        explosiveBulletCount, 5f);
                    break;
                case 2:
                    BulletPattern.FireGravitySpread(explosiveLightBulletPrefab, transform.position,
                        toPlayer, explosiveBulletCount, 1f, 60f, 5f);
                    break;
                case 3:
                    BulletPattern.FireFan(explosiveLightBulletPrefab, transform.position,
                        toPlayer, explosiveBulletCount, 90f, 5f);
                    break;
            }
        }

        await WaitWithStunCheck(1.0f, token);
    }

    // specialPhaseDurationの間だけ降り続けるようにするため、速度を計算して画面下まで通り抜けさせる。
    private async UniTask S1_MazeBlock()
    {
        var token = this.GetCancellationTokenOnDestroy();

        if (CameraShake.Instance != null)
            CameraShake.Instance.Shake(0.5f, 0.4f);

        if (mazeBlockPrefab != null)
        {
            float topY = Camera.main.ScreenToWorldPoint(
                new Vector3(0, Screen.height, Camera.main.nearClipPlane)).y + 5f;
            float bottomY = Camera.main.ScreenToWorldPoint(
                new Vector3(0, 0, Camera.main.nearClipPlane)).y - 5f;

            Vector3 spawnPos = new Vector3(0, topY, 0);
            var block = ObjectPoolManager.Instance.GetObject(mazeBlockPrefab, spawnPos, Quaternion.identity);

            float totalDist = topY - bottomY;
            float descSpeed = totalDist / specialPhaseDuration;
            float elapsedTime = 0f;

            while (elapsedTime < specialPhaseDuration)
            {
                if (block == null || !block.activeInHierarchy) break;
                elapsedTime += Time.deltaTime;
                float y = Mathf.Lerp(topY, bottomY, elapsedTime / specialPhaseDuration);
                block.transform.position = new Vector3(0, y, 0);
                await UniTask.Yield(PlayerLoopTiming.Update, token);
            }

            ObjectPoolManager.Instance.Release(block);
        }
        else
        {
            await WaitWithStunCheck(specialPhaseDuration, token);
        }
    }

    // 分裂間隔をspecialPhaseDurationから均等分割して計算する。
    private async UniTask S2_FishBreed()
    {
        var token = this.GetCancellationTokenOnDestroy();

        _fishBullets.Clear();

        if (fishBulletPrefab == null)
        {
            await WaitWithStunCheck(2.0f, token);
            return;
        }

        const int breedRounds = 5;
        float breedInterval = specialPhaseDuration / (breedRounds + 1); // 最終待機含め均等分割するため +1

        int count = 16;
        for (int i = 0; i < count; i++)
        {
            float angle = i * (360f / count);
            Vector2 dir = new Vector2(Mathf.Cos(angle * Mathf.Deg2Rad), Mathf.Sin(angle * Mathf.Deg2Rad));

            GameObject prefab = (i % 2 == 0 || breadBulletPrefab == null)
                ? fishBulletPrefab
                : breadBulletPrefab;

            var obj = ObjectPoolManager.Instance.GetObject(prefab, transform.position, Quaternion.identity);
            var bullet = obj.GetComponent<BulletBase>();
            if (bullet != null) bullet.Initialize(dir, fishBulletSpeed, 0);
            _fishBullets.Add(obj);
        }

        for (int round = 0; round < breedRounds; round++)
        {
            await WaitWithStunCheck(breedInterval, token);

            if (lightEffectPrefab != null)
            {
                var eff = ObjectPoolManager.Instance.GetObject(lightEffectPrefab, transform.position, Quaternion.identity);
                ObjectPoolManager.Instance.Release(eff, 0.5f);
            }

            var newBullets = new List<GameObject>();
            foreach (var obj in _fishBullets)
            {
                if (obj == null || !obj.activeInHierarchy) continue;

                var rb2d = obj.GetComponent<Rigidbody2D>();
                if (rb2d != null) rb2d.linearVelocity = Vector2.zero;

                Vector3 pos = obj.transform.position;

                // 元の弾と同じ種類を維持するため、名前で識別する。
                bool isFish = breadBulletPrefab == null ||
                    (fishBulletPrefab != null && obj.name.StartsWith(fishBulletPrefab.name));
                GameObject splitPrefab = isFish ? fishBulletPrefab : (breadBulletPrefab ?? fishBulletPrefab);

                for (int d = 0; d < 2; d++)
                {
                    float angle = Random.Range(0f, 360f);
                    Vector2 dir = new Vector2(Mathf.Cos(angle * Mathf.Deg2Rad), Mathf.Sin(angle * Mathf.Deg2Rad));
                    var newObj = ObjectPoolManager.Instance.GetObject(splitPrefab, pos, Quaternion.identity);
                    var bullet = newObj.GetComponent<BulletBase>();
                    if (bullet != null) bullet.Initialize(dir, fishBulletSpeed * (0.8f + round * 0.15f), 0);
                    newBullets.Add(newObj);
                }

                ObjectPoolManager.Instance.Release(obj);
            }

            _fishBullets.Clear();
            _fishBullets.AddRange(newBullets);

            await WaitWithStunCheck(0.2f, token);
        }

        await WaitWithStunCheck(breedInterval, token);
        foreach (var obj in _fishBullets)
        {
            if (obj != null && obj.activeInHierarchy)
                ObjectPoolManager.Instance.Release(obj);
        }
        _fishBullets.Clear();
    }


    private async UniTask S3_SheepGoat()
    {
        var token = this.GetCancellationTokenOnDestroy();
        int count = 5;
        float patternDuration = specialPhaseDuration / count;

        for (int i = 0; i < count; i++)
        {
            int s3Pattern = Random.Range(0, 3);
            await S3_ExecutePattern(s3Pattern, patternDuration, token);
        }
    }

    private async UniTask S3_ExecutePattern(int pattern, float duration, System.Threading.CancellationToken token)
    {
        var phaseCts = CancellationTokenSource.CreateLinkedTokenSource(token);
        GameObject activeGoatArea = null;
        List<GameObject> activeSheepAreas = new List<GameObject>();
        List<GameObject> activeFireEffects = new List<GameObject>();

        try
        {
            float prepTime = duration * 0.4f;
            float damageTime = duration * 0.6f;

            Vector3 screenBL = Camera.main.ScreenToWorldPoint(
                new Vector3(Screen.width / 4.5f, 0, Camera.main.nearClipPlane));

            Vector3 screenTR = Camera.main.ScreenToWorldPoint(
                new Vector3(Screen.width - Screen.width / 4.5f, Screen.height, Camera.main.nearClipPlane));

            float screenW = screenTR.x - screenBL.x;
            float screenH = screenTR.y - screenBL.y;
            Vector3 screenCenter = new Vector3((screenBL.x + screenTR.x) * 0.5f, (screenBL.y + screenTR.y) * 0.5f, 0f);

            if (goatAreaPrefab != null)
            {
                activeGoatArea = ObjectPoolManager.Instance.GetObject(goatAreaPrefab, screenCenter, Quaternion.identity);
                activeGoatArea.transform.localScale = new Vector3(screenW, screenH, 1f);

                var dmgOnSpawn = activeGoatArea.GetComponent<DamageTrigger>();
                if (dmgOnSpawn != null)
                {
                    dmgOnSpawn.enabled = false;
                    dmgOnSpawn.SafeZoneColliders.Clear();
                }
            }

            if (sheepAreaPrefab != null)
            {
                if (pattern == 1)
                {
                    int splitCount = Random.Range(6, 11);
                    bool isVertical = Random.value > 0.5f;
                    Debug.Log(isVertical ? "Vertical" : "Horizontal");
                    // 全体の1/3程度を安全地帯にするため
                    int sheepCount = 1;
                    List<int> allIndices = new List<int>();
                    for (int i = 0; i < splitCount; i++) allIndices.Add(i);
                    List<int> sheepIndices = new List<int>();
                    for (int k = 0; k < sheepCount; k++)
                    {
                        int r = Random.Range(0, allIndices.Count);
                        sheepIndices.Add(allIndices[r]);
                        allIndices.RemoveAt(r);
                    }

                    if (isVertical)
                    {
                        float sliceW = screenW / splitCount;
                        float areaH = screenH * 1.5f;

                        for (int i = 0; i < splitCount; i++)
                        {
                            if (!sheepIndices.Contains(i)) continue;

                            float cx = screenBL.x + sliceW * i + sliceW * 0.5f;
                            Vector3 pos = new Vector3(cx, screenCenter.y, 0f);

                            var sheep = ObjectPoolManager.Instance.GetObject(sheepAreaPrefab, pos, Quaternion.identity);
                            sheep.transform.localScale = new Vector3(sliceW, areaH, 1f);
                            activeSheepAreas.Add(sheep);
                        }
                    }
                    else
                    {
                        float sliceH = screenH / splitCount;
                        float areaW = screenW * 1.5f;

                        for (int i = 0; i < splitCount; i++)
                        {
                            if (!sheepIndices.Contains(i)) continue;

                            float cy = screenBL.y + sliceH * i + sliceH * 0.5f;
                            Vector3 pos = new Vector3(screenCenter.x, cy, 0f);

                            var sheep = ObjectPoolManager.Instance.GetObject(sheepAreaPrefab, pos, Quaternion.identity);
                            sheep.transform.localScale = new Vector3(areaW, sliceH, 1f);
                            activeSheepAreas.Add(sheep);
                        }
                    }

                    if (activeSheepAreas.Count > 0)
                    {
                        float speed = 9f;
                        MoveSplitAreasPingPongAsync(activeSheepAreas, isVertical, speed, phaseCts.Token).Forget();
                    }
                }
                else
                {
                    Vector3 sheepPos = new Vector3(
                        Random.Range(screenBL.x + 3f, screenTR.x - 3f),
                        Random.Range(screenBL.y + 3f, screenTR.y - 3f), 0f);

                    var sheep = ObjectPoolManager.Instance.GetObject(sheepAreaPrefab, sheepPos, Quaternion.identity);
                    sheep.transform.localScale = new Vector3(2f, 2f, 1f);
                    activeSheepAreas.Add(sheep);

                    if (pattern == 0)
                    {
                        MoveSheepAreaAsync(sheep, phaseCts.Token).Forget();
                    }
                }
            }

            if (activeGoatArea != null)
            {
                var dmgOnSpawn = activeGoatArea.GetComponent<DamageTrigger>();
                if (dmgOnSpawn != null)
                {
                    foreach (var sheep in activeSheepAreas)
                    {
                        var col = sheep.GetComponent<Collider2D>();
                        if (col != null) dmgOnSpawn.SafeZoneColliders.Add(col);
                    }
                }
            }

            await WaitWithStunCheck(prepTime, phaseCts.Token);

            if (lightEffectPrefab != null)
            {
                var eff = ObjectPoolManager.Instance.GetObject(lightEffectPrefab, transform.position, Quaternion.identity);
                ObjectPoolManager.Instance.Release(eff, 1.0f);
            }

            if (fireEffectPrefab != null && activeGoatArea != null)
            {
                Vector2 areaSize = new Vector2(activeGoatArea.transform.localScale.x, activeGoatArea.transform.localScale.y);
                Vector3 centerPos = activeGoatArea.transform.position;

                float spacing = 2f;

                int countX = Mathf.CeilToInt(areaSize.x / spacing);
                int countY = Mathf.CeilToInt(areaSize.y / spacing);

                float startX = centerPos.x - areaSize.x * 0.5f + spacing * 0.5f;
                float startY = centerPos.y - areaSize.y * 0.5f + spacing * 0.5f;

                for (int x = 0; x < countX; x++)
                {
                    for (int y = 0; y < countY; y++)
                    {
                        Vector3 spawnPos = new Vector3(startX + x * spacing, startY + y * spacing, 0f);
                        var fireEff = ObjectPoolManager.Instance.GetObject(fireEffectPrefab, spawnPos, Quaternion.identity);
                        activeFireEffects.Add(fireEff);
                    }
                }
            }

            if (activeGoatArea != null)
            {
                var dmg = activeGoatArea.GetComponent<DamageTrigger>();
                if (dmg != null) dmg.enabled = true;
            }

            await WaitWithStunCheck(damageTime, phaseCts.Token);

        }
        finally
        {
            phaseCts.Cancel();
            phaseCts.Dispose();

            foreach (var eff in activeFireEffects)
            {
                if (eff != null && eff.activeInHierarchy)
                {
                    ObjectPoolManager.Instance.Release(eff);
                }
            }

            foreach (var sheep in activeSheepAreas)
            {
                if (sheep != null)
                {
                    sheep.transform.localScale = Vector3.one;
                    ObjectPoolManager.Instance.Release(sheep);
                }
            }

            if (activeGoatArea != null)
            {
                activeGoatArea.transform.localScale = Vector3.one;
                var dmg = activeGoatArea.GetComponent<DamageTrigger>();
                if (dmg != null)
                {
                    dmg.enabled = false;
                    dmg.SafeZoneColliders.Clear();
                }
                ObjectPoolManager.Instance.Release(activeGoatArea);
            }
        }
    }

    private async UniTaskVoid MoveSheepAreaAsync(GameObject area, System.Threading.CancellationToken token)
    {
        float t = 0f;
        Vector3 origin = area.transform.position;
        // キャンセル例外を出さず安全に終了させるため。
        try
        {
            while (area != null && area.activeInHierarchy && !token.IsCancellationRequested)
            {
                t += Time.deltaTime;
                float x = origin.x + Mathf.Sin(t * 2f) * 3f;
                float y = origin.y + Mathf.Cos(t) * 2f;
                area.transform.position = new Vector3(x, y, 0);
                await UniTask.Yield(PlayerLoopTiming.Update, token);
            }
        }
        catch (System.OperationCanceledException)
        {
        }
    }

    private async UniTaskVoid MoveSplitAreasPingPongAsync(List<GameObject> areas, bool isVertical, float speed, System.Threading.CancellationToken token)
    {
        Vector3 screenBL = Camera.main.ScreenToWorldPoint(new Vector3(Screen.width / 4.5f, 0, Camera.main.nearClipPlane));
        Vector3 screenTR = Camera.main.ScreenToWorldPoint(new Vector3(Screen.width - Screen.width / 4.5f, Screen.height, Camera.main.nearClipPlane));

        float[] vels = new float[areas.Count];
        for (int i = 0; i < areas.Count; i++)
        {
            vels[i] = (i % 2 == 0) ? speed : -speed;
        }

        try
        {
            while (!token.IsCancellationRequested)
            {
                for (int i = 0; i < areas.Count; i++)
                {
                    var area = areas[i];
                    if (area == null || !area.activeInHierarchy) continue;

                    Vector3 pos = area.transform.position;
                    Vector3 extents = area.transform.localScale * 0.5f;

                    if (isVertical)
                    {
                        pos.x += vels[i] * Time.deltaTime;
                        if (pos.x - extents.x < screenBL.x)
                        {
                            pos.x = screenBL.x + extents.x;
                            vels[i] = Mathf.Abs(vels[i]);
                        }
                        else if (pos.x + extents.x > screenTR.x)
                        {
                            pos.x = screenTR.x - extents.x;
                            vels[i] = -Mathf.Abs(vels[i]);
                        }
                    }
                    else
                    {
                        pos.y += vels[i] * Time.deltaTime;
                        if (pos.y - extents.y < screenBL.y)
                        {
                            pos.y = screenBL.y + extents.y;
                            vels[i] = Mathf.Abs(vels[i]);
                        }
                        else if (pos.y + extents.y > screenTR.y)
                        {
                            pos.y = screenTR.y - extents.y;
                            vels[i] = -Mathf.Abs(vels[i]);
                        }
                    }

                    area.transform.position = pos;
                }
                await UniTask.Yield(PlayerLoopTiming.Update, token);
            }
        }
        catch (System.OperationCanceledException) { }
    }

}
