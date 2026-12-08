using UnityEngine;
using Cysharp.Threading.Tasks;
using System.Collections.Generic;
using System.Threading;
using Random = UnityEngine.Random;

public class RAssassinController : EnemyBaseController
{
    [Header("R_Assassin 設定")]
    [SerializeField] private GameObject bulletPrefab;
    [SerializeField] public GameObject swordProjectilePrefab;
    [SerializeField] private GameObject sniperBulletPrefab;
    [SerializeField] private GameObject aimMarkerPrefab;
    [SerializeField] private GameObject clonePrefab;
    [SerializeField] private GameObject sacredBeamPrefab;
    [SerializeField] private GameObject crackEffectPrefab;
    [SerializeField] private GameObject screenDarkenPrefab;

    [Header("バリアパターン設定")]
    [SerializeField] private BaseBarrierPatternSO normalBarrierPattern;
    [SerializeField] private BaseBarrierPatternSO specialBarrierPattern;
    [SerializeField] private BarrierSettings normalBarrierSettings;
    [SerializeField] private BarrierSettings specialBarrierSettings;

    [Header("専用のバリア設定")]
    [SerializeField] private List<GameObject> normalBarriers;
    [SerializeField] private List<GameObject> specialBarriers;

    [Header("分身 — 武器スプライト設定（N3）")]
    [SerializeField] private Sprite cloneWeaponSpriteA;
    [SerializeField] private Sprite cloneWeaponSpriteB;

    [Header("N1 スローフェード射撃")]
    [SerializeField] private float n1FadeDuration = 1.0f;
    [SerializeField] private float n1BlackOutTime = 1.0f;
    [SerializeField] private float n1FadeInterval = 0.5f;
    [SerializeField] private float n1MoveDuration = 3.5f;
    [SerializeField] private float n1MoveSpeed = 2.0f;

    [Header("N2 剣投げ")]
    [SerializeField] public float n2ThrowSpeed = 12.0f;

    [Header("N3 分身攻撃")]
    [SerializeField] public float n3CloneSpeed = 4.0f;
    [SerializeField] public float n3CloneRange = 2.0f;
    [SerializeField] public int n3CloneDamage = 10;
    [SerializeField] public float n3DistantKeep = 5.0f;

    [Header("N4 スナイパー")]
    [SerializeField] private float n4AimMaxDuration = 2.5f;
    [SerializeField] private float n4AimMinDuration = 0.5f;
    [SerializeField] private float n4CircleSpeed = 3.0f;
    [SerializeField] private int n4CircleCount = 16;

    [Header("S3 スナイパー+光線")]
    [SerializeField] private float s3AimDuration = 2.0f;
    [SerializeField] private int s3MaxLasers = 15;
    [SerializeField] private float s3BeamMaxWidth = 0.6f;
    [SerializeField] private float s3BeamFadeTime = 0.5f;

    [Header("クラックエフェクト")]
    [SerializeField] private float crackFadeDuration = 0.8f;

    [Header("サウンド")]
    [SerializeField] private AudioClip aimSound;
    [SerializeField] private AudioClip sniperFireSound;
    [SerializeField] private AudioClip swordThrowSound;
    [SerializeField] private AudioClip teleportSound;

    [SerializeField] private AudioClip lashSound;

    [Header("エフェクト")]
    [SerializeField] private EffectDataSO explosionEffect;

    internal Transform _player;
    private CharacterStatus _playerStatus;
    private GameObject _darkenInstance;
    private CancellationTokenSource _n1FadeCts;
    private bool _isN1Fading = false;

    protected override void Start()
    {
        normalPatternMax = 4;
        specialPatternMax = 3;
        base.Start();

        swordProjectilePrefab.GetComponent<SwordProjectile>().isSpreadSmallBullet = true;

        var obj = GameObject.FindGameObjectWithTag("Player");
        if (obj != null)
        {
            _player = obj.transform;
            _playerStatus = obj.GetComponent<CharacterStatus>();
        }
    }

    protected override Vector3 GetNormalAttackStartPosition(int pattern)
    {
        return Camera.main.ScreenToWorldPoint(
            new Vector3(Screen.width / 2f, Screen.height - Screen.height / 5f, Camera.main.nearClipPlane));
    }

    protected override Vector3 GetSpecialAttackStartPosition(int pattern) =>
        GetNormalAttackStartPosition(pattern);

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

    protected override async UniTask ExecuteNormalAttack(int pattern)
    {
        var token = this.GetCancellationTokenOnDestroy();
        switch (pattern)
        {
            case 0: await N1_FadeAndSlowShot(token, false); break;
            case 1: await N2_SwordThrow(token); break;
            case 2: await N3_CloneAttack(token); break;
            case 3: await N4_SniperShot(token); break;
            default: await UniTask.Delay(1000, cancellationToken: token); break;
        }
    }

    protected override int GetNormalAttackInterval(int pattern)
    {
        // N2の待機中は常に動き続ける（＝N2内部で固有インターバルを持ち移動用タスクを止めない）ため 0 を返す
        if (pattern == 1) return 0;
        return 1000;
    }

    protected override async UniTask ExecuteSpecialAttack(int pattern)
    {
        var token = this.GetCancellationTokenOnDestroy();
        switch (pattern)
        {
            case 0: await S1_TwinPhantom(token); break;
            case 1: await S2_BlackoutTeleportShot(token); break;
            case 2: await S3_SniperWithLasers(token); break;
            default: await UniTask.Delay(1000, cancellationToken: token); break;
        }
    }

