using UnityEngine;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using System.Threading;

public class TimerController : EnemyBaseController
{
    [Header("バリアパターン設定")]
    [SerializeField] private BaseBarrierPatternSO normalBarrierPattern;
    [SerializeField] private BaseBarrierPatternSO specialBarrierPattern;
    [SerializeField] private BarrierSettings normalBarrierSettings;
    [SerializeField] private BarrierSettings specialBarrierSettings;

    [Header("バリア設定")]
    [SerializeField] private List<GameObject> normalBarriers;
    [SerializeField] private List<GameObject> specialBarriers;

    [Header("弾プレハブ")]
    [SerializeField] private GameObject timerBulletPrefab;
    [SerializeField] private GameObject trailMarkerPrefab;
    [SerializeField] private GameObject speedZonePrefab;
    [SerializeField] private GameObject secondHandBulletPrefab;

    [Header("エフェクト")]
    [SerializeField] private GameObject reverseEffectPrefab;
    [SerializeField] private GameObject speedEffectPrefab;
    [SerializeField] private GameObject clockEffectPrefab;
    [SerializeField] private GameObject clockFacePrefab;
    [SerializeField] private GameObject clockHandPrefab;

    [Header("N1 設定")]
    [SerializeField] private int n1BulletCount = 12;
    [SerializeField] private float n1FireInterval = 1.8f;
    [SerializeField] private float n1ReverseChance = 0.4f;
    [SerializeField] private int n1MinFireBeforeReverse = 3;
    [SerializeField] private float n1EffectDelay = 0.5f;

    [Header("N2 設定")]
    [SerializeField] private int n2ZoneCount = 3;
    [SerializeField] private float n2ZoneInterval = 3.0f;
    [SerializeField] private float n2BulletInterval = 0.8f;
    [SerializeField] private int n2BulletsPerShot = 4;
    [SerializeField] private float n2BulletSpeed = 5f;

    [Header("N3 設定")]
    [SerializeField] private float n3DashSpeed = 25f;
    [SerializeField] private float n3MarkerSpacing = 0.05f;
    [SerializeField] private int n3WaypointCount = 8;

    [Header("N4 設定")]
    [SerializeField] private int n4BulletCount = 20;
    [SerializeField] private float n4BulletSpeed = 2.5f;
    [SerializeField] private float n4BulletInterval = 0.12f;
    [SerializeField] private float n4PlayerSpeedMult = 0.0f;
    [SerializeField] private float n4EffectDuration = 1.5f;
    [SerializeField] private float n4EffectFreezeDelay = 0.8f;

    [Header("N5 設定")]
    [SerializeField] private int n5BulletsPerBurst = 8;
    [SerializeField] private float n5PlayerSpeedMult = 0.0f;
    [SerializeField] private float n5EffectDuration = 1.5f;
    [SerializeField] private float n5EffectFreezeDelay = 0.8f;

    [Header("S1 設定")]
    [SerializeField] private float s1ClockScale = 8f;
    [SerializeField] private int s1SecondBulletCount = 14;
    [SerializeField] private float s1SecondBulletSpacing = 0.28f;

    [Header("S2 設定")]
    [SerializeField] private int s2SurroundBulletCount = 20;
    [SerializeField] private float s2SurroundRadius = 3.0f;


    private Transform _player;
    private CharacterStatus _playerStatus;

    private readonly List<TimerBullet> _n1Bullets = new List<TimerBullet>();
    private int _currentN1Generation = 0;

    private readonly List<GameObject> _speedZones = new List<GameObject>();

    private readonly List<BulletTrailMarker> _trailMarkers = new List<BulletTrailMarker>();

    private readonly List<TimerBullet> _frozenBullets = new List<TimerBullet>();

    protected override void Start()
    {
        normalPatternMax = 5;
        specialPatternMax = 2;

        base.Start();

        var playerObj = GameObject.FindGameObjectWithTag("Player");
        if (playerObj != null)
        {
            _player = playerObj.transform;
            // CharacterStatusは階層が異なる場合があるため、自身の階層も含めて上から順に取得を試みる
            _playerStatus = playerObj.GetComponent<CharacterStatus>()
                         ?? playerObj.GetComponentInChildren<CharacterStatus>()
                         ?? playerObj.GetComponentInParent<CharacterStatus>();
        }
    }

