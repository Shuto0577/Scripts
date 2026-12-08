using UnityEngine;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;

public static class BulletPattern
{
    public static void AimingShot(GameObject bulletPrefab, Vector3 origin, Transform target, float speed, int damage = 0, System.Action<GameObject> onSpawn = null)
    {
        Vector2 dir = (target.position - origin).normalized;

        SpawnBullet(bulletPrefab, origin, dir, speed, damage, onSpawn);
    }

    public static void FireCircle(GameObject prefab, Vector3 origin, int count, float speed, int damage = 0, System.Action<GameObject> onSpawn = null)
    {
        for (int i = 0; i < count; i++)
        {
            float angle = i * (360f / count);
            Vector2 dir = new Vector2(Mathf.Cos(angle * Mathf.Deg2Rad), Mathf.Sin(angle * Mathf.Deg2Rad));
            SpawnBullet(prefab, origin, dir, speed, damage, onSpawn);
        }
    }

    public static void AngleChangingFire(GameObject bulletPrefab, Vector3 origin, int bulletCount, float speed, float routine, int damage = 0, System.Action<GameObject> onSpawn = null)
    {
        for (int i = 0; i < bulletCount; i++)
        {
            float angle = i * (360f / bulletCount) + routine;
            Vector2 dir = new Vector2(Mathf.Cos(angle * Mathf.Deg2Rad), Mathf.Sin(angle * Mathf.Deg2Rad));
            SpawnBullet(bulletPrefab, origin, dir, speed, damage, onSpawn);
        }
    }

    public static void FireGravitySpread(GameObject bulletPrefab, Vector3 origin, Vector2 baseDirection, int bulletCount, float spreadPower, float spreadAngle, float speed, int damage = 0, System.Action<GameObject> onSpawn = null)
    {
        for (int i = 0; i < bulletCount; i++)
        {
            float angle = 0f;
            if (bulletCount > 1)
            {
                angle = -spreadAngle * 0.5f + spreadAngle * (i / (float)(bulletCount - 1));
            }

            float baseAngleDeg = Mathf.Atan2(baseDirection.y, baseDirection.x) * Mathf.Rad2Deg;
            // Unity標準のMathf.Atan2系は右方向(1,0)を0度とするため、計算の基準軸をそれに合わせる。

            Quaternion rot = Quaternion.Euler(0, 0, baseAngleDeg + angle - 90f);            
            Quaternion spreadRot = Quaternion.Euler(0, 0, angle);
            Vector3 dir = spreadRot * baseDirection;

            Vector2 right = new Vector2(baseDirection.y, -baseDirection.x).normalized;
            dir += (Vector3)(right * Random.Range(-spreadPower, spreadPower));


            dir.Normalize();

            float speedMod = speed * Random.Range(0.5f, 2.0f);

            SpawnBullet(bulletPrefab, origin, dir, speedMod, damage, onSpawn);
        }
    }

    public static void FireUpward(GameObject bulletPrefab, Vector3 origin, int bulletCount, float spreadPower, float spreadAngle, float speed, int damage = 0, System.Action<GameObject> onSpawn = null)
    {
        FireGravitySpread(bulletPrefab, origin, Vector2.up, bulletCount, spreadPower, spreadAngle, speed, damage, onSpawn);
    }

    public static void FireLine(GameObject prefab, Vector3 origin, int count, Vector2 dir, float speed, float step, int damage = 0, System.Action<GameObject> onSpawn = null)
    {
        for (int i = 0; i < count; i++)
        {
            SpawnBullet(prefab, origin, dir, speed + (i * step), damage, onSpawn);
        }
    }

