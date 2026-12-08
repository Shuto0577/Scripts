using UnityEngine;
using Cysharp.Threading.Tasks;
using System.Collections.Generic;
using Random = UnityEngine.Random;

public class ExperimentController : EnemyBaseController
{
    [Header("弾設定")]
    [SerializeField] private GameObject bulletPrefab;

    [Header("エフェクト")]
    [SerializeField] private GameObject roarEffectPrefab;

    [Header("腕設定")]
    [SerializeField] private ExperimentArmIK leftArm;
    [SerializeField] private ExperimentArmIK rightArm;

    [Header("攻撃設定")]
    [SerializeField] private int minCircleCount = 12;
    [SerializeField] private int maxCircleCount = 24;
    [SerializeField] private float circleSpeed = 6f;
    [SerializeField] private int minRoarRepeat = 3;
    [SerializeField] private int maxRoarRepeat = 6;
    [SerializeField] private float roarInterval = 0.4f;
    [SerializeField] private float sweepDuration = 0.5f;
    [SerializeField] private float punchWindupDuration = 0.35f;
    [SerializeField] private float punchDuration = 0.25f;
    [SerializeField] private int splashBulletCount = 12;

    [Header("インターバル設定")]
    [SerializeField] private int defaultInterval = 1500;
    [SerializeField] private int shortInterval = 500;

    [Header("バリア設定")]
    [SerializeField] private List<GameObject> normalBarriers;
    [SerializeField] private List<GameObject> specialBarriers;

    [Header("バリアデータ")]
    [SerializeField] private BaseBarrierPatternSO noneBarrierPattern;
    [SerializeField] private BaseBarrierPatternSO wallBarrierPattern;
    [SerializeField] private BaseBarrierPatternSO specialBarrierPattern;
    [SerializeField] private BarrierSettings noneBarrierSettings;
    [SerializeField] private BarrierSettings wallBarrierSettings;
    [SerializeField] private BarrierSettings specialBarrierSettings;

    [Header("N2設定")]
    [SerializeField] private float n2MinWaitSec = 2f;
    [SerializeField] private float n2MaxWaitSec = 4f;
    [SerializeField] private float n2GrabDuration = 0.4f;
    [SerializeField] private float n2ThrowSpeed = 18f;
    [SerializeField] private int n2SplashBulletCount = 20;
    [SerializeField] private float n2SplashSpeed = 10f;

    [Header("N3設定 (酸吐き)")]
    [SerializeField] private GameObject acidBulletPrefab;
    [SerializeField] private Transform firePoint;
    [SerializeField] private int minAcidSpitCount = 3;
    [SerializeField] private int maxAcidSpitCount = 6;
    [SerializeField] private float acidSpitInterval = 0.2f;
    [SerializeField] private float acidPhaseWaitSec = 2f;
    [SerializeField] private float acidSpeed = 10f;

    [Header("N4設定 (子供生成)")]
    [SerializeField] private GameObject childPrefab;
    [SerializeField] private Transform childSpawnPoint;
    [SerializeField] private float minChildSpawnInterval = 1f;
    [SerializeField] private float maxChildSpawnInterval = 3f;

    [Header("N5設定 (吸い込み)")]
    [SerializeField] private float minSuctionBulletSpeed = 3f;
    [SerializeField] private float maxSuctionBulletSpeed = 8f;
    [SerializeField] private float suctionBulletSpawnInterval = 0.2f;
    [SerializeField] private float playerSuctionForce = 3f;

    [Header("S1設定 (指レーザー)")]
    [SerializeField] private GameObject s1LaserPrefab;
    [SerializeField] private GameObject s1LaserStartEffect;
    [SerializeField] private GameObject s1HitBulletPrefab;
    [SerializeField] private EffectDataSO s1LaserHitEffect;
    [SerializeField] private float s1BulletSpawnInterval = 0.5f;
    [SerializeField] private float s1SplashSpeed = 8f;
    [SerializeField] private Transform[] fingerTips;
    [SerializeField] private float s1SweepSpeed = 60f;
    [SerializeField] private float s1MinAngle = -60f;
    [SerializeField] private float s1MaxAngle = 60f;

    [Header("S2設定 (這いずり突進)")]
    [SerializeField] private float s2RetreatDuration = 1.5f;
    [SerializeField] private float s2PeekDuration = 2.0f;
    [SerializeField] private float s2ChargeSpeed = 15f;
    [SerializeField] private float s2CrawlReach = 4f;
    [SerializeField] private float s2CrawlStepDuration = 0.3f;
    [SerializeField][Range(0f, 1f)] private float s2RoarChance = 0.5f;
    [SerializeField] private WeaponHitbox bodyHitbox;

    [Header("S3設定 (陣形子供攻撃)")]
    [SerializeField] private float s3ChargeDelay = 10.0f;
    [SerializeField] private int s3ChildCount = 20;
    [SerializeField] private float s3SpawnInterval = 0.1f;
    [SerializeField] private float s3FormationMoveSpeed = 2f;

    private ContactFilter2D _wallFilter;

    private int _lastSubAttack = -1;
    private int _currentInterval;

    private Transform _player;

    [Header("当たり判定")]
    [SerializeField] private WeaponHitbox leftArmHitbox;
    [SerializeField] private WeaponHitbox rightArmHitbox;

    [Header("サウンド")]
    [SerializeField] private AudioClip aimSound;

    protected override void Awake()
    {
        base.Awake();

        _wallFilter = new ContactFilter2D();
        _wallFilter.SetLayerMask(LayerMask.GetMask("EdgeWall", "Barrier", "Default"));
        _wallFilter.useTriggers = false;
    }

    protected override void Start()
    {
        normalPatternMax = 5;
        specialPatternMax = 3;

        base.Start();

        var playerObj = GameObject.FindGameObjectWithTag("Player");
        if (playerObj != null) _player = playerObj.transform;

        // Inspector未設定の場合、子から自動取得するため
        var arms = GetComponentsInChildren<ExperimentArmIK>();
        foreach (var arm in arms)
        {
            if (arm.gameObject.name.Contains("Left") || arm.gameObject.name.Contains("left"))
            {
                if (leftArm == null) leftArm = arm;
            }
            else if (arm.gameObject.name.Contains("Right") || arm.gameObject.name.Contains("right"))
            {
                if (rightArm == null) rightArm = arm;
            }
        }

        _currentInterval = defaultInterval;

        SetArmHitbox(leftArmHitbox, false, 0);
        SetArmHitbox(rightArmHitbox, false, 0);
        SetBodyHitbox(false, 0);
    }


    protected override Vector3 GetNormalAttackStartPosition(int pattern)
    {
        // 巨大なので移動させないため、画面下部中央に固定する
        return Camera.main.ScreenToWorldPoint(
            new Vector3(Screen.width * 0.5f, Screen.height * 0.6f, Camera.main.nearClipPlane));
    }

    protected override Vector3 GetSpecialAttackStartPosition(int pattern)
    {
        return GetNormalAttackStartPosition(pattern);
    }