    protected override Vector3 GetNormalAttackStartPosition(int pattern)
    {
        switch (pattern)
        {
            case 0:
                return Camera.main.ScreenToWorldPoint(
                    new Vector3(Screen.width / 2, Screen.height / 2, Camera.main.nearClipPlane)
                );
            case 1:
                return Camera.main.ScreenToWorldPoint(
                    new Vector3(Screen.width / 2, Screen.height - Screen.height / 4, Camera.main.nearClipPlane)
                );
            case 2:
                return Camera.main.ScreenToWorldPoint(
                    new Vector3(Screen.width / 2, Screen.height - Screen.height / 4, Camera.main.nearClipPlane)
                );
            case 3:
                return Camera.main.ScreenToWorldPoint(
                    new Vector3(Screen.width / 2, Screen.height - Screen.height / 4, Camera.main.nearClipPlane)
                );
            case 4:
                return Camera.main.ScreenToWorldPoint(
                    new Vector3(Screen.width / 2, Screen.height - Screen.height / 4, Camera.main.nearClipPlane)
                );
            default:
                return Camera.main.ScreenToWorldPoint(
                    new Vector3(Screen.width / 2, Screen.height - Screen.height / 4, Camera.main.nearClipPlane)
                );
        }
    }

    protected override Vector3 GetSpecialAttackStartPosition(int pattern)
    {
        return Camera.main.ScreenToWorldPoint(
            new Vector3(Screen.width / 2, Screen.height / 2, Camera.main.nearClipPlane)
        );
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

    protected override int GetNormalAttackInterval(int pattern) => 500;

    protected override async UniTask ExecuteNormalAttack(int pattern)
    {
        var token = this.GetCancellationTokenOnDestroy();
        switch (pattern)
        {
            case 0: await N1_TimeReversal(token); break;
            case 1: await N2_SpeedZones(token); break;
            case 2: await N3_DashTrail(token); break;
            case 3: await N4_SlowAndGeometric(token); break;
            case 4: await N5_TimeFreeze(token); break;
            default: await WaitWithStunCheck(1f, token); break;
        }
    }

    protected override async UniTask ExecuteSpecialAttack(int pattern)
    {
        var token = this.GetCancellationTokenOnDestroy();
        switch (pattern)
        {
            case 0: await S1_GiantClock(token); break;
            case 1: await S2_FreezeSurround(token); break;
            default: await WaitWithStunCheck(1f, token); break;
        }
    }

    private async UniTask N1_TimeReversal(CancellationToken token)
    {
        float halfDuration = normalPhaseDuration / 2f;
        float elapsed = 0f;
        int shotCount = 0;

        while (elapsed < halfDuration)
        {
            _currentN1Generation++;
            int gen = _currentN1Generation;
            var fired = new List<TimerBullet>();

            for (int i = 0; i < n1BulletCount; i++)
            {
                Vector2 dir = Random.insideUnitCircle.normalized;
                float speed = Random.Range(3f, 9f);
                var go = ObjectPoolManager.Instance.GetObject(timerBulletPrefab, transform.position, Quaternion.identity);
                var tb = go.GetComponent<TimerBullet>();
                if (tb != null)
                {
                    tb.Initialize(dir * speed, status.Data.attackPower, gen,
                        minScreenX, maxScreenX, minScreenY, maxScreenY);
                    fired.Add(tb);
                }
            }
            shotCount++;

            await WaitWithStunCheck(n1FireInterval, token);
            elapsed += n1FireInterval;
            if (elapsed >= halfDuration) break;

            bool triggerReverse = (shotCount >= n1MinFireBeforeReverse) && (Random.value < n1ReverseChance);
            if (!triggerReverse) continue;

            if (reverseEffectPrefab != null)
            {
                var eff = ObjectPoolManager.Instance.GetObject(reverseEffectPrefab,
                    transform.position + Vector3.up * 1.5f, Quaternion.identity);
                ObjectPoolManager.Instance.Release(eff, n1EffectDelay + 1.0f);
            }

            await WaitWithStunCheck(n1EffectDelay, token);

            for (int i = fired.Count - 1; i >= 0; i--)
            {
                if (fired[i] != null && fired[i].gameObject.activeSelf)
                    fired[i].StartPlayback();
                await UniTask.Delay(80, cancellationToken: token);
            }

            float returnTime = n1FireInterval * 0.7f;
            await WaitWithStunCheck(returnTime, token);
            elapsed += n1EffectDelay + returnTime;
            shotCount = 0;
        }
    }

    private async UniTask N2_SpeedZones(CancellationToken token)
    {
        float halfDuration = normalPhaseDuration / 2f;
        float elapsed = 0f;
        float bulletTimer = 0f;

        while (elapsed < halfDuration)
        {
            foreach (var z in _speedZones)
                if (z != null) ObjectPoolManager.Instance.Release(z);
            _speedZones.Clear();

            for (int i = 0; i < n2ZoneCount; i++)
            {
                if (speedZonePrefab == null) break;

                bool isAccel = (i % 2 == 0);
                Vector3 pos = RandomScreenPos();
                var go = ObjectPoolManager.Instance.GetObject(speedZonePrefab, pos, Quaternion.identity);
                var zone = go.GetComponent<SpeedZone>();
                if (zone != null)
                {
                    zone.Initialize(isAccel ? 2.0f : 0.4f, isAccel);
                    float scale = Random.Range(2f, 5f);
                    go.transform.localScale = new Vector3(scale, scale, 1f);
                }
                _speedZones.Add(go);
            }

            float intervalElapsed = 0f;
            while (intervalElapsed < n2ZoneInterval)
            {
                bulletTimer += Time.deltaTime;
                intervalElapsed += Time.deltaTime;

                if (bulletTimer >= n2BulletInterval)
                {
                    bulletTimer = 0f;
                    for (int bi = 0; bi < n2BulletsPerShot; bi++)
                    {
                        Vector2 dir = Random.insideUnitCircle.normalized;
                        var go = ObjectPoolManager.Instance.GetObject(timerBulletPrefab, transform.position, Quaternion.identity);
                        var tb = go.GetComponent<TimerBullet>();
                        tb?.Initialize(dir * n2BulletSpeed, status.Data.attackPower, -1,
                            minScreenX, maxScreenX, minScreenY, maxScreenY);
                    }
                }
                await UniTask.Yield(PlayerLoopTiming.Update, token);
            }
            elapsed += n2ZoneInterval;
        }

        foreach (var z in _speedZones)
            if (z != null) ObjectPoolManager.Instance.Release(z);
        _speedZones.Clear();
    }

    private Vector3 RandomScreenPos()
    {
        return new Vector3(
            Random.Range(minScreenX, maxScreenX),
            Random.Range(minScreenY, maxScreenY), 0f);
    }

    private async UniTask N3_DashTrail(CancellationToken token)
    {
        float halfDuration = normalPhaseDuration / 2f;
        float elapsed = 0f;

        while (elapsed < halfDuration)
        {
            if (speedEffectPrefab != null)
            {
                var eff = ObjectPoolManager.Instance.GetObject(speedEffectPrefab, transform.position, Quaternion.identity);
                ObjectPoolManager.Instance.Release(eff, 1.5f);
                await WaitWithStunCheck(1.5f, token);
            }

            var waypoints = GenerateWanderingWaypoints(n3WaypointCount);

            var lineObj = new GameObject("TimerDashLine");
            var lr = lineObj.AddComponent<LineRenderer>();
            lr.positionCount = waypoints.Count + 1;
            var positions = new Vector3[waypoints.Count + 1];
            positions[0] = transform.position;
            for (int i = 0; i < waypoints.Count; i++) positions[i + 1] = waypoints[i];
            lr.SetPositions(positions);
            lr.startWidth = 0.15f;
            lr.endWidth = 0.15f;
            var mat = new Material(Shader.Find("Sprites/Default"));
            lr.material = mat;
            Color warnColor = new Color(1f, 0.5f, 0f, 0.9f);
            lr.startColor = warnColor;
            lr.endColor = warnColor;

            await WaitWithStunCheck(0.8f, token);

            float fadeTime = 0.3f;
            float t = 0f;
            while (t < fadeTime)
            {
                t += Time.deltaTime;
                float a = Mathf.Lerp(0.9f, 0f, t / fadeTime);
                lr.startColor = new Color(1f, 0.5f, 0f, a);
                lr.endColor = lr.startColor;
                await UniTask.Yield(PlayerLoopTiming.Update, token);
            }
            Object.Destroy(lineObj);

            _trailMarkers.Clear();
            Vector3 lastMarkerPos = transform.position;

            // 隙間なく軌跡を描くため、毎フレームの移動距離に応じてマーカーを配置する
            float dashStart = Time.time;
            for (int wi = 0; wi < waypoints.Count; wi++)
            {
                Vector3 wpTarget = waypoints[wi];

                while (Vector2.Distance(transform.position, wpTarget) > 0.4f)
                {

                    Vector2 dir = ((Vector2)wpTarget - (Vector2)transform.position).normalized;
                    rb.linearVelocity = dir * n3DashSpeed;

                    if (Vector3.Distance(transform.position, lastMarkerPos) >= n3MarkerSpacing)
                    {
                        SpawnTrailMarker(transform.position);
                        lastMarkerPos = transform.position;
                    }

                    await UniTask.Yield(PlayerLoopTiming.FixedUpdate, token);
                }
            }
            rb.linearVelocity = Vector2.zero;

            foreach (var marker in _trailMarkers)
                if (marker != null && marker.gameObject.activeSelf)
                    marker.Scatter(1f, 5f);

            _trailMarkers.Clear();

            elapsed += Time.time - dashStart + 2.5f;
            await WaitWithStunCheck(1.0f, token);
        }
    }

    private void SpawnTrailMarker(Vector3 pos)
    {
        if (trailMarkerPrefab == null) return;
        var go = ObjectPoolManager.Instance.GetObject(trailMarkerPrefab, pos, Quaternion.identity);
        var marker = go.GetComponent<BulletTrailMarker>();
        if (marker != null)
        {
            marker.Initialize(status.Data.attackPower);
            _trailMarkers.Add(marker);
        }
    }

    private List<Vector3> GenerateWanderingWaypoints(int count)
    {
        var candidates = new List<Vector3>
        {
            new Vector3(minScreenX, maxScreenY, 0),
            new Vector3(maxScreenX, maxScreenY, 0),
            new Vector3(minScreenX, minScreenY, 0),
            new Vector3(maxScreenX, minScreenY, 0),
            new Vector3(0, maxScreenY, 0),
            new Vector3(0, minScreenY, 0),
            new Vector3(minScreenX, 0, 0),
            new Vector3(maxScreenX, 0, 0),
            new Vector3(minScreenX * 0.5f, maxScreenY * 0.5f, 0),
            new Vector3(maxScreenX * 0.5f, minScreenY * 0.5f, 0),
            new Vector3(minScreenX * 0.75f, maxScreenY * 0.25f, 0),
            new Vector3(maxScreenX * 0.75f, maxScreenY * 0.25f, 0),
            new Vector3(minScreenX * 0.25f, minScreenY * 0.75f, 0),
            new Vector3(maxScreenX * 0.25f, minScreenY * 0.75f, 0),
            new Vector3(minScreenX, maxScreenY * 0.5f, 0),
            new Vector3(maxScreenX, minScreenY * 0.5f, 0),
            new Vector3(0, maxScreenY * 0.75f, 0),
            new Vector3(0, minScreenY * 0.75f, 0),
        };

        for (int i = candidates.Count - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            (candidates[i], candidates[j]) = (candidates[j], candidates[i]);
        }

        var result = new List<Vector3>();
        for (int i = 0; i < Mathf.Min(count, candidates.Count); i++)
            result.Add(candidates[i]);
        return result;
    }

    private async UniTask N4_SlowAndGeometric(CancellationToken token)
    {
        float halfDuration = normalPhaseDuration / 2f;
        float elapsed = 0f;

        while (elapsed < halfDuration)
        {
            if (clockEffectPrefab != null && _player != null)
            {
                var eff = ObjectPoolManager.Instance.GetObject(clockEffectPrefab,
                    _player.position + Vector3.up * 1f, Quaternion.identity);
                ObjectPoolManager.Instance.Release(eff, n4EffectDuration + 0.5f);
            }

            await WaitWithStunCheck(n4EffectFreezeDelay, token);
            _playerStatus?.SetSpeedModifier(n4PlayerSpeedMult);

            await WaitWithStunCheck(n4EffectDuration - n4EffectFreezeDelay, token);

            int geoPattern = Random.Range(0, 5);
            await FireGeometricPattern(geoPattern, token);

            _playerStatus?.SetSpeedModifier(1.0f);

            float attackTime = n4BulletCount * n4BulletInterval + 1.5f;
            elapsed += n4EffectDuration + attackTime + 0.5f;
            await WaitWithStunCheck(1.0f, token);
            await WaitWithStunCheck(1.0f, token);
        }
        _playerStatus?.SetSpeedModifier(1.0f);
    }

    private async UniTask FireGeometricPattern(int pattern, CancellationToken token)
    {
        int atk = status.Data.attackPower;
        switch (pattern)
        {
            case 0: await GeoCircle(token, atk); break;
            case 1: await GeoSpiral(token, atk); break;
            case 2: await GeoStar(token, atk); break;
            case 3: await GeoLissajous(token, atk); break;
            case 4: await GeoFibonacci(token, atk); break;
        }
    }

    private async UniTask GeoCircle(CancellationToken token, int atk)
    {
        for (int i = 0; i < n4BulletCount; i++)
        {
            float angle = i * (360f / n4BulletCount);
            Vector2 dir = new Vector2(Mathf.Cos(angle * Mathf.Deg2Rad), Mathf.Sin(angle * Mathf.Deg2Rad));
            SpawnN4Bullet(dir, atk);
            await WaitWithStunCheck(n4BulletInterval, token);
        }
    }

    private async UniTask GeoSpiral(CancellationToken token, int atk)
    {
        for (int i = 0; i < n4BulletCount; i++)
        {
            float angle = i * (360f / 7f);
            Vector2 dir = new Vector2(Mathf.Cos(angle * Mathf.Deg2Rad), Mathf.Sin(angle * Mathf.Deg2Rad));
            SpawnN4Bullet(dir, atk);
            await WaitWithStunCheck(n4BulletInterval, token);
        }
    }

    private async UniTask GeoStar(CancellationToken token, int atk)
    {
        int points = 5;
        float outerAngleStep = 360f / points;
        float innerAngleStep = outerAngleStep * 0.5f;
        int perStar = n4BulletCount / (points * 2);

        for (int p = 0; p < points; p++)
        {
            float outerAngle = p * outerAngleStep;
            float innerAngle = outerAngle + innerAngleStep;

            for (int j = 0; j < perStar; j++)
            {
                float spread = Random.Range(-10f, 10f);
                SpawnN4Bullet(AngleToDir(outerAngle + spread), atk);
                SpawnN4Bullet(AngleToDir(innerAngle + spread), atk);
                await WaitWithStunCheck(n4BulletInterval * 0.5f, token);
            }
        }
    }

    private async UniTask GeoLissajous(CancellationToken token, int atk)
    {
        for (int i = 0; i < n4BulletCount; i++)
        {
            float t = (float)i / n4BulletCount * Mathf.PI * 2f;
            float x = Mathf.Sin(3f * t);
            float y = Mathf.Sin(2f * t + Mathf.PI * 0.5f);
            SpawnN4Bullet(new Vector2(x, y).normalized, atk);
            await WaitWithStunCheck(n4BulletInterval, token);
        }
    }

    private async UniTask GeoFibonacci(CancellationToken token, int atk)
    {
        float goldenAngle = 137.508f;
        for (int i = 0; i < n4BulletCount; i++)
        {
            float angle = i * goldenAngle;
            Vector2 dir = AngleToDir(angle);
            SpawnN4Bullet(dir, atk);
            await WaitWithStunCheck(n4BulletInterval, token);
        }
    }

    private void SpawnN4Bullet(Vector2 dir, int atk)
    {
        if (timerBulletPrefab == null) return;
        var go = ObjectPoolManager.Instance.GetObject(timerBulletPrefab, transform.position, Quaternion.identity);
        var tb = go.GetComponent<TimerBullet>();
        tb?.Initialize(dir * n4BulletSpeed, atk, -1,
            minScreenX, maxScreenX, minScreenY, maxScreenY);
    }

    private Vector2 AngleToDir(float deg) =>
        new Vector2(Mathf.Cos(deg * Mathf.Deg2Rad), Mathf.Sin(deg * Mathf.Deg2Rad));

    private async UniTask N5_TimeFreeze(CancellationToken token)
    {
        float halfDuration = normalPhaseDuration / 2f;
        float elapsed = 0f;

        while (elapsed < halfDuration)
        {
            if (clockEffectPrefab != null && _player != null)
            {
                var eff = ObjectPoolManager.Instance.GetObject(clockEffectPrefab,
                    _player.position, Quaternion.identity);
                ObjectPoolManager.Instance.Release(eff, n5EffectDuration + 0.5f);
            }

            await WaitWithStunCheck(n5EffectFreezeDelay, token);
            _playerStatus?.SetSpeedModifier(n5PlayerSpeedMult);

            await WaitWithStunCheck(n5EffectDuration - n5EffectFreezeDelay, token);

            // 予測不可能な攻撃を行うため、プレイヤーの反対側へ瞬時移動する
            Vector3 oppositePos = GetOppositeSide();
            rb.MovePosition(oppositePos);

            _frozenBullets.Clear();
            int burstCount = Random.Range(5, 8);
            for (int b = 0; b < burstCount; b++)
            {
                Vector3 burstPos = oppositePos + (Vector3)Random.insideUnitCircle * 3f;
                SpawnFrozenBurst(burstPos, b);
                rb.MovePosition(burstPos);
                await WaitWithStunCheck(0.3f, token);
            }

            _playerStatus?.SetSpeedModifier(1.0f);

            foreach (var tb in _frozenBullets)
                if (tb != null && tb.gameObject.activeSelf)
                    tb.Unfreeze();

            await WaitWithStunCheck(2.5f, token);
            elapsed += 5f;
            _frozenBullets.Clear();
            _frozenBullets.Clear();
        }

        _playerStatus?.SetSpeedModifier(1.0f);
    }

    private void SpawnFrozenBurst(Vector3 origin, int burstIndex)
    {
        if (timerBulletPrefab == null || _player == null) return;

        Vector2 toPlayer = ((Vector2)_player.position - (Vector2)origin).normalized;
        float baseAngle = Mathf.Atan2(toPlayer.y, toPlayer.x) * Mathf.Rad2Deg;

        for (int i = 0; i < n5BulletsPerBurst; i++)
        {
            float spread = ((float)i / n5BulletsPerBurst - 0.5f) * 120f;
            float angle = baseAngle + spread + burstIndex * 15f;
            Vector2 dir = AngleToDir(angle);
            float speed = Random.Range(4f, 8f);

            var go = ObjectPoolManager.Instance.GetObject(timerBulletPrefab, origin, Quaternion.identity);
            var tb = go.GetComponent<TimerBullet>();
            if (tb != null)
            {
                tb.InitializeFrozen(status.Data.attackPower, -2, dir * speed,
                    minScreenX, maxScreenX, minScreenY, maxScreenY);
                _frozenBullets.Add(tb);
            }
        }
    }

    private Vector3 GetOppositeSide()
    {
        if (_player == null) return Vector3.zero;

        float midY = (minScreenY + maxScreenY) * 0.5f;
        float targetY = _player.position.y > midY
            ? Random.Range(minScreenY, midY - 1f)
            : Random.Range(midY + 1f, maxScreenY);
        float targetX = Random.Range(minScreenX * 0.5f, maxScreenX * 0.5f);
        return new Vector3(targetX, targetY, 0f);
    }

    private async UniTask S1_GiantClock(CancellationToken token)
    {
        GameObject clockFace = null;
        SpriteRenderer clockSr = null;
        if (clockFacePrefab != null)
        {
            clockFace = Instantiate(clockFacePrefab, Vector3.zero, Quaternion.identity);
            clockFace.transform.localScale = Vector3.one * s1ClockScale;
            clockSr = clockFace.GetComponent<SpriteRenderer>();
            if (clockSr != null) clockSr.color = new Color(1f, 1f, 1f, 0f);
        }

        float fadeTime = 1.0f;
        float t = 0f;
        while (t < fadeTime)
        {
            t += Time.deltaTime;
            if (clockSr != null)
                clockSr.color = new Color(1f, 1f, 1f, Mathf.Lerp(0f, 0.85f, t / fadeTime));
            await UniTask.Yield(PlayerLoopTiming.Update, token);
        }

        ClockHand hourHand = null, minuteHand = null, secondHand = null;
        if (clockHandPrefab != null)
        {
            var hourGo = Instantiate(clockHandPrefab, Vector3.zero, Quaternion.identity);
            hourHand = hourGo.GetComponent<ClockHand>();
            hourHand?.Initialize(ClockHand.HandType.Hour,
                startAngle: 90f,
                angularSpeed: -8f,
                length: s1ClockScale,
                damage: status.Data.attackPower);

            var minGo = Instantiate(clockHandPrefab, Vector3.zero, Quaternion.identity);
            minuteHand = minGo.GetComponent<ClockHand>();
            minuteHand?.Initialize(ClockHand.HandType.Minute,
                startAngle: 90f,
                angularSpeed: -40f,
                length: s1ClockScale * 1.5f,
                damage: status.Data.attackPower);

            var secGo = Instantiate(clockHandPrefab, Vector3.zero, Quaternion.identity);
            secondHand = secGo.GetComponent<ClockHand>();
            secondHand?.Initialize(ClockHand.HandType.Second,
                startAngle: 90f,
                angularSpeed: -200f,
                length: s1ClockScale * 6f,
                damage: status.Data.attackPower,
                bulletSpacing: s1SecondBulletSpacing,
                bulletCount: s1SecondBulletCount);

            if (secondHandBulletPrefab != null && secondHand != null)
            {
                for (int i = 0; i < s1SecondBulletCount; i++)
                {
                    var bulletGo = ObjectPoolManager.Instance.GetObject(
                        secondHandBulletPrefab, Vector3.zero, Quaternion.identity);
                    // ClockHandが位置を管理するため、独立した物理演算を無効化する
                    var col = bulletGo.GetComponent<Collider2D>();
                    if (col != null) col.enabled = false;
                    var rb2 = bulletGo.GetComponent<Rigidbody2D>();
                    if (rb2 != null) rb2.bodyType = RigidbodyType2D.Kinematic;
                    secondHand.RegisterSecondBullet(bulletGo.transform);
                }
            }
        }

        float halfDuration = specialPhaseDuration / 2f;
        float elapsed = 0f;
        int shotCount = 0;

        while (elapsed < halfDuration)
        {
            _currentN1Generation++;
            var fired = new System.Collections.Generic.List<TimerBullet>();

            for (int i = 0; i < n1BulletCount; i++)
            {
                Vector2 dir = Random.insideUnitCircle.normalized;
                float speed = Random.Range(3f, 9f);
                var go = ObjectPoolManager.Instance.GetObject(timerBulletPrefab, transform.position, Quaternion.identity);
                var tb = go.GetComponent<TimerBullet>();
                if (tb != null)
                {
                    tb.Initialize(dir * speed, status.Data.attackPower, _currentN1Generation,
                        minScreenX, maxScreenX, minScreenY, maxScreenY);
                    fired.Add(tb);
                }
            }
            shotCount++;

            await WaitWithStunCheck(n1FireInterval, token);
            elapsed += n1FireInterval;
            if (elapsed >= halfDuration) break;

            bool triggerReverse = (shotCount >= n1MinFireBeforeReverse) && (Random.value < n1ReverseChance);
            if (!triggerReverse) continue;

            if (reverseEffectPrefab != null)
            {
                var eff = ObjectPoolManager.Instance.GetObject(reverseEffectPrefab,
                    transform.position + Vector3.up * 1.5f, Quaternion.identity);
                ObjectPoolManager.Instance.Release(eff, n1EffectDelay + 1.0f);
            }

            hourHand?.Reverse();
            minuteHand?.Reverse();
            secondHand?.Reverse();

            await WaitWithStunCheck(n1EffectDelay, token);

            for (int i = fired.Count - 1; i >= 0; i--)
            {
                if (fired[i] != null && fired[i].gameObject.activeSelf)
                    fired[i].StartPlayback();
                await UniTask.Delay(80, cancellationToken: token);
            }

            float returnTime = n1FireInterval * 0.7f;
            await WaitWithStunCheck(returnTime, token);
            elapsed += n1EffectDelay + returnTime;
            shotCount = 0;
        }

        t = 0f; fadeTime = 0.8f;
        while (t < fadeTime)
        {
            t += Time.deltaTime;
            if (clockSr != null)
                clockSr.color = new Color(1f, 1f, 1f, Mathf.Lerp(0.85f, 0f, t / fadeTime));
            await UniTask.Yield(PlayerLoopTiming.Update, token);
        }

        if (clockFace != null) Object.Destroy(clockFace);
        if (hourHand != null) Object.Destroy(hourHand.gameObject);
        if (minuteHand != null) Object.Destroy(minuteHand.gameObject);
        if (secondHand != null)
        {
            foreach (Transform bt in secondHand.GetComponentsInChildren<Transform>())
            {
                if (bt != secondHand.transform)
                    ObjectPoolManager.Instance.Release(bt.gameObject);
            }
            Object.Destroy(secondHand.gameObject);
        }
    }

    private async UniTask S2_FreezeSurround(CancellationToken token)
    {
        if (clockEffectPrefab != null && _player != null)
        {
            var eff = ObjectPoolManager.Instance.GetObject(clockEffectPrefab,
                _player.position, Quaternion.identity);
            ObjectPoolManager.Instance.Release(eff, n5EffectDuration + 0.5f);
        }

        await WaitWithStunCheck(n5EffectFreezeDelay, token);
        _playerStatus?.SetSpeedModifier(0f);
        await WaitWithStunCheck(n5EffectDuration - n5EffectFreezeDelay, token);

        Vector3 oppositePos = GetOppositeSide();
        rb.MovePosition(oppositePos);

        _frozenBullets.Clear();
        int burstCount = Random.Range(5, 8);
        for (int b = 0; b < burstCount; b++)
        {
            Vector3 burstPos = oppositePos + (Vector3)Random.insideUnitCircle * 3f;
            SpawnFrozenBurst(burstPos, b);
            rb.MovePosition(burstPos);
            await WaitWithStunCheck(0.3f, token);
        }

        var surroundBullets = new System.Collections.Generic.List<TimerBullet>();
        if (timerBulletPrefab != null && _player != null)
        {
            Vector3 playerPos = _player.position;
            float angleStep = 360f / s2SurroundBulletCount;

            for (int i = 0; i < s2SurroundBulletCount; i++)
            {
                float angle = i * angleStep;
                Vector3 offset = new Vector3(
                    Mathf.Cos(angle * Mathf.Deg2Rad),
                    Mathf.Sin(angle * Mathf.Deg2Rad), 0f) * s2SurroundRadius;

                var go = ObjectPoolManager.Instance.GetObject(timerBulletPrefab,
                    playerPos + offset, Quaternion.identity);
                var tb = go.GetComponent<TimerBullet>();
                if (tb != null)
                {
                    Vector2 toPlayer = ((Vector2)playerPos - (Vector2)(playerPos + offset)).normalized;
                    float speed = Random.Range(4f, 7f);
                    tb.InitializeFrozen(status.Data.attackPower, -3, toPlayer * speed,
                        minScreenX, maxScreenX, minScreenY, maxScreenY);
                    surroundBullets.Add(tb);
                }
                await UniTask.Delay(60, cancellationToken: token);
            }
        }

        _playerStatus?.SetSpeedModifier(1.0f);

        foreach (var tb in _frozenBullets)
            if (tb != null && tb.gameObject.activeSelf) tb.Unfreeze();
        foreach (var tb in surroundBullets)
            if (tb != null && tb.gameObject.activeSelf) tb.Unfreeze();

        _frozenBullets.Clear();

        await WaitWithStunCheck(3f, token);
        _playerStatus?.SetSpeedModifier(1.0f);
    }
}