    private async UniTask N1_FadeAndSlowShot(CancellationToken token, bool hard)
    {
        var darken = GetOrCreateDarken();

        // S2などから再度呼ばれた際、重複実行（画面がさらに暗くなったりバグる）されないよう、直前の暗転タスクはキャンセルして1つだけ動かします。
        if (!_isN1Fading)
        {
            if (_n1FadeCts != null) { _n1FadeCts.Cancel(); _n1FadeCts.Dispose(); }
            _n1FadeCts = CancellationTokenSource.CreateLinkedTokenSource(token);
            FadeCycleLoop(darken, n1FadeDuration, n1BlackOutTime, n1FadeInterval, normalPhaseDuration / 2, _n1FadeCts.Token).Forget();
        }

        int sub = Random.Range(0, 5);
        float elapsed = 0f;
        float moveDur = n1MoveDuration;
        Vector2 moveDir = Random.insideUnitCircle.normalized;
        float fireTimer = 0f;
        float fireInterval = hard ? 0.30f : 0.50f;
        float spiralAngle = 0f;
        Vector2 aimDir = _player != null
            ? ((Vector2)(_player.position - transform.position)).normalized
            : Vector2.down;

        while (elapsed < moveDur)
        {

            float dt = Time.fixedDeltaTime;
            elapsed += dt;

            // 画面外（カメラ外）に出ないように、画面端（上下左右）に到達したら進行方向を反転させるための処理
            var pos = transform.position;
            float camW = maxScreenX - minScreenX;
            float camH = maxScreenY - minScreenY;
            float halfH = camH / 2f, halfW = camW / 2f;
            if (pos.x < -halfW + 1f || pos.x > halfW - 1f) moveDir.x = -moveDir.x;
            if (pos.y < -halfH + 1f || pos.y > halfH - 1f) moveDir.y = -moveDir.y;
            rb.linearVelocity = moveDir * n1MoveSpeed;

            fireTimer += dt;
            if (fireTimer >= fireInterval)
            {
                fireTimer = 0f;
                if (_player != null) aimDir = ((Vector2)(_player.position - transform.position)).normalized;

                int bCnt = hard ? 20 : 14;
                float bSpeed = hard ? 5.5f : 4.0f;

                switch (sub)
                {
                    case 0:
                        BulletPattern.FireCircle(bulletPrefab, transform.position, bCnt, bSpeed, 10);
                        break;
                    case 1:
                        for (int k = 0; k < 3; k++)
                            BulletPattern.AimingShot(bulletPrefab, transform.position, _player, bSpeed + k * (hard ? 1.2f : 0.5f), 10);
                        break;
                    case 2:
                        BulletPattern.FireFan(bulletPrefab, transform.position, aimDir, hard ? 7 : 5, hard ? 80f : 60f, bSpeed, 10);
                        if (hard) BulletPattern.FireFan(bulletPrefab, transform.position, -aimDir, 3, 40f, bSpeed * 0.7f, 10);
                        break;
                    case 3:
                        spiralAngle += hard ? 22f : 15f;
                        BulletPattern.AngleChangingFire(bulletPrefab, transform.position, hard ? 4 : 3, bSpeed, spiralAngle, 10);
                        if (hard) BulletPattern.AngleChangingFire(bulletPrefab, transform.position, 3, bSpeed * 0.8f, -spiralAngle, 10);
                        break;
                    case 4:
                        BulletPattern.FireCircle(bulletPrefab, transform.position, hard ? 12 : 8, bSpeed, 10);
                        BulletPattern.AngleChangingFire(bulletPrefab, transform.position, hard ? 12 : 8, bSpeed * 0.7f, 360f / (hard ? 24 : 16), 10);
                        break;
                }
            }

            await UniTask.Yield(PlayerLoopTiming.FixedUpdate, token);
        }
    }

    private async UniTaskVoid FadeCycleLoop(GameObject darken, float fadeDur, float blackOutTime, float fadeInterval, float totalDuration, CancellationToken token)
    {
        if (darken == null) return;

        _isN1Fading = true;
        darken.SetActive(true);
        float elapsedTotal = 0f;

        try
        {
            while (!token.IsCancellationRequested && elapsedTotal < totalDuration)
            {
                await FadeAlpha(darken, 0f, 1f, fadeDur, token);
                elapsedTotal += fadeDur;
                if (token.IsCancellationRequested || elapsedTotal >= totalDuration) break;

                await UniTask.Delay(System.TimeSpan.FromSeconds(blackOutTime), cancellationToken: token);
                elapsedTotal += blackOutTime;
                if (token.IsCancellationRequested || elapsedTotal >= totalDuration) break;

                await FadeAlpha(darken, 1f, 0f, fadeDur, token);
                elapsedTotal += fadeDur;
                if (token.IsCancellationRequested || elapsedTotal >= totalDuration) break;

                await UniTask.Delay(System.TimeSpan.FromSeconds(fadeInterval), cancellationToken: token);
                elapsedTotal += fadeInterval;
            }
        }
        finally
        {
            if (darken != null && darken.activeSelf)
            {
                await FadeAlpha(darken, 1f, 0f, fadeDur, default);
                darken.SetActive(false);
            }
            _isN1Fading = false;
        }
    }

