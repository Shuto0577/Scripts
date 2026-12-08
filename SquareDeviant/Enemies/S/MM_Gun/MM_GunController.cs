using UnityEngine;

public class MM_GunController : S_EnemyBaseController
{
    [Header("遠距離設定")]
    public Transform firePoint;
    public Transform gunPivot;
    public GameObject bulletPrefab;
    public AudioClip shootSound;
    public AudioClip reloadedSound;
    public float shootRange = 7.0f;
    public int baseMaxAmmo = 10;
    public float baseReloadTime = 3.0f;
    public float baseFireRate = 0.5f;
    public float bulletSpeed = 10.0f;
    public float baseFiredInterval = 1f;

    public int maxAmmo;
    public float reloadTime;
    public float fireRate;
    public float firedInterval;

    [HideInInspector] public int currentAmmo;

    protected override void OnEnable()
    {
        base.OnEnable();

        SetWeaponActive(false, 0);
        currentAmmo = maxAmmo;

        if (Anim != null)
        {
            Anim.Rebind();
            Anim.Update(0f);
        }
    }

    protected override void Start()
    {
        base.Start();
        currentAmmo = maxAmmo;
    }

    protected override void SetInitialState()
    {
        ChangeState(new GunIdleState(this));
    }

    public void OnGunHit()
    {
    }

    public override void OnParried(Vector2 knockbackForce)
    {
        SetWeaponActive(false, 0);

        ChangeState(new GunStunState(this, 2.0f));

        base.OnParried(knockbackForce);
    }

    protected override void ApplyDifficultySettings()
    {
        maxAmmo = baseMaxAmmo;
        reloadTime = baseReloadTime;
        fireRate = baseFireRate;
        firedInterval = baseFiredInterval;

        if (DifficultyManager.Instance == null) return;

        switch (DifficultyManager.Instance.CurrentDifficulty)
        {
            case DifficultyManager.DifficultyLevel.Easy:
                maxAmmo = baseMaxAmmo - 3;
                reloadTime = baseReloadTime + 2f;
                fireRate = baseFireRate + 1f;
                firedInterval = baseFiredInterval + 1f;
                break;
            case DifficultyManager.DifficultyLevel.Normal:
                break;
            case DifficultyManager.DifficultyLevel.Hard:
                maxAmmo = baseMaxAmmo + 3;
                reloadTime = baseReloadTime - 1f;
                fireRate = baseFireRate - 0.25f;
                firedInterval = baseFiredInterval - 0.5f;
                break;
        }
    }
}