    protected override async UniTask ExecuteNormalAttack(int pattern)
    {
        var token = this.GetCancellationTokenOnDestroy();

        if (pattern == 1)
        {
            await N2_BarrierGrabAttack();
            _currentInterval = defaultInterval;
            return;
        }
        else if (pattern == 2)
        {
            await N3_AcidSpitAttack();
            _currentInterval = defaultInterval;
            return;
        }
        else if (pattern == 3)
        {
            await N4_SpawnChildrenAttack();
            _currentInterval = defaultInterval;
            return;
        }
        else if (pattern == 4)
        {
            await N5_SuctionAttack();
            _currentInterval = defaultInterval;
            return;
        }

        int sub = Random.Range(0, 3);

        // 連続同一攻撃で短縮するため
        if (sub == _lastSubAttack)
            _currentInterval = shortInterval;
        else
            _currentInterval = defaultInterval;
        _lastSubAttack = sub;

        switch (sub)
        {
            case 0:
                int sweepCombo = Random.Range(1, 4);
                bool sweepUseLeft = Random.value < 0.5f;
                for (int i = 0; i < sweepCombo; i++)
                {
                    await N1a_Sweep(sweepUseLeft);
                    sweepUseLeft = !sweepUseLeft;
                    if (i < sweepCombo - 1) await WaitWithStunCheck(0.15f, token);
                }
                break;
            case 1:
                int punchCombo = Random.Range(1, 5);
                bool punchUseLeft = Random.value < 0.5f;
                for (int i = 0; i < punchCombo; i++)
                {
                    await N1b_Punch(punchUseLeft);
                    punchUseLeft = !punchUseLeft;
                    if (i < punchCombo - 1) await WaitWithStunCheck(0.15f, token);
                }
                break;
            case 2:
                await N1c_Roar();
                break;
        }
    }

    protected override async UniTask ExecuteSpecialAttack(int pattern)
    {
        switch (pattern)
        {
            case 0:
                await S1_FingerLasers();
                break;
            case 1:
                await S2_CrawlingCharge();
                break;
            case 2:
                await S3_FormationChildren();
                break;
        }
    }

    protected override int GetNormalAttackInterval(int pattern)
    {
        return _currentInterval;
    }

    protected override List<GameObject> GetBarrierPrefabs(int pattern, bool isSpecial)
    {
        return isSpecial ? specialBarriers : normalBarriers;
    }

    protected override IBarrierPattern GetBarrierPattern(int pattern, bool isSpecial)
    {
        if (isSpecial) return specialBarrierPattern;

        if (pattern == 1)
        {
            return wallBarrierPattern; // N2攻撃時にバリア生成するため
        }
        return noneBarrierPattern;
    }

    protected override BarrierSettings GetBarrierSettings(int pattern, bool isSpecial)
    {
        if (isSpecial) return specialBarrierSettings;

        if (pattern == 1)
        {
            return wallBarrierSettings;
        }
        return noneBarrierSettings;
    }

    protected override Vector3 GetBarrierSpawnPosition(int pattern, bool isSpecial)
    {
        return transform.position;
    }

    protected override Quaternion GetBarrierSpawnRotation(int pattern, bool isSpecial)
    {
        return Quaternion.identity;
    }

    private async UniTask N1a_Sweep(bool useLeft)
    {
        if (_player == null) return;

        var token = this.GetCancellationTokenOnDestroy();

        var arm = useLeft ? leftArm : rightArm;
        var hitbox = useLeft ? leftArmHitbox : rightArmHitbox;

        if (arm == null || arm.ikTarget == null)
        {
            Debug.LogWarning("[Experiment] N1a_Sweep: arm または ikTarget が null");
            return;
        }

        Vector3 originalLocalPos = arm.transform.localPosition;
        Vector3 shoulderPos = arm.shoulder != null ? arm.shoulder.position : arm.transform.position;
        float sweepHalfAngle = 80f;


        // パターンの抽選: true=外から内への薙ぎ払い, false=内から外への薙ぎ払い（バックハンド）
        bool isOutsideToInside = Random.value > 0.5f;

        Vector2 toPlayer2D = (Vector2)_player.position - (Vector2)shoulderPos;
        float angleToPlayer0 = Mathf.Atan2(toPlayer2D.y, toPlayer2D.x) * Mathf.Rad2Deg;

        float lateralSign = useLeft ? -1f : 1f;
        // 内から外へのバックハンドの場合は、逆に「内側（胸の前）」に振りかぶる必要がある
        if (!isOutsideToInside) lateralSign = -lateralSign;

        Vector3 lateralDir = new Vector3(Mathf.Cos((angleToPlayer0 + 90f) * Mathf.Deg2Rad), Mathf.Sin((angleToPlayer0 + 90f) * Mathf.Deg2Rad), 0f) * lateralSign;
        float lateralLeanDist = arm.totalArmLength * 0.25f;

        Vector3 lateralOffsetLocal = arm.transform.parent != null
            ? arm.transform.parent.InverseTransformDirection(lateralDir * lateralLeanDist)
            : lateralDir * lateralLeanDist;

        Vector3 windupLocalPos = originalLocalPos + lateralOffsetLocal * 0.8f;

        float windupAngle;
        if (isOutsideToInside)
        {
            windupAngle = useLeft ? (angleToPlayer0 + sweepHalfAngle + 35f) : (angleToPlayer0 - sweepHalfAngle - 35f);
        }
        else
        {
            windupAngle = useLeft ? (angleToPlayer0 - sweepHalfAngle - 35f) : (angleToPlayer0 + sweepHalfAngle + 35f);
        }

        Vector3 windupIKPos = arm.shoulder.position + new Vector3(
            Mathf.Cos(windupAngle * Mathf.Deg2Rad),
            Mathf.Sin(windupAngle * Mathf.Deg2Rad), 0f) * (arm.totalArmLength * 0.6f);

        float windupDur = punchWindupDuration;
        await UniTask.WhenAll(
            arm.MoveTargetTo(windupIKPos, windupDur, token),
            MoveArmRootTo(arm, windupLocalPos, windupDur, token));

        // ★重要：振りかぶり中にプレイヤーが移動しているため、ここでプレイヤー位置を再取得して狙いを定め直す
        shoulderPos = arm.shoulder != null ? arm.shoulder.position : arm.transform.position;
        toPlayer2D = (Vector2)_player.position - (Vector2)shoulderPos;
        float distToPlayer = toPlayer2D.magnitude;
        Vector3 forwardDir = new Vector3(toPlayer2D.normalized.x, toPlayer2D.normalized.y, 0f);

        float requiredExtension = Mathf.Max(0f, distToPlayer - arm.totalArmLength + 1.0f);

        float forwardLeanDist = Mathf.Clamp(requiredExtension * 1.5f, 1.0f, arm.totalArmLength * 0.75f);

        Vector3 forwardOffsetLocal = arm.transform.parent != null
            ? arm.transform.parent.InverseTransformDirection(forwardDir * forwardLeanDist)
            : forwardDir * forwardLeanDist;

        Vector3 attackLocalPos = originalLocalPos + forwardOffsetLocal - (lateralOffsetLocal * 0.3f);

        Vector3 attackWorldPos = arm.transform.parent != null ? arm.transform.parent.TransformPoint(attackLocalPos) : attackLocalPos;
        Vector3 shoulderAttackWorldPos = shoulderPos + (attackWorldPos - arm.transform.position);
        float newDistToPlayer = Vector2.Distance(shoulderAttackWorldPos, _player.position);

        float sweepRadius = Mathf.Clamp(newDistToPlayer, 1f, arm.totalArmLength * 0.95f);

        Vector2 newToPlayer2D = (Vector2)_player.position - (Vector2)shoulderAttackWorldPos;
        float newAngleToPlayer = Mathf.Atan2(newToPlayer2D.y, newToPlayer2D.x) * Mathf.Rad2Deg;

        float sweepFromAngle, sweepToAngle;
        if (isOutsideToInside)
        {
            // 外から内へ（デフォルトの薙ぎ払い）：プレイヤーを通り越して深く振り切る
            sweepFromAngle = useLeft ? (newAngleToPlayer + sweepHalfAngle + 10f) : (newAngleToPlayer - sweepHalfAngle - 10f);
            sweepToAngle = useLeft ? (newAngleToPlayer - 90f) : (newAngleToPlayer + 90f);
        }
        else
        {
            // 内から外へ（バックハンド）：逆の軌道
            sweepFromAngle = useLeft ? (newAngleToPlayer - sweepHalfAngle - 10f) : (newAngleToPlayer + sweepHalfAngle + 10f);
            sweepToAngle = useLeft ? (newAngleToPlayer + 90f) : (newAngleToPlayer - 90f);
        }

        float shoulderPushDur = 0.15f;
        float endRadius = arm.totalArmLength * 0.4f; // スイープ終わりは少し腕を引き戻すため

        SetArmHitbox(hitbox, true, status.Data.attackPower);
        await UniTask.WhenAll(
            arm.SweepArc(sweepFromAngle, sweepToAngle, sweepRadius, endRadius, sweepDuration, token),
            MoveArmRootTo(arm, attackLocalPos, shoulderPushDur, token));
        SetArmHitbox(hitbox, false, 0);

        float returnDur = 0.25f;
        await UniTask.WhenAll(
            arm.ReturnToRest(returnDur, token),
            MoveArmRootTo(arm, originalLocalPos, returnDur, token));
    }