    // N2: 剣投げ（4パターンからランダム、プレイヤーから離れながら攻撃）
    private async UniTask N2_SwordThrow(CancellationToken token)
    {
        if (swordProjectilePrefab == null || _player == null) return;

        int pattern = Random.Range(0, 4);

        // 共通：プレイヤーから離れながらプレイヤー方向を向く移動コルーチン
        float moveSpeed = 3.0f;

        using var moveCts = CancellationTokenSource.CreateLinkedTokenSource(token);
        var moveTask = MoveAroundPlayerLoop(moveSpeed, moveCts.Token);

        switch (pattern)
        {
            case 0:
                {
                    int shots = Random.Range(5, 11);
                    float interval = 0.2f;
                    for (int i = 0; i < shots; i++)
                    {
                        if (_player == null) break;
                        Vector2 d = ((Vector2)(_player.position - transform.position)).normalized;
                        FaceDir(d);
                        BulletPattern.FireLine(swordProjectilePrefab, transform.position, 1, d, n2ThrowSpeed, 0, 10);
                        if (swordThrowSound != null) AudioManager.Instance.PlaySE(swordThrowSound);
                        await UniTask.Delay(System.TimeSpan.FromSeconds(interval), cancellationToken: token);
                    }
                    break;
                }
            case 1:
                {
                    int volleys = Random.Range(3, 6);
                    float interval = 0.3f;
                    for (int v = 0; v < volleys; v++)
                    {
                        if (_player == null) break;
                        Vector2 d = ((Vector2)(_player.position - transform.position)).normalized;
                        float baseAngle = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
                        FaceDir(d);
                        for (int i = 0; i < 3; i++)
                        {
                            float a = baseAngle + (i - 1) * 15f;
                            Vector2 fd = new Vector2(Mathf.Cos(a * Mathf.Deg2Rad), Mathf.Sin(a * Mathf.Deg2Rad));
                            BulletPattern.FireLine(swordProjectilePrefab, transform.position, 1, fd, n2ThrowSpeed, 0, 10);
                        }
                        if (swordThrowSound != null) AudioManager.Instance.PlaySE(swordThrowSound);
                        await UniTask.Delay(System.TimeSpan.FromSeconds(interval), cancellationToken: token);
                    }
                    break;
                }
            case 2:
                {
                    float interval = 0.4f;
                    for (int v = 0; v < 2; v++)
                    {
                        if (_player == null) break;
                        Vector2 d = ((Vector2)(_player.position - transform.position)).normalized;
                        float baseAngle = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
                        FaceDir(d);
                        for (int i = 0; i < 5; i++)
                        {
                            float a = baseAngle + (i - 2) * 18f;
                            Vector2 fd = new Vector2(Mathf.Cos(a * Mathf.Deg2Rad), Mathf.Sin(a * Mathf.Deg2Rad));
                            BulletPattern.FireLine(swordProjectilePrefab, transform.position, 1, fd, n2ThrowSpeed, 0, 10);
                        }
                        if (swordThrowSound != null) AudioManager.Instance.PlaySE(swordThrowSound);
                        await UniTask.Delay(System.TimeSpan.FromSeconds(interval), cancellationToken: token);
                    }
                    break;
                }
            case 3:
                {
                    int shots = Random.Range(15, 20);
                    float step = (Random.value > 0.5f ? 1f : -1f) * (360f / shots);
                    float angle = _player != null
                        ? Mathf.Atan2(_player.position.y - transform.position.y,
                                       _player.position.x - transform.position.x) * Mathf.Rad2Deg
                        : 0f;
                    float interval = 0.05f;
                    for (int i = 0; i < shots; i++)
                    {
                        Vector2 fd = new Vector2(Mathf.Cos(angle * Mathf.Deg2Rad), Mathf.Sin(angle * Mathf.Deg2Rad));
                        FaceDir(fd);
                        BulletPattern.FireLine(swordProjectilePrefab, transform.position, 1, fd, n2ThrowSpeed, 0, 10);
                        if (swordThrowSound != null) AudioManager.Instance.PlaySE(swordThrowSound);
                        angle += step;
                        await UniTask.Delay(System.TimeSpan.FromSeconds(interval), cancellationToken: token);
                    }
                    break;
                }
        }

        await UniTask.Delay(1500, cancellationToken: token);

        moveCts.Cancel();
        try { await moveTask; } catch (System.OperationCanceledException) { }

        rb.linearVelocity = Vector2.zero;
    }

    private async UniTask MoveAroundPlayerLoop(float speed, CancellationToken token)
    {
        while (!token.IsCancellationRequested)
        {
            if (_player != null)
            {
                Vector2 toPlayer = (Vector2)_player.position - (Vector2)transform.position;
                float dist = toPlayer.magnitude;
                Vector2 moveDir;

                if (dist < 4.0f)
                {
                    moveDir = -toPlayer.normalized;
                }
                else if (dist > 6.0f)
                {
                    moveDir = toPlayer.normalized;
                }
                else
                {
                    moveDir = new Vector2(-toPlayer.normalized.y, toPlayer.normalized.x);
                }

                float camH = Camera.main.orthographicSize, camW = camH * Camera.main.aspect;
                Vector2 pos = transform.position;
                if (Mathf.Abs(pos.x) > camW - 1f) moveDir.x = 0f;
                if (Mathf.Abs(pos.y) > camH - 1f) moveDir.y = 0f;

                rb.linearVelocity = moveDir * speed;
            }
            else
            {
                rb.linearVelocity = Vector2.zero;
            }

            await UniTask.Yield(PlayerLoopTiming.FixedUpdate, token);
        }
    }


    private void FaceDir(Vector2 dir)
    {
        if (dir.sqrMagnitude < 0.001f) return;
        float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
        transform.rotation = Quaternion.Euler(0f, 0f, angle - 90f);
    }


