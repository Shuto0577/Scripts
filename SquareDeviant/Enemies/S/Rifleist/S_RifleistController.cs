using UnityEngine;
using Cysharp.Threading.Tasks;
using System.Collections.Generic;

public class S_RifleistController : S_EnemyBaseController
{
    [Header("Movement & Combat")]
    public float moveSpeed = 4.0f;
    public float optimalDistance = 6.0f;

    [Header("Muzzle & Bullet Setup")]
    public Transform firePoint;
    public GameObject straightBulletPrefab;
    public GameObject wideBulletPrefab;
    public float fireRate = 0.2f;
    public int straightShotDamage = 5;
    public float straightShotSpeed = 15f;
    public int wideShotDamage = 10;
    public float wideShotSpeed = 15f;

    [Header("S1 Phase")]
    public GameObject barrierBreakerPrefab;
    public GameObject reflectorPrefab;
    public float reflectorOffset = 2.0f;
    [HideInInspector] public GameObject currentReflector;
    [HideInInspector] public GameObject currentBarrierBreaker;

    [Header("S2 Phase")]
    public LineRenderer laserLineRenderer;
    public LayerMask laserHitLayers;
    public int s2LaserCount = 3;
    public float s2LaserChargeTime = 0.5f;
    public float s2LaserDuration = 0.2f;
    public int s2LaserDamage = 15;

    [Header("Special Phase")]
    public HyperBeam hyperBeamPrefab;
    public GameObject wallBulletPrefab;
    public float specialBeamDuration = 5f;
    public float specialRotationSpeed = 30f;
    public int specialWallBulletDamage = 10;
    public float specialWallBulletSpeed = 8f;

    [Header("SE")]
    public AudioClip sShotSE;
    public AudioClip wShotSE;
    public AudioClip bbGenerateSE;
    public AudioClip laserWarningSE;
    public AudioClip laserFireSE;

    protected override void Awake()
    {
        base.Awake();
        ShouldAutoFacing = false;
        if (laserLineRenderer != null)
        {
            laserLineRenderer.gameObject.SetActive(false);
        }
    }

    protected override void Start()
    {
        base.Start();
    }

    protected override void SetInitialState()
    {
        // 開発テスト用にN1で開始。実際はEventTimeline等から呼ばれる想定
        ChangeState(new Rifleist_N1State(this));
    }

    // --- 各フェーズ移行用メソッド (EventTimeline等から呼ばれる想定) ---
    public void StartN1() { ChangeState(new Rifleist_N1State(this)); }
    public void StartN2() { ChangeState(new Rifleist_N2State(this)); }
    public void StartS1() { ChangeState(new Rifleist_S1State(this)); }
    public void StartS2() { ChangeState(new Rifleist_S2State(this)); }
    public void StartSpecial() { ChangeState(new Rifleist_SpecialState(this)); }

    public void FireStraightShot(Vector2 dir)
    {
        if (straightBulletPrefab == null || firePoint == null) return;
        AudioManager.Instance.PlaySE(sShotSE);
        BulletPattern.FireLine(
            straightBulletPrefab,
            firePoint.position,
            1,
            dir,
            straightShotSpeed,
            0f,
            straightShotDamage,
            (obj) =>
            {
                var pBullet = obj.GetComponent<PlayerBullet>();
                if (pBullet != null) pBullet.SetOwner(true);
            }
        );
    }

    public void FireWideShot(Vector2 dir)
    {
        if (wideBulletPrefab == null || firePoint == null) return;
        AudioManager.Instance.PlaySE(wShotSE);
        BulletPattern.FireFan(
            wideBulletPrefab,
            firePoint.position,
            dir,
            5,
            60f,
            wideShotSpeed,
            wideShotDamage,
            (obj) =>
            {
                var pBullet = obj.GetComponent<PlayerBullet>();
                if (pBullet != null) pBullet.SetOwner(true);
            }
        );
    }
}