    private async UniTask N1b_Punch(bool useLeft)
    {
        if (_player == null) return;

        var token = this.GetCancellationTokenOnDestroy();

        var arm = useLeft ? leftArm : rightArm;
        var hitbox = useLeft ? leftArmHitbox : rightArmHitbox;

        if (arm == null || arm.ikTarget == null)
        {
            Debug.LogWarning("[Experiment] N1b_Punch: arm または ikTarget が null");
            return;
        }

        Vector3 originalLocalPos = arm.transform.localPosition;
        Vector3 shoulderPos = arm.shoulder != null ? arm.shoulder.position : arm.transform.position;
        Vector2 punchDir = (_player.position - shoulderPos).normalized;

        const float maxPunchRange = 50f;
        RaycastHit2D[] hits = Physics2D.RaycastAll(shoulderPos, punchDir, maxPunchRange, _wallFilter.layerMask);
        RaycastHit2D validHit = default;
        foreach (var h in hits)
        {
            if (h.collider != null)
            {
                // 自分自身や子オブジェクトを無視するため
                if (h.collider.transform.IsChildOf(this.transform)) continue;

                // 上の壁（法線が下向き）を確実に無視するため
                if (h.normal.y < -0.5f) continue;
                // 肩より高い位置も無視するため
                if (h.point.y > shoulderPos.y - 2f) continue;

                validHit = h;
                break;
            }
        }

        Vector3 wallPoint = validHit.collider != null ? (Vector3)validHit.point : shoulderPos + (Vector3)(punchDir * arm.totalArmLength * 1.5f);
        Vector2 wallNormal = validHit.collider != null ? validHit.normal : -punchDir;

        float distToWall = Vector3.Distance(shoulderPos, wallPoint);
        float leanFwd = Mathf.Max(0f, distToWall - arm.totalArmLength + 0.2f);
        Vector3 leanDir = (wallPoint - shoulderPos).normalized;
        Vector3 leanOffsetLocal = arm.transform.parent != null
            ? arm.transform.parent.InverseTransformDirection(leanDir * leanFwd)
            : leanDir * leanFwd;
        Vector3 backLocalPos = originalLocalPos - arm.transform.parent.InverseTransformDirection(leanDir * 0.5f);
        Vector3 forwardLocalPos = originalLocalPos + leanOffsetLocal;

        // IK反転防止のため打つ方向に対して垂直に引く
        Vector2 perp = new Vector2(-punchDir.y, punchDir.x);
        float perpSign = useLeft ? 1f : -1f;
        Vector3 windupIKPos = shoulderPos + (Vector3)(perp * perpSign * arm.totalArmLength * 0.6f);

        await UniTask.WhenAll(
            arm.MoveTargetTo(windupIKPos, punchWindupDuration, token),
            MoveArmRootTo(arm, backLocalPos, punchWindupDuration, token));

        SetArmHitbox(hitbox, true, status.Data.attackPower);
        await UniTask.WhenAll(
            arm.MoveTargetTo(wallPoint, punchDuration, token),
            MoveArmRootTo(arm, forwardLocalPos, punchDuration, token));
        SetArmHitbox(hitbox, false, 0);

        if (bulletPrefab != null && validHit.collider != null)
        {
            if (wallNormal == Vector2.zero) wallNormal = -punchDir;
            BulletPattern.FireGravitySpread(
                bulletPrefab, wallPoint, wallNormal,
                splashBulletCount, 1f, 60f, 10f,
                status.Data.attackPower,
                onSpawn: (obj) =>
                {
                    var bullet = obj.GetComponent<BulletBase>();
                    if (bullet != null) { bullet.useGravity = true; bullet.ApplyPhysicsSetting(); }
                });
        }

        await UniTask.WhenAll(
            arm.ReturnToRest(0.5f, token),
            MoveArmRootTo(arm, originalLocalPos, 0.5f, token));
    }

    private async UniTask N1c_Roar()
    {
        var token = this.GetCancellationTokenOnDestroy();

        int currentRoarRepeat = Random.Range(minRoarRepeat, maxRoarRepeat + 1);

        for (int i = 0; i < currentRoarRepeat; i++)
        {
            if (roarEffectPrefab != null)
            {
                var efx = ObjectPoolManager.Instance.GetObject(
                    roarEffectPrefab, transform.position, Quaternion.identity);
            }

            if (bulletPrefab != null)
            {
                int currentCircleCount = Random.Range(minCircleCount, maxCircleCount + 1);
                BulletPattern.FireCircle(
                    bulletPrefab,
                    transform.position,
                    currentCircleCount,
                    circleSpeed,
                    status.Data.attackPower);
            }

            if (i < currentRoarRepeat - 1)
            {
                await WaitWithStunCheck(roarInterval, token);
            }
        }
    }