    private async UniTask N3_CloneAttack(CancellationToken token)
    {
        if (clonePrefab == null) return;

        var mainSR = GetComponent<SpriteRenderer>();
        var mainCol = GetComponent<Collider2D>();
        if (mainSR != null) mainSR.enabled = false;
        if (mainCol != null) mainCol.enabled = false;
        rb.linearVelocity = Vector2.zero;

        var goA = Object.Instantiate(clonePrefab, (Vector2)transform.position + Vector2.left * 1.5f, Quaternion.identity);
        var goB = Object.Instantiate(clonePrefab, (Vector2)transform.position + Vector2.right * 1.5f, Quaternion.identity);

        SetWeaponSprite(goA, cloneWeaponSpriteA);
        SetWeaponSprite(goB, cloneWeaponSpriteB);

        // 分身BはSwordProjectile経由で直接IDamageableを叩くためhitboxを持たず、
        var meleeCtrl = goA.AddComponent<RAssassinMeleeClone>();
        var rangedCtrl = goB.AddComponent<RAssassinRangedClone>();
        meleeCtrl.Initialize(this);
        rangedCtrl.Initialize(this);

        float dur = normalPhaseDuration / 2f;
        await UniTask.Delay(System.TimeSpan.FromSeconds(dur), cancellationToken: token);

        if (goA != null) Object.Destroy(goA);
        if (goB != null) Object.Destroy(goB);

        if (mainSR != null) mainSR.enabled = true;
        if (mainCol != null) mainCol.enabled = true;
    }

    private async UniTask N4_SniperShot(CancellationToken token)
    {
        await SniperSequence(token, spawnLasers: false, laserList: null);
    }

    private async UniTask S1_TwinPhantom(CancellationToken token)
    {
        float totalTime = specialPhaseDuration;

        var mainSR = GetComponent<SpriteRenderer>();
        var mainCol = GetComponent<Collider2D>();
        if (mainSR != null) mainSR.enabled = false;
        if (mainCol != null) mainCol.enabled = false;

        float screenY = Camera.main != null ? Camera.main.orthographicSize - 1f : 7f;
        float screenX = Camera.main != null ? screenY * Camera.main.aspect - 1f : 9f;

        GameObject go1 = null, go2 = null;

        if (clonePrefab != null)
        {
            go1 = Object.Instantiate(clonePrefab, transform.position, Quaternion.identity);
            go2 = Object.Instantiate(clonePrefab, transform.position, Quaternion.identity);
        }

        Vector2 posTop = new Vector2(0, screenY);
        Vector2 posLeft = new Vector2(-screenX, 0);
        Vector2 orig = transform.position;

        float moveT = 0f;
        while (moveT < 0.5f)
        {
            moveT += Time.deltaTime;
            float nt = moveT / 0.5f;
            if (go1 != null) go1.transform.position = Vector2.Lerp(orig, posTop, nt);
            if (go2 != null) go2.transform.position = Vector2.Lerp(orig, posLeft, nt);
            await UniTask.Yield(PlayerLoopTiming.FixedUpdate, token);
        }

        bool isTop1 = true;
        bool isLeft2 = true;
        bool track1 = true;
        bool track2 = true;

        using var trackCts = CancellationTokenSource.CreateLinkedTokenSource(token);

        async UniTaskVoid StartTracking(CancellationToken tk)
        {
            try
            {
                while (!tk.IsCancellationRequested)
                {
                    if (_player != null)
                    {
                        if (go1 != null && track1)
                        {
                            float targetY = isTop1 ? screenY : -screenY;
                            float nx = Mathf.Lerp(go1.transform.position.x, _player.position.x, Time.deltaTime * 10f);
                            go1.transform.position = new Vector2(Mathf.Clamp(nx, -screenX, screenX), targetY);
                        }
                        if (go2 != null && track2)
                        {
                            float targetX = isLeft2 ? -screenX : screenX;
                            float ny = Mathf.Lerp(go2.transform.position.y, _player.position.y, Time.deltaTime * 10f);
                            go2.transform.position = new Vector2(targetX, Mathf.Clamp(ny, -screenY, screenY));
                        }
                    }
                    await UniTask.Yield(PlayerLoopTiming.Update, tk);
                }
            }
            catch (System.OperationCanceledException) { }
        }

        StartTracking(trackCts.Token).Forget();

        float lastBlackScreenTime = 0.25f;
        float finalDashPhaseTime = 2.25f;
        float loopDuration = totalTime - lastBlackScreenTime - finalDashPhaseTime;

        int totalDashes = 50;
        float singleDashTime = 0.2f;
        float totalIntervalsTime = loopDuration - (totalDashes * singleDashTime);
        if (totalIntervalsTime < 0f) totalIntervalsTime = 0f;

        float startInterval = (totalIntervalsTime / totalDashes) * 1.5f;
        float endInterval = (totalIntervalsTime / totalDashes) * 0.1f;

        for (int i = 0; i < totalDashes; i++)
        {
            float currentInterval = Mathf.Lerp(startInterval, endInterval, (float)i / (totalDashes - 1));
            await UniTask.Delay(System.TimeSpan.FromSeconds(currentInterval), cancellationToken: token);

            if (i % 2 == 0)
            {
                track1 = false;
                if (go1 != null)
                {
                    float destY = isTop1 ? -screenY : screenY;
                    Vector2 startPos = go1.transform.position;
                    Vector2 destPos = new Vector2(startPos.x, destY);

                    float dT = 0f;
                    AudioManager.Instance.PlaySE(lashSound);
                    while (dT < singleDashTime)
                    {
                        dT += Time.deltaTime;
                        go1.transform.position = Vector2.Lerp(startPos, destPos, dT / singleDashTime);
                        await UniTask.Yield(PlayerLoopTiming.Update, token);
                    }
                    go1.transform.position = destPos;
                    isTop1 = !isTop1;
                }
                track1 = true;
            }
            else
            {
                track2 = false;
                if (go2 != null)
                {
                    float destX = isLeft2 ? screenX : -screenX;
                    Vector2 startPos = go2.transform.position;
                    Vector2 destPos = new Vector2(destX, startPos.y);

                    float dT = 0f;
                    AudioManager.Instance.PlaySE(lashSound);
                    while (dT < singleDashTime)
                    {
                        dT += Time.deltaTime;
                        go2.transform.position = Vector2.Lerp(startPos, destPos, dT / singleDashTime);
                        await UniTask.Yield(PlayerLoopTiming.Update, token);
                    }
                    go2.transform.position = destPos;
                    isLeft2 = !isLeft2;
                }
                track2 = true;
            }
        }

        trackCts.Cancel();
        Vector2 finalPos1 = new Vector2(-screenX, screenY);
        Vector2 finalPos2 = new Vector2(screenX, screenY);
        Vector2 crossDest1 = new Vector2(screenX, -screenY);
        Vector2 crossDest2 = new Vector2(-screenX, -screenY);

        float alignTime = 0.3f;
        float aT = 0f;
        Vector2 curr1 = go1 != null ? (Vector2)go1.transform.position : Vector2.zero;
        Vector2 curr2 = go2 != null ? (Vector2)go2.transform.position : Vector2.zero;
        while (aT < alignTime)
        {
            aT += Time.deltaTime;
            float nt = aT / alignTime;
            if (go1 != null) go1.transform.position = Vector2.Lerp(curr1, finalPos1, nt);
            if (go2 != null) go2.transform.position = Vector2.Lerp(curr2, finalPos2, nt);
            await UniTask.Yield(PlayerLoopTiming.Update, token);
        }

        await UniTask.WhenAll(
            ShowDashWarningLine(finalPos1, crossDest1, 1.0f, token),
            ShowDashWarningLine(finalPos2, crossDest2, 1.0f, token)
        );

        float crossDT = 0f;
        float CROSS_DASH_TIME = 0.2f;
        AudioManager.Instance.PlaySE(lashSound);
        while (crossDT < CROSS_DASH_TIME)
        {
            crossDT += Time.deltaTime;
            float nt = crossDT / CROSS_DASH_TIME;
            if (go1 != null) go1.transform.position = Vector2.Lerp(finalPos1, crossDest1, nt);
            if (go2 != null) go2.transform.position = Vector2.Lerp(finalPos2, crossDest2, nt);
            await UniTask.Yield(PlayerLoopTiming.Update, token);
        }
        if (go1 != null) go1.transform.position = crossDest1;
        if (go2 != null) go2.transform.position = crossDest2;

        if (explosionEffect != null)
        {
            await UniTask.WhenAll(
                ExplosionLine(finalPos1, crossDest1, 10, token),
                ExplosionLine(finalPos2, crossDest2, 10, token)
            );
        }

        await UniTask.Delay(500, cancellationToken: token);

        SetScreenDarkenInstant(true);
        if (go1 != null) Object.Destroy(go1);
        if (go2 != null) Object.Destroy(go2);
        if (mainSR != null) mainSR.enabled = true;
        if (mainCol != null) mainCol.enabled = true;
        await UniTask.Delay(System.TimeSpan.FromSeconds(lastBlackScreenTime), cancellationToken: token);
        SetScreenDarkenInstant(false);
    }

