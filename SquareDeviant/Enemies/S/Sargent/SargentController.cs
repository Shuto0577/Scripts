using UnityEngine;
using Cysharp.Threading.Tasks;

[RequireComponent(typeof(Rigidbody2D))]
[RequireComponent(typeof(EnemyStatus))]
public class SargentController : S_EnemyBaseController
{
    [Header("モード切替・ロック設定")]
    [Tooltip("近接攻撃射程")] public float meleeRange = 1.5f;
    [Tooltip("近接攻撃変更距離")] public float meleeChangeDistance = 3.0f;
    [Tooltip("射撃射程")] public float shootRange = 10.0f;
    [Tooltip("一度近接フェーズに入ったら、この時間が経過するまで射撃に戻らない（ロック最大時間）")]
    public float meleeLockDuration = 5.0f;

    [Header("近接フェーズ設定")]
    public float baseMeleeChaseSpeed = 10.0f;
    [HideInInspector] public float meleeChaseSpeed;
    public GameObject meleeWeaponSprite;
    public AudioClip meleeAttackSound;

    [Header("射撃フェーズ設定")]
    public Transform gunPivot;
    public GameObject bulletPrefab;
    [SerializeField] public float baseFireRate = 0.25f;
    [HideInInspector] public float fireRate;
    [SerializeField] public int baseMaxAmmo = 15;
    [HideInInspector] public int maxAmmo;
    [SerializeField] public int currentBurstCount = 5;
    [SerializeField] public float baseFiredInterval = 0.5f;
    [HideInInspector] public float firedInterval;
    [SerializeField] public float baseReloadTime = 2.0f;
    [HideInInspector] public float reloadTime;
    [SerializeField] public float bulletSpeed = 40f;
    public AudioClip gunShootSound;
    public AudioClip reloadSound;
    public AudioClip reloadedSound;
    public GameObject rangedWeaponSprite;

    [HideInInspector] public int currentAmmo;
    [HideInInspector] public bool isMeleeLocked = false;
    [HideInInspector] public float meleeLockTimer = 0f;

    protected override void Start()
    {
        base.Start();
        currentAmmo = maxAmmo;
    }

    protected override void SetInitialState()
    {
        ChangeState(new SargentIdleState(this));
    }

    protected override void Update()
    {
        base.Update();

        if (isMeleeLocked)
        {
            meleeLockTimer -= Time.deltaTime;
            if (meleeLockTimer <= 0f)
            {
                UnlockMelee();
            }
        }
    }

    public void LockMelee()
    {
        isMeleeLocked = true;
        meleeLockTimer = meleeLockDuration;
    }

    public void UnlockMelee()
    {
        isMeleeLocked = false;
        meleeLockTimer = 0f;
    }

    public void SwitchWeaponSprite(bool isMelee)
    {
        if (_weaponSprite == null) return;

        if (isMelee)
        {
            if (meleeWeaponSprite != null) meleeWeaponSprite.SetActive(true);
            if (rangedWeaponSprite != null) rangedWeaponSprite.SetActive(false);
        }
        else
        {
            if (rangedWeaponSprite != null) rangedWeaponSprite.SetActive(true);
            if (meleeWeaponSprite != null) meleeWeaponSprite.SetActive(false);
        }
    }

    public override void OnParried(Vector2 knockbackForce)
    {
        SetWeaponActive(false, 0);
        ChangeState(new SargentStunState(this, 2.0f));
        base.OnParried(knockbackForce);
    }

    protected override void ApplyDifficultySettings()
    {
        meleeChaseSpeed = baseMeleeChaseSpeed;
        fireRate = baseFireRate;
        maxAmmo = baseMaxAmmo;
        firedInterval = baseFiredInterval;
        reloadTime = baseReloadTime;

        switch (DifficultyManager.Instance.CurrentDifficulty)
        {
            case DifficultyManager.DifficultyLevel.Easy:
                meleeChaseSpeed *= 0.8f;
                fireRate *= 1.25f;
                maxAmmo = Mathf.FloorToInt(maxAmmo * 0.75f);
                firedInterval *= 1.25f;
                reloadTime *= 1.5f;
                break;
            case DifficultyManager.DifficultyLevel.Normal:
                break;
            case DifficultyManager.DifficultyLevel.Hard:
                meleeChaseSpeed *= 1.5f;
                fireRate *= 0.5f;
                maxAmmo = Mathf.FloorToInt(maxAmmo * 1.5f);
                firedInterval *= 0.5f;
                reloadTime *= 0.5f;
                break;
        }
    }
}