    private async UniTask N2_BarrierGrabAttack()
    {
        if (_player == null) return;

        var token = this.GetCancellationTokenOnDestroy();

        // 攻撃開始時に1回だけ自動生成されるため、ここでは生成しない。

        float waitSec = Random.Range(n2MinWaitSec, n2MaxWaitSec);
        await WaitWithStunCheck(waitSec, token);

        // BarrierManager.ActiveBarriers から実際の生成バリアを参照する
        GameObject targetBarrier = null;
        {
            float minDist = float.MaxValue;
            var barriers = barrierManager?.ActiveBarriers;
            if (barriers != null)
            {
                foreach (var b in barriers)
                {
                    if (b == null) continue;
                    float dist = Vector2.Distance(b.transform.position, transform.position);
                    if (dist < minDist)
                    {
                        minDist = dist;
                        targetBarrier = b;
                    }
                }
            }
        }

        Vector3 grabWorldPos = targetBarrier != null
            ? targetBarrier.transform.position
            : Camera.main.ScreenToWorldPoint(
                new Vector3(Screen.width * 0.5f, Screen.height * 0.7f, Camera.main.nearClipPlane));

        bool useLeft = grabWorldPos.x < transform.position.x;
        var arm = useLeft ? leftArm : rightArm;
        var hitbox = useLeft ? leftArmHitbox : rightArmHitbox;

        if (arm == null || arm.ikTarget == null)
        {
            return;
        }

        Vector3 originalLocalPos = arm.transform.localPosition;

        await UniTask.WhenAll(
            arm.MoveTargetTo(grabWorldPos, n2GrabDuration, token),
            MoveArmRootTo(arm, originalLocalPos, n2GrabDuration, token));

        GameObject fakeBarrier = null;
        if (targetBarrier != null)
        {
            // 列から掴んだバリアを消さないと無から取り出したように見えるため、
            fakeBarrier = Instantiate(targetBarrier, arm.ikTarget.position, Quaternion.identity, arm.ikTarget);
            fakeBarrier.transform.localPosition = Vector3.zero;

            Destroy(targetBarrier);
        }

        bool doThrow = Random.value > 0.5f;

        Vector2 shoulderPos2D = arm.shoulder != null
            ? (Vector2)arm.shoulder.position
            : (Vector2)arm.transform.position;
        Vector2 toPlayer2D = (Vector2)_player.position - shoulderPos2D;
        float angleToPlayer = Mathf.Atan2(toPlayer2D.y, toPlayer2D.x) * Mathf.Rad2Deg;

        if (doThrow)
        {
            // 掴んで後ろに振りかぶってから投げる。振り子動作の頂点あたりで投げる。
            float sweepHalfAngle = 80f;
            float sweepWindupAngle = useLeft ? (angleToPlayer + sweepHalfAngle + 20f) : (angleToPlayer - sweepHalfAngle - 20f);
            float sweepToAngle = useLeft ? (angleToPlayer - 80f) : (angleToPlayer + 80f);
            float sweepRadius = arm.totalArmLength * 0.85f;

            await arm.SweepArc(angleToPlayer, sweepWindupAngle, sweepRadius, sweepRadius, 0.3f, token);

            var sweepTask = arm.SweepArc(sweepWindupAngle, sweepToAngle, sweepRadius, sweepRadius * 0.55f, sweepDuration, token);

            await UniTask.Delay(System.TimeSpan.FromSeconds(sweepDuration * 0.4f), cancellationToken: token);

            if (fakeBarrier != null)
            {
                fakeBarrier.transform.SetParent(null);
                var rb2d = fakeBarrier.GetComponent<Rigidbody2D>();
                if (rb2d == null) rb2d = fakeBarrier.AddComponent<Rigidbody2D>();
                rb2d.gravityScale = 0.5f;
                Vector2 throwDir = ((Vector2)_player.position - (Vector2)fakeBarrier.transform.position).normalized;
                rb2d.linearVelocity = throwDir * n2ThrowSpeed;

                var cols = fakeBarrier.GetComponentsInChildren<Collider2D>();
                foreach (var c in cols) c.isTrigger = true;

                var hitboxObj = fakeBarrier.AddComponent<WeaponHitbox>();
                hitboxObj.Initialize(this, status.Data.attackPower);
                var field = typeof(WeaponHitbox).GetField("playerLayer", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                if (field != null) field.SetValue(hitboxObj, (LayerMask)LayerMask.GetMask("Player"));

                Destroy(fakeBarrier, 5f);
            }

            await sweepTask;
        }
        else
        {
            Vector3 frontPos = transform.position + new Vector3(useLeft ? -1f : 1f, 1f, 0f);
            await arm.MoveTargetTo(frontPos, 0.4f, token);

            // 握るアニメーションや砕く音を入れるための待機
            await UniTask.Delay(1000, cancellationToken: token);

            if (fakeBarrier != null) Destroy(fakeBarrier);

            // その後、外から内の軌道で薙ぎ払いをして、振り子動作の頂点あたりで破片を投げる。
            float sweepHalfAngle = 80f;
            float sweepFromAngle = useLeft ? (angleToPlayer - sweepHalfAngle) : (angleToPlayer + sweepHalfAngle);
            float sweepToAngle = useLeft ? (angleToPlayer + sweepHalfAngle) : (angleToPlayer - sweepHalfAngle);
            float sweepRadius = arm.totalArmLength * 0.85f;

            await arm.MoveTargetTo(shoulderPos2D + new Vector2(Mathf.Cos(sweepFromAngle * Mathf.Deg2Rad), Mathf.Sin(sweepFromAngle * Mathf.Deg2Rad)) * sweepRadius, 0.2f, token);

            var sweepTask = arm.SweepArc(sweepFromAngle, sweepToAngle, sweepRadius, sweepRadius * 0.55f, sweepDuration, token);

            await UniTask.Delay(System.TimeSpan.FromSeconds(sweepDuration * 0.4f), cancellationToken: token);

            if (bulletPrefab != null)
            {
                Vector3 currentHandPos = arm.ikTarget.position;
                Vector2 splashDir = ((Vector2)_player.position - (Vector2)currentHandPos).normalized;
                BulletPattern.FireGravitySpread(
                    bulletPrefab, currentHandPos, splashDir,
                    n2SplashBulletCount, n2SplashSpeed, 130f, n2SplashSpeed,
                    status.Data.attackPower,
                    (obj) =>
                    {
                        var bullet = obj.GetComponent<BulletBase>();
                        if (bullet != null) { bullet.useGravity = true; bullet.ApplyPhysicsSetting(); }
                    });
            }

            await sweepTask;
        }

        float returnDur = 0.35f;
        await UniTask.WhenAll(
            arm.ReturnToRest(returnDur, token),
            MoveArmRootTo(arm, originalLocalPos, returnDur, token));
    }

    private async UniTask N3_AcidSpitAttack()
    {
        var token = this.GetCancellationTokenOnDestroy();
        if (_player == null || acidBulletPrefab == null) return;

        Transform spitPoint = firePoint != null ? firePoint : transform;

        int phaseCount = 2;
        for (int p = 0; p < phaseCount; p++)
        {
            int spitCount = Random.Range(minAcidSpitCount, maxAcidSpitCount + 1);

            for (int i = 0; i < spitCount; i++)
            {
                if (_player == null) break;

                Vector2 dir = ((Vector2)_player.position - (Vector2)spitPoint.position).normalized;
                var obj = ObjectPoolManager.Instance.GetObject(acidBulletPrefab, spitPoint.position, Quaternion.identity);
                if (obj != null)
                {
                    var bullet = obj.GetComponent<ExperimentAcidBullet>();
                    if (bullet != null)
                    {
                        bool burstAtTarget = Random.value < 0.3f;
                        if (burstAtTarget)
                        {
                            bullet.InitializeWithTarget(status.Data.attackPower, _player.position, acidSpeed);
                        }
                        else
                        {
                            bullet.Initialize(dir, acidSpeed, status.Data.attackPower);
                            bullet.useGravity = false;
                        }
                    }
                }

                await WaitWithStunCheck(acidSpitInterval, token);
            }

            await WaitWithStunCheck(acidPhaseWaitSec, token);
        }
    }

    private async UniTask N4_SpawnChildrenAttack()
    {
        var token = this.GetCancellationTokenOnDestroy();
        float endTime = Time.time + normalPhaseDuration / 2f;

        Transform spawnPt = childSpawnPoint != null ? childSpawnPoint : transform;

        while (Time.time < endTime)
        {
            float waitSec = Random.Range(minChildSpawnInterval, maxChildSpawnInterval);
            await WaitWithStunCheck(waitSec, token);

            if (_player == null || Time.time >= endTime) break;

            if (childPrefab != null)
            {
                Instantiate(childPrefab, spawnPt.position, Quaternion.identity);
            }
        }
    }

    private async UniTask N5_SuctionAttack()
    {
        var token = this.GetCancellationTokenOnDestroy();
        float endTime = Time.time + normalPhaseDuration / 2f;
        Transform spitPoint = firePoint != null ? firePoint : transform;

        float lastBulletSpawnTime = 0f;

        while (Time.time < endTime)
        {
            if (_player == null) break;

            Vector2 toSpitPoint = (Vector2)spitPoint.position - (Vector2)_player.position;
            float dist = toSpitPoint.magnitude;

            if (dist < 1.0f)
            {
                var damageable = _player.GetComponentInParent<IDamageable>();
                if (damageable != null) damageable.TakeDamage(9999);
            }
            else
            {
                var rifleist = _player.GetComponent<CharacterStatus>()
                             ?? _player.GetComponentInChildren<CharacterStatus>()
                             ?? _player.GetComponentInParent<CharacterStatus>();
                if (rifleist != null)
                {
                    Vector2 suctionVelocity = toSpitPoint.normalized * playerSuctionForce;
                    rifleist.ApplyExternalVelocity(suctionVelocity);
                }
                else
                {
                    Debug.LogWarning($"[N5] CharacterStatus not found on {_player.name} or children!");
                }
            }

            if (bulletPrefab != null && Time.time - lastBulletSpawnTime >= suctionBulletSpawnInterval)
            {
                lastBulletSpawnTime = Time.time;

                float vx = Random.value;
                float vy = Random.value;

                int edge = Random.Range(0, 4);
                switch (edge)
                {
                    case 0: vy = -0.1f; break;
                    case 1: vy = 1.1f; break;
                    case 2: vx = -0.1f; break;
                    case 3: vx = 1.1f; break;
                }

                Vector3 spawnPos = Camera.main.ViewportToWorldPoint(new Vector3(vx, vy, Camera.main.nearClipPlane));
                spawnPos.z = 0;

                Vector2 bulletDir = ((Vector2)spitPoint.position - (Vector2)spawnPos).normalized;
                float bulletSpeed = Random.Range(minSuctionBulletSpeed, maxSuctionBulletSpeed);

                var obj = ObjectPoolManager.Instance.GetObject(bulletPrefab, spawnPos, Quaternion.identity);
                if (obj != null)
                {
                    var bullet = obj.GetComponent<BulletBase>();
                    if (bullet != null)
                    {
                        bullet.Initialize(bulletDir, bulletSpeed, status.Data.attackPower);
                        bullet.useGravity = false;

                        _ = WatchAndDeactivateBullet(bullet, spitPoint, token);
                    }
                }
            }

            await UniTask.Yield(PlayerLoopTiming.Update, token);
        }

        if (_player != null)
        {
            var playerStatus = _player.GetComponentInParent<CharacterStatus>();
            if (playerStatus != null) playerStatus.ApplyExternalVelocity(Vector2.zero);
        }
    }

    private async UniTask S1_FingerLasers()
    {
        var token = this.GetCancellationTokenOnDestroy();

        if (fingerTips == null || fingerTips.Length == 0 || s1LaserPrefab == null)
        {
            Debug.LogWarning("S1 Laser settings are missing.");
            return;
        }

        Vector3 initialPos = transform.position;
        Camera cam = Camera.main;
        float h = cam.orthographicSize;
        Vector3 targetPos = new Vector3(initialPos.x, cam.transform.position.y + h - 3f, initialPos.z);

        Vector3 leftArmOrig = leftArm != null ? leftArm.transform.localPosition : Vector3.zero;
        Vector3 rightArmOrig = rightArm != null ? rightArm.transform.localPosition : Vector3.zero;

        float elapsedMove = 0f;
        float moveDuration = 1.0f;
        bool isLeftArmMove = true;
        float crawlStep = 0.25f;
        float crawlTimer = crawlStep;

        while (elapsedMove < moveDuration)
        {
            float dt = Time.deltaTime;
            elapsedMove += dt;
            transform.position = Vector3.Lerp(initialPos, targetPos, elapsedMove / moveDuration);

            crawlTimer += dt;
            if (crawlTimer >= crawlStep)
            {
                crawlTimer = 0f;
                isLeftArmMove = !isLeftArmMove;
                if (leftArm != null && rightArm != null)
                {
                    Vector3 backwardReachPos = Vector3.up * s2CrawlReach;
                    Vector3 forwardPullPos = Vector3.down * (s2CrawlReach * 0.5f);
                    MoveArmRootTo(leftArm, leftArmOrig + (isLeftArmMove ? backwardReachPos : forwardPullPos), crawlStep * 0.8f, token).Forget();
                    MoveArmRootTo(rightArm, rightArmOrig + (!isLeftArmMove ? backwardReachPos : forwardPullPos), crawlStep * 0.8f, token).Forget();
                }
            }
            await UniTask.Yield(PlayerLoopTiming.Update, token);
        }
        transform.position = targetPos;

        if (leftArm != null) MoveArmRootTo(leftArm, leftArmOrig, 0.5f, token).Forget();
        if (rightArm != null) MoveArmRootTo(rightArm, rightArmOrig, 0.5f, token).Forget();

        await UniTask.Delay(500, cancellationToken: token);

        ExperimentLaser[] activeLasers = new ExperimentLaser[fingerTips.Length];
        List<GameObject> laserObjects = new List<GameObject>();

        float leftHandAngle = (fingerTips.Length > 2 && fingerTips[2] != null) ? fingerTips[2].eulerAngles.z : 0f;
        float rightHandAngle = (fingerTips.Length > 7 && fingerTips[7] != null) ? fingerTips[7].eulerAngles.z : 0f;
        if (leftHandAngle > 180f) leftHandAngle -= 360f;
        if (rightHandAngle > 180f) rightHandAngle -= 360f;

        for (int i = 0; i < fingerTips.Length; i++)
        {
            if (fingerTips[i] != null)
            {
                int fingerIdx = i % 5;
                float angleOffset = (fingerIdx - 2) * 15f;

                bool isLeftHand = i < 5;
                float baseAngle = isLeftHand ? leftHandAngle : rightHandAngle;

                // 指の関節自体を基準角度＋開き角度に固定するため
                fingerTips[i].rotation = Quaternion.Euler(0, 0, baseAngle + angleOffset);

                // 二重回転のズレを防ぐため、指と全く同じ角度でレーザーを生成する
                var obj = Instantiate(s1LaserPrefab, fingerTips[i].position, fingerTips[i].rotation, fingerTips[i]);
                var laser = obj.GetComponent<ExperimentLaser>();
                if (laser != null)
                {
                    laser.Initialize(
                        status,
                        s1HitBulletPrefab,
                        s1LaserHitEffect,
                        s1LaserStartEffect,
                        s1BulletSpawnInterval,
                        s1SplashSpeed);
                    laser.isWarning = true;
                    laser.SetAlpha(0f);
                    activeLasers[i] = laser;
                    laserObjects.Add(obj);
                }
            }
        }

        // RAssassinControllerの「ShowDashWarningLine」と同じように細い赤い線を見せるため
        float warningDuration = 1.0f;
        float warningTime = 0f;
        while (warningTime < warningDuration)
        {
            warningTime += Time.deltaTime;
            // PingPongで明滅させるため
            float alpha = Mathf.PingPong(warningTime * 4f, 0.4f) + 0.1f;
            if (warningTime > warningDuration - 0.2f)
                alpha = Mathf.Lerp(alpha, 0f, (warningTime - (warningDuration - 0.2f)) / 0.2f); // 最後にスッと消える演出のため

            foreach (var laser in activeLasers)
            {
                if (laser != null) laser.SetAlpha(alpha);
            }
            await UniTask.Yield(PlayerLoopTiming.Update, token);
        }

        CameraShake.Instance?.Shake(0.4f, 0.3f);
        if (aimSound != null) AudioManager.Instance.PlaySE(aimSound);

        foreach (var laser in activeLasers)
        {
            if (laser != null)
            {
                laser.isWarning = false;
                laser.SetAlpha(1.0f);
            }
        }

        float endTime = Time.time + specialPhaseDuration - elapsedMove - 1.5f;

        // ※ leftHandAngle と rightHandAngle は上で取得した正確な角度をそのまま使うため、「0f」で上書きしない！
        float leftTargetAngle = Random.Range(s1MinAngle, s1MaxAngle);
        float rightTargetAngle = Random.Range(s1MinAngle, s1MaxAngle);

        float leftWaitTimer = 0f;
        // 最初は右手だけ0.5秒遅れて動き出すようにするため
        float rightWaitTimer = 0.5f;

        while (Time.time < endTime)
        {
            float dt = Time.deltaTime;

            if (_player != null)
            {
                float distToBoss = Vector2.Distance(transform.position, _player.position);
                float windRadius = 8.25f;

                if (distToBoss < windRadius)
                {
                    float forceRatio = 1f - (distToBoss / windRadius);
                    float maxWindForce = 15f;

                    // ボスからプレイヤーを遠ざける方向
                    Vector2 pushDir = ((Vector2)_player.position - (Vector2)transform.position).normalized;

                    var rifleist = _player.GetComponentInParent<CharacterStatus>();
                    if (rifleist != null)
                    {
                        rifleist.ApplyExternalVelocity(pushDir * (maxWindForce * forceRatio));
                    }
                }
            }

            if (leftWaitTimer > 0f)
            {
                leftWaitTimer -= dt;
            }
            else
            {
                leftHandAngle = Mathf.MoveTowards(leftHandAngle, leftTargetAngle, s1SweepSpeed * dt);

                if (Mathf.Abs(leftHandAngle - leftTargetAngle) < 0.1f)
                {
                    leftTargetAngle = Random.Range(s1MinAngle, s1MaxAngle);
                    leftWaitTimer = Random.Range(0.2f, 0.8f);
                }
            }

            if (rightWaitTimer > 0f)
            {
                rightWaitTimer -= dt;
            }
            else
            {
                rightHandAngle = Mathf.MoveTowards(rightHandAngle, rightTargetAngle, s1SweepSpeed * dt);

                if (Mathf.Abs(rightHandAngle - rightTargetAngle) < 0.1f)
                {
                    rightTargetAngle = Random.Range(s1MinAngle, s1MaxAngle);
                    rightWaitTimer = Random.Range(0.2f, 0.8f);
                }
            }

            for (int i = 0; i < fingerTips.Length; i++)
            {
                if (fingerTips[i] != null && activeLasers[i] != null)
                {
                    bool isLeftHand = i < 5;
                    float baseAngle = isLeftHand ? leftHandAngle : rightHandAngle;

                    int fingerIdx = i % 5;
                    float angleOffset = (fingerIdx - 2) * 15f;

                    fingerTips[i].rotation = Quaternion.Euler(0, 0, baseAngle + angleOffset);
                }
            }
            await UniTask.Yield(PlayerLoopTiming.Update, token);
        }

        float fadeDur = 0.5f;
        float fadeElapsed = 0f;
        while (fadeElapsed < fadeDur)
        {
            fadeElapsed += Time.deltaTime;
            float alpha = 1f - fadeElapsed / fadeDur;
            foreach (var laser in activeLasers)
            {
                if (laser != null) laser.SetAlpha(alpha);
            }
            await UniTask.Yield(PlayerLoopTiming.Update, token);
        }

        for (int i = 0; i < fingerTips.Length; i++)
        {
            if (activeLasers[i] != null)
            {
                Destroy(activeLasers[i].gameObject);
            }
            if (fingerTips[i] != null)
            {
                fingerTips[i].localRotation = Quaternion.identity;
            }
        }

        elapsedMove = 0f;
        while (elapsedMove < 1.0f)
        {
            elapsedMove += Time.deltaTime;
            transform.position = Vector3.Lerp(targetPos, initialPos, elapsedMove / 1.0f);
            await UniTask.Yield(PlayerLoopTiming.Update, token);
        }
        transform.position = initialPos;
    }

    private async UniTask S2_CrawlingCharge()
    {
        var token = this.GetCancellationTokenOnDestroy();

        Vector3 initialPos = transform.position;
        Quaternion initialRot = transform.rotation;
        Vector3 retreatDir = Vector3.up;

        float elapsed = 0f;
        float retreatCrawlTimer = s2CrawlStepDuration; // 最初から動かすために初期値を代入
        bool isLeftArmRetreat = true;
        Vector3 leftArmOrig = leftArm != null ? leftArm.transform.localPosition : Vector3.zero;
        Vector3 rightArmOrig = rightArm != null ? rightArm.transform.localPosition : Vector3.zero;

        while (elapsed < s2RetreatDuration)
        {
            float dt = Time.deltaTime;
            elapsed += dt;
            transform.Translate(retreatDir * (15f * dt), Space.World);

            retreatCrawlTimer += dt;
            if (retreatCrawlTimer >= s2CrawlStepDuration)
            {
                retreatCrawlTimer = 0f;
                isLeftArmRetreat = !isLeftArmRetreat;

                if (leftArm != null && rightArm != null)
                {
                    // ボスの正面は下(down)。後退するため「上(up)に伸ばして下(down)に引く」動作
                    Vector3 backwardReachPos = Vector3.up * s2CrawlReach;
                    Vector3 forwardPullPos = Vector3.down * (s2CrawlReach * 0.5f);

                    MoveArmRootTo(leftArm, leftArmOrig + (isLeftArmRetreat ? backwardReachPos : forwardPullPos), s2CrawlStepDuration * 0.8f, token).Forget();
                    MoveArmRootTo(rightArm, rightArmOrig + (!isLeftArmRetreat ? backwardReachPos : forwardPullPos), s2CrawlStepDuration * 0.8f, token).Forget();
                }
            }

            await UniTask.Yield(PlayerLoopTiming.Update, token);
        }

        if (_player == null)
        {
            transform.position = initialPos;
            transform.rotation = initialRot;
            return;
        }

        if (leftArm != null) MoveArmRootTo(leftArm, leftArmOrig, 0.5f, token).Forget();
        if (rightArm != null) MoveArmRootTo(rightArm, rightArmOrig, 0.5f, token).Forget();

        float endTimeSpecial = Time.time + specialPhaseDuration;

        while (Time.time < endTimeSpecial)
        {
            if (_player == null) break;

            int edge = Random.Range(0, 4);

            Camera cam = Camera.main;
            float h = cam.orthographicSize;
            float w = h * cam.aspect;
            Vector3 camPos = cam.transform.position;

            // ボスの大きさ（半径）を仮決め。端に寄りすぎないためのオフセット
            float bossRadius = 4f;

            Vector3 spawnPos = Vector3.zero;
            switch (edge)
            {
                case 0:
                    spawnPos = new Vector3(Random.Range(camPos.x - w + bossRadius, camPos.x + w - bossRadius), camPos.y + h + bossRadius, 0);
                    break;
                case 1:
                    spawnPos = new Vector3(Random.Range(camPos.x - w + bossRadius, camPos.x + w - bossRadius), camPos.y - h - bossRadius, 0);
                    break;
                case 2:
                    spawnPos = new Vector3(camPos.x - w - bossRadius, Random.Range(camPos.y - h + bossRadius, camPos.y + h - bossRadius), 0);
                    break;
                case 3:
                    spawnPos = new Vector3(camPos.x + w + bossRadius, Random.Range(camPos.y - h + bossRadius, camPos.y + h - bossRadius), 0);
                    break;
            }
            spawnPos.z = initialPos.z;
            transform.position = spawnPos;

            Vector2 toPlayer = (_player.position - spawnPos).normalized;

            // （上辺＝下向き、下辺＝上向き、左辺＝右向き、右辺＝左向きがベースなので、法線から逸脱しすぎないようにする）
            Vector2 edgeNormal = Vector2.down;
            switch (edge)
            {
                case 0: edgeNormal = Vector2.down; break;
                case 1: edgeNormal = Vector2.up; break;
                case 2: edgeNormal = Vector2.right; break;
                case 3: edgeNormal = Vector2.left; break;
            }

            float angleDiff = Vector2.Angle(edgeNormal, toPlayer);
            // 例えば法線から60度異常傾いていたら、壁に沿いすぎて「体が入らない」と判定してクランプする
            if (angleDiff > 60f)
            {
                float cross = edgeNormal.x * toPlayer.y - edgeNormal.y * toPlayer.x;
                float sign = Mathf.Sign(cross);
                float rad = 60f * Mathf.Deg2Rad * sign;
                float cos = Mathf.Cos(rad);
                float sin = Mathf.Sin(rad);
                toPlayer = new Vector2(
                    edgeNormal.x * cos - edgeNormal.y * sin,
                    edgeNormal.x * sin + edgeNormal.y * cos
                );
            }

            // ※ボスの正面は -transform.up (下向き) なので、 -toPlayer を transform.up に設定する。
            transform.up = -toPlayer;

            elapsed = 0f;
            while (elapsed < 0.5f)
            {
                float dt = Time.deltaTime;
                elapsed += dt;
                transform.Translate(Vector3.down * (bossRadius * 1f * dt), Space.Self);
                await UniTask.Yield(PlayerLoopTiming.Update, token);
            }

            await UniTask.Delay(System.TimeSpan.FromSeconds(s2PeekDuration), cancellationToken: token);

            SetBodyHitbox(true, status.Data.attackPower * 2);

            bool doRoar = Random.value < s2RoarChance;
            System.Threading.CancellationTokenSource roarCts = null;
            if (doRoar)
            {
                roarCts = System.Threading.CancellationTokenSource.CreateLinkedTokenSource(token);
                UniTask.Void(async () =>
                {
                    try
                    {
                        while (!roarCts.Token.IsCancellationRequested)
                        {
                            if (roarEffectPrefab != null)
                            {
                                ObjectPoolManager.Instance.GetObject(roarEffectPrefab, transform.position, Quaternion.identity);
                            }
                            if (bulletPrefab != null)
                            {
                                int currentCircleCount = Random.Range(minCircleCount, maxCircleCount + 1);
                                BulletPattern.FireCircle(bulletPrefab, transform.position, currentCircleCount, circleSpeed, status.Data.attackPower);
                            }
                            await UniTask.Delay(System.TimeSpan.FromSeconds(roarInterval), cancellationToken: roarCts.Token);
                        }
                    }
                    catch (System.OperationCanceledException) { }
                });
            }

            Vector3 chargeStartPos = transform.position;
            float distanceTraveled = 0f;
            float maxDistance = Mathf.Max(w * 2f, h * 2f) + bossRadius * 4f;

            float crawlTimer = s2CrawlStepDuration; // 最初から動かすために初期値を代入
            bool isLeftArmForward = true;

            while (distanceTraveled < maxDistance)
            {
                float dt = Time.deltaTime;
                float moveStep = s2ChargeSpeed * dt;
                transform.Translate(Vector3.down * moveStep, Space.Self);
                distanceTraveled += moveStep;

                crawlTimer += dt;
                if (crawlTimer >= s2CrawlStepDuration)
                {
                    crawlTimer = 0f;
                    isLeftArmForward = !isLeftArmForward;

                    if (leftArm != null && rightArm != null)
                    {
                        Vector3 forwardPos = Vector3.down * s2CrawlReach;
                        Vector3 backwardPos = Vector3.up * (s2CrawlReach * 0.5f);

                        MoveArmRootTo(leftArm, leftArmOrig + (isLeftArmForward ? forwardPos : backwardPos), s2CrawlStepDuration * 0.8f, token).Forget();
                        MoveArmRootTo(rightArm, rightArmOrig + (!isLeftArmForward ? forwardPos : backwardPos), s2CrawlStepDuration * 0.8f, token).Forget();
                    }
                }

                await UniTask.Yield(PlayerLoopTiming.Update, token);
            }

            if (roarCts != null)
            {
                roarCts.Cancel();
                roarCts.Dispose();
            }

            SetBodyHitbox(false, 0);
        }

        if (leftArm != null) MoveArmRootTo(leftArm, leftArmOrig, 1.0f, token).Forget();
        if (rightArm != null) MoveArmRootTo(rightArm, rightArmOrig, 1.0f, token).Forget();

        // 一旦画面外のまま、向きを初期状態にリセットしてから元の位置へ戻る
        transform.rotation = initialRot;
        transform.position = initialPos + new Vector3(0, 15f, 0); // Experimentは上部にいるので上から降りてくる演出

        elapsed = 0f;
        while (elapsed < 1.0f)
        {
            float dt = Time.deltaTime;
            elapsed += dt;
            transform.position = Vector3.Lerp(transform.position, initialPos, dt * 5f);
            await UniTask.Yield(PlayerLoopTiming.Update, token);
        }
        transform.position = initialPos;
    }

    private async UniTaskVoid WatchAndDeactivateBullet(BulletBase bullet, Transform targetPoint, System.Threading.CancellationToken token)
    {
        try
        {
            while (bullet != null && bullet.gameObject.activeInHierarchy && targetPoint != null)
            {
                if (Vector2.Distance(bullet.transform.position, targetPoint.position) < 1.0f)
                {
                    ObjectPoolManager.Instance.Release(bullet.gameObject);
                    break;
                }
                await UniTask.Yield(PlayerLoopTiming.Update, token);
            }
        }
        catch (System.OperationCanceledException)
        {
        }
    }

    private async UniTask S3_FormationChildren()
    {
        var token = this.GetCancellationTokenOnDestroy();

        Vector3 initialPos = transform.position;
        Quaternion initialRot = transform.rotation;
        Vector3 leftArmOrig = leftArm != null ? leftArm.transform.localPosition : Vector3.zero;
        Vector3 rightArmOrig = rightArm != null ? rightArm.transform.localPosition : Vector3.zero;

        float endTimeSpecial = Time.time + specialPhaseDuration;
        Camera cam = Camera.main;
        float h = cam.orthographicSize;
        float w = h * cam.aspect;

        while (Time.time < endTimeSpecial)
        {
            if (_player == null) break;

            float elapsed = 0f;
            float retreatCrawlTimer = s2CrawlStepDuration;
            bool isLeftArmRetreat = true;

            float hideY = cam.transform.position.y + h + 6f;

            while (transform.position.y < hideY)
            {
                float dt = Time.deltaTime;
                transform.Translate(Vector3.up * (15f * dt), Space.World);

                retreatCrawlTimer += dt;
                if (retreatCrawlTimer >= s2CrawlStepDuration)
                {
                    retreatCrawlTimer = 0f;
                    isLeftArmRetreat = !isLeftArmRetreat;
                    if (leftArm != null && rightArm != null)
                    {
                        Vector3 backwardReachPos = Vector3.up * s2CrawlReach;
                        Vector3 forwardPullPos = Vector3.down * (s2CrawlReach * 0.5f);
                        MoveArmRootTo(leftArm, leftArmOrig + (isLeftArmRetreat ? backwardReachPos : forwardPullPos), s2CrawlStepDuration * 0.8f, token).Forget();
                        MoveArmRootTo(rightArm, rightArmOrig + (!isLeftArmRetreat ? backwardReachPos : forwardPullPos), s2CrawlStepDuration * 0.8f, token).Forget();
                    }
                }
                await UniTask.Yield(PlayerLoopTiming.Update, token);
            }
            transform.position = new Vector3(0, hideY, initialPos.z);

            if (leftArm != null) MoveArmRootTo(leftArm, leftArmOrig, 0.5f, token).Forget();
            if (rightArm != null) MoveArmRootTo(rightArm, rightArmOrig, 0.5f, token).Forget();

            int formationType = Random.Range(0, 3);
            var activeChildren = new System.Collections.Generic.List<ExperimentChildController>();
            float edgeX = Random.value < 0.5f ? -w : w; // 左右どちらの端から出現するか決めるため
            float startTime = Time.time;

            for (int i = 0; i < s3ChildCount; i++)
            {
                if (childPrefab != null)
                {
                    // 実際の初期位置や移動はFormationState内で再設定されるため、仮の出現位置を渡す
                    var obj = ObjectPoolManager.Instance.GetObject(childPrefab, transform.position, Quaternion.identity);
                    var childCtrl = obj.GetComponent<ExperimentChildController>();
                    if (childCtrl != null)
                    {
                        activeChildren.Add(childCtrl);
                        childCtrl.StartFormation(formationType, i, s3ChildCount, s3FormationMoveSpeed, edgeX, startTime);
                    }
                }
                await UniTask.Delay(System.TimeSpan.FromSeconds(s3SpawnInterval), cancellationToken: token);
            }

            Vector3 peekPos = new Vector3(0, cam.transform.position.y + h + 1f, initialPos.z);
            elapsed = 0f;
            while (elapsed < 0.5f)
            {
                elapsed += Time.deltaTime;
                transform.position = Vector3.Lerp(new Vector3(0, hideY, initialPos.z), peekPos, elapsed / 0.5f);
                await UniTask.Yield(PlayerLoopTiming.Update, token);
            }
            transform.position = peekPos;

            await UniTask.Delay(System.TimeSpan.FromSeconds(s3ChargeDelay), cancellationToken: token);

            foreach (var child in activeChildren)
            {
                if (child != null && child.gameObject.activeInHierarchy)
                {
                    child.TriggerCharge();
                }
            }

            await UniTask.Delay(2000, cancellationToken: token);
        }

        transform.rotation = initialRot;
        transform.position = initialPos + new Vector3(0, 15f, 0);
        float elapsedEnd = 0f;
        while (elapsedEnd < 1.0f)
        {
            float dt = Time.deltaTime;
            elapsedEnd += dt;
            transform.position = Vector3.Lerp(transform.position, initialPos, dt * 5f);
            await UniTask.Yield(PlayerLoopTiming.Update, token);
        }
        transform.position = initialPos;
        if (leftArm != null) MoveArmRootTo(leftArm, leftArmOrig, 1.0f, token).Forget();
        if (rightArm != null) MoveArmRootTo(rightArm, rightArmOrig, 1.0f, token).Forget();
    }


    private void SetArmHitbox(WeaponHitbox hitbox, bool active, int damage)
    {
        if (hitbox == null) return;
        hitbox.gameObject.SetActive(active);
        if (active) hitbox.Initialize(this, damage);
    }

    private void SetBodyHitbox(bool active, int damage)
    {
        if (bodyHitbox == null) return;
        bodyHitbox.gameObject.SetActive(active);
        if (active) bodyHitbox.Initialize(this, damage);
    }

    private async UniTask<Vector3> LeanArmToward(
    ExperimentArmIK arm, Vector3 worldTarget,
    float maxLean, float duration,
    System.Threading.CancellationToken token)
    {
        Vector3 originalLocalPos = arm.transform.localPosition;
        if (arm.shoulder == null) return originalLocalPos;

        float dist = Vector3.Distance(arm.shoulder.position, worldTarget);
        float excess = dist - arm.totalArmLength;
        if (excess <= 0f) return originalLocalPos;

        float leanDist = Mathf.Min(excess + 0.3f, maxLean);
        Vector3 leanDir = (worldTarget - arm.shoulder.position).normalized;
        Vector3 leanOffsetLocal = arm.transform.parent != null
            ? arm.transform.parent.InverseTransformDirection(leanDir * leanDist)
            : leanDir * leanDist;
        Vector3 targetLocalPos = originalLocalPos + leanOffsetLocal;

        float elapsed = 0f;
        Vector3 startLocalPos = arm.transform.localPosition;
        while (elapsed < duration)
        {
            token.ThrowIfCancellationRequested();
            arm.transform.localPosition = Vector3.Lerp(startLocalPos, targetLocalPos, elapsed / duration);
            elapsed += Time.deltaTime;
            await UniTask.Yield(PlayerLoopTiming.Update, token);
        }
        arm.transform.localPosition = targetLocalPos;
        return originalLocalPos;
    }

    private async UniTask MoveArmRootTo(
    ExperimentArmIK arm, Vector3 targetLocalPos,
    float duration,
    System.Threading.CancellationToken token)
    {
        Vector3 startLocalPos = arm.transform.localPosition;
        float elapsed = 0f;
        while (elapsed < duration)
        {
            token.ThrowIfCancellationRequested();
            arm.transform.localPosition = Vector3.Lerp(startLocalPos, targetLocalPos, elapsed / duration);
            elapsed += Time.deltaTime;
            await UniTask.Yield(PlayerLoopTiming.Update, token);
        }
        arm.transform.localPosition = targetLocalPos;
    }
}