    private async UniTask ShowDashWarningLine(Vector2 start, Vector2 end, float duration, CancellationToken token)
    {
        var lineObj = new GameObject("DashWarningLine");
        var lr = lineObj.AddComponent<LineRenderer>();
        lr.positionCount = 2;
        lr.SetPosition(0, start);
        lr.SetPosition(1, end);
        lr.startWidth = 0.5f;
        lr.endWidth = 0.5f;
        lr.material = new Material(Shader.Find("Sprites/Default"));
        lr.startColor = new Color(1f, 0.2f, 0.2f, 0f);
        lr.endColor = new Color(1f, 0.2f, 0.2f, 0f);
        lr.sortingOrder = 10;
        lr.useWorldSpace = true;

        float t = 0f;
        while (t < duration)
        {
            t += Time.deltaTime;
            float alpha = Mathf.PingPong(t * 4f, 0.4f) + 0.1f;
            if (t > duration - 0.2f) alpha = Mathf.Lerp(alpha, 0f, (t - (duration - 0.2f)) / 0.2f);

            lr.startColor = new Color(1f, 0.2f, 0.2f, alpha);
            lr.endColor = new Color(1f, 0.2f, 0.2f, alpha);
            await UniTask.Yield(PlayerLoopTiming.Update, token);
        }

        if (lineObj != null) Object.Destroy(lineObj);
    }