    public static void FireFan(GameObject prefab, Vector3 origin, Vector2 centerDirection, int count, float angleRange, float speed, int damage = 0, System.Action<GameObject> onSpawn = null)
    {
        if (count <= 1)
        {
            SpawnBullet(prefab, origin, centerDirection, speed, damage, onSpawn);
            return;
        }

        float baseAngle = Mathf.Atan2(centerDirection.y, centerDirection.x) * Mathf.Rad2Deg;

        float startAngle = baseAngle + (angleRange / 2f);

        float angleStep = angleRange / (count - 1);

        for (int i = 0; i < count; i++)
        {
            float currentAngle = (baseAngle - angleRange / 2f) + (angleStep * i);

            Vector2 dir = new Vector2(Mathf.Cos(currentAngle * Mathf.Deg2Rad), Mathf.Sin(currentAngle * Mathf.Deg2Rad));

            SpawnBullet(prefab, origin, dir, speed, damage, onSpawn);
        }
    }
    private static void SpawnBullet(GameObject prefab, Vector3 origin, Vector2 direction, float speed, int damage, System.Action<GameObject> onSpawn = null)
    {
        if (ObjectPoolManager.Instance == null)
        {
            Debug.LogError("ObjectPoolManagerがシーンに存在しません！");
            return;
        }
        GameObject bulletObj = ObjectPoolManager.Instance.GetObject(prefab, origin, Quaternion.identity);

        PlayerBullet playerBullet = bulletObj.GetComponent<PlayerBullet>();
        if (playerBullet != null)
        {
            playerBullet.Initialize(direction, speed, damage);
            onSpawn?.Invoke(bulletObj);
            return;
        }

        BulletBase enemyBullet = bulletObj.GetComponent<BulletBase>();
        if (enemyBullet != null)
        {
            enemyBullet.Initialize(direction, speed, damage);
        }
        else
        {
            Rigidbody2D rb = bulletObj.GetComponent<Rigidbody2D>();
            if (rb != null)
            {
                rb.linearVelocity = direction * speed;
                float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
                bulletObj.transform.rotation = Quaternion.AngleAxis(angle - 90f, Vector3.forward);
            }
        }

        onSpawn?.Invoke(bulletObj);
    }

    public static async UniTask FireSplash(GameObject bulletPrefab, Vector3 origin, Vector2 centerDirection, Vector2 angleRange, int amount, float fireRate, float firingTime, float speed, int damage, System.Threading.CancellationToken token, System.Action<GameObject> onSpawn = null)
    {
        float elapsed = 0f;
        float shotTimer = fireRate;
        float baseAngle = Mathf.Atan2(centerDirection.y, centerDirection.x) * Mathf.Rad2Deg;

        while (elapsed < firingTime)
        {
            if (token.IsCancellationRequested) return;

            float dt = Time.deltaTime;
            elapsed += dt;
            shotTimer += dt;

            while (shotTimer >= fireRate)
            {
                for (int i = 0; i < amount; i++)
                {
                    float angleOffset = Random.Range(-angleRange.x, angleRange.y);
                    float finalAngle = baseAngle + angleOffset;

                    Vector2 dir = new Vector2(Mathf.Cos(finalAngle * Mathf.Deg2Rad), Mathf.Sin(finalAngle * Mathf.Deg2Rad));

                    SpawnBullet(bulletPrefab, origin, dir, speed, damage, onSpawn);
                }
                shotTimer -= fireRate;
            }

            await UniTask.Yield(PlayerLoopTiming.Update, cancellationToken: token);
        }
    }

    public static async UniTask FireSplash(GameObject bulletPrefab, Transform originTr, Vector2 centerDirection, Vector2 angleRange, int amount, float fireRate, float firingTime, float speed, int damage, System.Threading.CancellationToken token, System.Action<GameObject> onSpawn = null)
    {
        float elapsed = 0f;
        float shotTimer = fireRate;
        float baseAngle = Mathf.Atan2(centerDirection.y, centerDirection.x) * Mathf.Rad2Deg;

        while (elapsed < firingTime)
        {
            if (token.IsCancellationRequested || originTr == null) return;

            float dt = Time.deltaTime;
            elapsed += dt;
            shotTimer += dt;

            while (shotTimer >= fireRate)
            {
                for (int i = 0; i < amount; i++)
                {
                    float angleOffset = Random.Range(-angleRange.x, angleRange.y);
                    float finalAngle = baseAngle + angleOffset;
                    Vector2 dir = new Vector2(Mathf.Cos(finalAngle * Mathf.Deg2Rad), Mathf.Sin(finalAngle * Mathf.Deg2Rad));

                    SpawnBullet(bulletPrefab, originTr.position, dir, speed, damage, onSpawn);
                }
                shotTimer -= fireRate;
            }

            await UniTask.Yield(PlayerLoopTiming.Update, cancellationToken: token);
        }
    }
}