    private async UniTask S2_BlackoutTeleportShot(CancellationToken token)
    {
        float totalTime = specialPhaseDuration;
        float elapsed = 0f;
        float shotRestTime = 0.25f;
        float spiralAngle = 0f;

        while (elapsed < totalTime)
        {
            SetScreenDarkenInstant(true);
            if (teleportSound != null) AudioManager.Instance.PlaySE(teleportSound);
            await UniTask.Delay(150, cancellationToken: token);
            elapsed += 0.15f;

            float camH = Camera.main.orthographicSize, camW = camH * Camera.main.aspect;
            rb.MovePosition(new Vector2(Random.Range(-camW + 2f, camW - 2f), Random.Range(-camH + 2f, camH - 0.5f)));

            await UniTask.Delay(100, cancellationToken: token);
            elapsed += 0.1f;
            SetScreenDarkenInstant(false);

            await UniTask.Delay(200, cancellationToken: token);
            elapsed += 0.2f;

            if (elapsed >= totalTime) break;

            int bCnt = 20;
            float bSpeed = 5.5f;
            Vector2 aimDir = _player != null ? ((Vector2)(_player.position - transform.position)).normalized : Vector2.down;
            if (aimSound != null) AudioManager.Instance.PlaySE(aimSound);

            int subPattern = Random.Range(0, 5);
            switch (subPattern)
            {
                case 0:
                    BulletPattern.FireCircle(bulletPrefab, transform.position, bCnt, bSpeed, 10);
                    break;
                case 1:
                    for (int k = 0; k < 3; k++)
                        BulletPattern.AimingShot(bulletPrefab, transform.position, _player, bSpeed + k * 1.2f, 10);
                    break;
                case 2:
                    BulletPattern.FireFan(bulletPrefab, transform.position, aimDir, 7, 80f, bSpeed, 10);
                    BulletPattern.FireFan(bulletPrefab, transform.position, -aimDir, 3, 40f, bSpeed * 0.7f, 10);
                    break;
                case 3:
                    spiralAngle += 22f;
                    BulletPattern.AngleChangingFire(bulletPrefab, transform.position, 4, bSpeed, spiralAngle, 10);
                    BulletPattern.AngleChangingFire(bulletPrefab, transform.position, 3, bSpeed * 0.8f, -spiralAngle, 10);
                    break;
                case 4:
                    BulletPattern.FireCircle(bulletPrefab, transform.position, 12, bSpeed, 10);
                    BulletPattern.AngleChangingFire(bulletPrefab, transform.position, 12, bSpeed * 0.7f, 360f / 24f, 10);
                    break;
            }

            float waitT = 0f;
            while (waitT < shotRestTime && elapsed < totalTime)
            {
                float dt = Time.deltaTime;
                waitT += dt;
                elapsed += dt;
                await UniTask.Yield(PlayerLoopTiming.Update, token);
            }
        }

        SetScreenDarkenInstant(false);
    }

    private async UniTask S3_SniperWithLasers(CancellationToken token)
    {
        if (_player == null) return;

        float total = specialPhaseDuration;
        float elapsed = 0f;
        var activeLasers = new List<GameObject>();

        while (elapsed < total)
        {
            GameObject aimMarker = aimMarkerPrefab != null
                ? Object.Instantiate(aimMarkerPrefab, _player.position, Quaternion.identity)
                : null;

            if (aimSound != null) AudioManager.Instance.PlaySE(aimSound);

            float aimT = 0f;
            Vector2 locked = _player != null ? (Vector2)_player.position : Vector2.zero;
            float aimTime = s3AimDuration;
            bool lasersSpawned = false;

            while (aimT < aimTime)
            {

                float dt = Time.deltaTime;
                aimT += dt;
                elapsed += dt;

                if (_player != null)
                {
                    locked = _player.position;
                    if (aimMarker != null) aimMarker.transform.position = locked;
                }

                if (!lasersSpawned && aimT >= aimTime / 3f)
                {
                    lasersSpawned = true;
                    SpawnSacredBeamsEdgeToEdge(activeLasers, s3MaxLasers);
                }

                await UniTask.Yield(PlayerLoopTiming.Update, token);
                if (elapsed >= total) break;
            }

            await UniTask.Delay(100, cancellationToken: token);
            if (aimMarker != null) Object.Destroy(aimMarker);
            if (elapsed >= total) break;

            CameraShake.Instance?.Shake(0.4f, 0.3f);

            SpawnCrackEffect(locked);

            if (activeLasers.Count > 0)
            {
                FadeAndDestroyLasers(activeLasers, s3BeamFadeTime, this.GetCancellationTokenOnDestroy()).Forget();
                activeLasers.Clear();
            }

            if (sniperFireSound != null) AudioManager.Instance.PlaySE(sniperFireSound);

            var prefab = sniperBulletPrefab != null ? sniperBulletPrefab : bulletPrefab;
            BulletPattern.FireCircle(prefab, locked, n4CircleCount, n4CircleSpeed, 12);

            elapsed += 1.0f;
            await UniTask.Delay(1000, cancellationToken: token);
        }

        foreach (var l in activeLasers)
            if (l != null) ObjectPoolManager.Instance.Release(l);
    }

    private async UniTask SniperSequence(CancellationToken token, bool spawnLasers, List<GameObject> laserList)
    {
        if (_player == null) return;

        GameObject aimMarker = aimMarkerPrefab != null
            ? Object.Instantiate(aimMarkerPrefab, _player.position, Quaternion.identity)
            : null;

        if (aimSound != null) AudioManager.Instance.PlaySE(aimSound);

        float aimT = 0f;
        Vector2 locked = (Vector2)_player.position;
        float aimTime = Random.Range(n4AimMinDuration, n4AimMaxDuration);
        while (aimT < aimTime)
        {
            aimT += Time.deltaTime;
            if (_player != null)
            {
                locked = _player.position;
                if (aimMarker != null) aimMarker.transform.position = locked;
            }
            await UniTask.Yield(PlayerLoopTiming.Update, token);
        }

        await UniTask.Delay(100, cancellationToken: token);
        if (aimMarker != null) Object.Destroy(aimMarker);

        CameraShake.Instance?.Shake(0.4f, 0.3f);
        SpawnCrackEffect(locked);
        if (sniperFireSound != null) AudioManager.Instance.PlaySE(sniperFireSound);

        var prefab = sniperBulletPrefab != null ? sniperBulletPrefab : bulletPrefab;
        BulletPattern.FireCircle(prefab, locked, n4CircleCount, n4CircleSpeed, 12);

        await UniTask.Delay(100, cancellationToken: token);
    }


    /// <summary>SacredBeamを画面端から画面端への直線で指定数一斉に生成。角度と太さのみランダム。</summary>
    private void SpawnSacredBeamsEdgeToEdge(List<GameObject> activeLasers, int amount)
    {
        if (sacredBeamPrefab == null) return;

        float camW = maxScreenX - (minScreenX - 10f);
        float camH = maxScreenY - (minScreenY - 10f);

        // 画面の中心からレイキャストを飛ばすための中心座標
        Vector2 center = new Vector2((minScreenX + maxScreenX) / 2f, (minScreenY + maxScreenY) / 2f);
        float halfW = camW / 2f;
        float halfH = camH / 2f;

        for (int i = 0; i < amount; i++)
        {
            float angle = Random.Range(0f, 180f);
            float rad = angle * Mathf.Deg2Rad;
            Vector2 dir = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad));

            Vector2 localStart = ClipToScreenEdge(-dir, halfW, halfH);
            Vector2 localEnd = ClipToScreenEdge(dir, halfW, halfH);

            Vector2 start = center + localStart;
            Vector2 end = center + localEnd;

            // 注意：LineRenderer（SacredBeamの中身）は start と end の2点を結ぶように絶対座標で描画されるため、
            // パターンをバラけさせるためには、結ぶ線（startからend）自体を平行移動させる必要がある

            Vector2 normal = new Vector2(-dir.y, dir.x);
            float maxOffset = Mathf.Min(halfW, halfH) * 0.8f;
            Vector2 offset = normal * Random.Range(-maxOffset, maxOffset);

            start += offset;
            end += offset;

            float width = Random.Range(0.15f, s3BeamMaxWidth);

            // インスタンスの仮置き場自体は中心にする（LineRendererがstart〜endまで線を描くため）
            GameObject obj = ObjectPoolManager.Instance.GetObject(sacredBeamPrefab, center, Quaternion.identity);
            var beam = obj.GetComponent<SacredBeam>();
            if (beam != null)
            {
                // 手動での破棄を前提としているため長めの生存時間にするか、設定された時間を使用
                beam.Setup(start, end, width, status.Data.attackPower * 2, status);
            }

            activeLasers.Add(obj);
        }
    }

    private static Vector2 ClipToScreenEdge(Vector2 dir, float camW, float camH)
    {
        float tX = dir.x != 0 ? camW / Mathf.Abs(dir.x) : float.MaxValue;
        float tY = dir.y != 0 ? camH / Mathf.Abs(dir.y) : float.MaxValue;
        float t = Mathf.Min(tX, tY);
        return dir.normalized * t;
    }

    private static async UniTaskVoid FadeAndDestroyLasers(List<GameObject> lasers, float fadeDur, System.Threading.CancellationToken token)
    {
        var snapshot = new List<GameObject>(lasers);

        float elapsed = 0f;
        while (elapsed < fadeDur)
        {
            if (token.IsCancellationRequested) break;
            elapsed += Time.deltaTime;
            float alpha = 1f - elapsed / fadeDur;
            foreach (var laser in snapshot)
            {
                if (laser == null) continue;
                var lr = laser.GetComponent<LineRenderer>();
                if (lr != null)
                {
                    Color sc = lr.startColor, ec = lr.endColor;
                    lr.startColor = new Color(sc.r, sc.g, sc.b, alpha);
                    lr.endColor = new Color(ec.r, ec.g, ec.b, alpha);
                }
            }
            await UniTask.Yield(PlayerLoopTiming.Update, token);
        }

        foreach (var laser in snapshot)
            if (laser != null) ObjectPoolManager.Instance.Release(laser);
    }

    private void SpawnCrackEffect(Vector2 pos)
    {
        if (crackEffectPrefab == null) return;
        var go = ObjectPoolManager.Instance.GetObject(crackEffectPrefab, pos, Quaternion.identity);
        FadeThenReturn(go, crackFadeDuration, this.GetCancellationTokenOnDestroy()).Forget();
    }

    private static async UniTaskVoid FadeThenReturn(GameObject go, float dur, CancellationToken token)
    {
        if (go == null) return;
        var sr = go.GetComponent<SpriteRenderer>();
        if (sr == null) { await UniTask.Delay(System.TimeSpan.FromSeconds(dur), cancellationToken: token); go.SetActive(false); return; }

        Color orig = sr.color;
        float t = 0f;
        while (t < dur)
        {
            if (go == null || !go.activeSelf) return;
            t += Time.deltaTime;
            sr.color = new Color(orig.r, orig.g, orig.b, Mathf.Lerp(1f, 0f, t / dur));
            await UniTask.Yield(PlayerLoopTiming.Update, token);
        }
        if (go != null) { sr.color = orig; go.SetActive(false); }
    }

    private async UniTask ExplosionLine(Vector2 start, Vector2 end, int count, CancellationToken token)
    {
        for (int i = 0; i <= count; i++)
        {
            EffectManager.Instance?.PlayEffect(explosionEffect, Vector2.Lerp(start, end, (float)i / count), 1.5f);
            await UniTask.Delay(60, cancellationToken: token);
        }
    }

    private static async UniTask FadeAlpha(GameObject go, float from, float to, float dur, CancellationToken token)
    {
        var sr = go.GetComponent<SpriteRenderer>();

        float elapsed = 0f;
        while (elapsed < dur)
        {
            elapsed += Time.deltaTime;
            float a = Mathf.Lerp(from, to, elapsed / dur);
            if (sr != null) sr.color = new Color(sr.color.r, sr.color.g, sr.color.b, a);
            await UniTask.Yield(PlayerLoopTiming.Update, token);
        }

        if (sr != null) sr.color = new Color(sr.color.r, sr.color.g, sr.color.b, to);
    }

    private GameObject GetOrCreateDarken()
    {
        if (_darkenInstance == null && screenDarkenPrefab != null)
            _darkenInstance = Object.Instantiate(screenDarkenPrefab);
        return _darkenInstance;
    }

    private void SetScreenDarkenInstant(bool active)
    {
        if (active)
        {
            if (_darkenInstance == null && screenDarkenPrefab != null)
                _darkenInstance = Object.Instantiate(screenDarkenPrefab);
            if (_darkenInstance != null) _darkenInstance.SetActive(true);
        }
        else
        {
            if (_darkenInstance != null) _darkenInstance.SetActive(false);
        }
    }

    private static void SetWeaponSprite(GameObject clone, Sprite sprite)
    {
        if (clone == null || sprite == null) return;
        // 子オブジェクトから SpriteRenderer を探して差し替え
        var renderers = clone.GetComponentsInChildren<SpriteRenderer>(includeInactive: true);
        foreach (var r in renderers)
        {
            if (r.gameObject != clone)
            {
                r.sprite = sprite;
                break;
            }
        }
    }
}

public class RAssassinMeleeClone : MonoBehaviour
{
    private RAssassinController _owner;
    private Rigidbody2D _rb;
    private WeaponHitbox _hitbox;
    private float _attackTimer = 0f;
    private const float ATTACK_INTERVAL = 1.0f;
    private const float HITBOX_DURATION = 0.25f;

    public void Initialize(RAssassinController owner)
    {
        _owner = owner;
        _rb = GetComponent<Rigidbody2D>() ?? gameObject.AddComponent<Rigidbody2D>();
        _rb.gravityScale = 0f;
        _hitbox = GetComponentInChildren<WeaponHitbox>();
        if (_hitbox != null) _hitbox.gameObject.SetActive(false);
    }

    private void Update()
    {
        if (_owner == null || _owner._player == null) return;

        Vector2 dir = ((Vector2)_owner._player.position - (Vector2)transform.position).normalized;
        float dist = Vector2.Distance(transform.position, _owner._player.position);

        _rb.linearVelocity = dist > _owner.n3CloneRange ? dir * _owner.n3CloneSpeed : Vector2.zero;

        _attackTimer += Time.deltaTime;
        if (dist <= _owner.n3CloneRange && _attackTimer >= ATTACK_INTERVAL)
        {
            _attackTimer = 0f;
            MeleeAttack().Forget();
        }
    }

    private async UniTaskVoid MeleeAttack()
    {
        if (_hitbox == null) return;
        _hitbox.Initialize((EnemyBaseController)_owner, _owner.n3CloneDamage);
        _hitbox.gameObject.SetActive(true);
        await UniTask.Delay(System.TimeSpan.FromSeconds(HITBOX_DURATION),
                            cancellationToken: this.GetCancellationTokenOnDestroy());
        if (_hitbox != null) _hitbox.gameObject.SetActive(false);
    }
}

public class RAssassinRangedClone : MonoBehaviour
{
    private RAssassinController _owner;
    private Rigidbody2D _rb;
    private float _throwTimer = 0f;
    private const float THROW_INTERVAL = 2.2f;

    public void Initialize(RAssassinController owner)
    {
        _owner = owner;
        _rb = GetComponent<Rigidbody2D>() ?? gameObject.AddComponent<Rigidbody2D>();
        _rb.gravityScale = 0f;
    }

    private void Update()
    {
        if (_owner == null || _owner._player == null) return;

        Vector2 toPlayer = (Vector2)_owner._player.position - (Vector2)transform.position;
        float dist = toPlayer.magnitude;
        float keep = _owner.n3DistantKeep;

        if (dist < keep)
            _rb.linearVelocity = -toPlayer.normalized * _owner.n3CloneSpeed;
        else if (dist > keep + 2f)
            _rb.linearVelocity = toPlayer.normalized * (_owner.n3CloneSpeed * 0.5f);
        else
            _rb.linearVelocity = new Vector2(-toPlayer.normalized.y, toPlayer.normalized.x) * _owner.n3CloneSpeed;

        _throwTimer += Time.deltaTime;
        if (_throwTimer >= THROW_INTERVAL && _owner.swordProjectilePrefab != null)
        {
            _throwTimer = 0f;
            // 分身BはSwordProjectile経由なので EnemyBaseController への OnDamageDealt 通知は行わない
            Vector2 dir = ((Vector2)_owner._player.position - (Vector2)transform.position).normalized;
            BulletPattern.FireLine(_owner.swordProjectilePrefab, transform.position, 1, dir, _owner.n2ThrowSpeed, 0, 10);
        }
    }
}
