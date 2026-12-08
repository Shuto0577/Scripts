using UnityEngine;
using Cysharp.Threading.Tasks;
using System.Threading;

/// <summary>
/// Cleaner ボス S3攻撃で出現する手下（SubCleaner）コントローラー。
/// 画面端の指定位置にスポーンし、一定時間待機後に指定方向へ突進する。
/// 突進中は両サイドへ弾を撃ち、壁をすり抜けて画面外で消滅する。
/// 倒されても次のグループ出現時に ObjectPool から復活できる。
/// </summary>
[RequireComponent(typeof(Rigidbody2D))]
[RequireComponent(typeof(EnemyStatus))]
public class CleanerSubController : S_EnemyBaseController
{
    [Header("弾設定")]
    [SerializeField] private GameObject bubbleBulletPrefab;

    private int _attackPower = 10;
    private CancellationTokenSource _cts;

    protected override void OnEnable()
    {
        base.OnEnable();
        _cts = new CancellationTokenSource();

        // プールから再利用された際にHPをリセット
        if (Status != null) Status.ResetHp();
    }

    protected override void OnDisable()
    {
        base.OnDisable();
        _cts?.Cancel();
        _cts?.Dispose();
        _cts = null;
    }

    /// <summary>
    /// S3 手下の初期化と突進シーケンスの開始。
    /// </summary>
    /// <param name="dir">突進する方向</param>
    /// <param name="speed">突進速度</param>
    /// <param name="waitTime">出現してからの待機時間</param>
    /// <param name="attackPower">弾の攻撃力</param>
    public void InitializeAndRush(Vector3 dir, float speed, float waitTime, int attackPower)
    {
        _attackPower = attackPower;

        float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
        transform.rotation = Quaternion.Euler(0, 0, angle + 90f);

        RushRoutine(dir, speed, waitTime, _cts.Token).Forget();
    }

    private async UniTaskVoid RushRoutine(Vector3 dir, float speed, float waitTime, CancellationToken token)
    {
        try
        {
            await UniTask.Delay(System.TimeSpan.FromSeconds(waitTime), cancellationToken: token);

            float fireInterval = 0.3f;
            float fireTimer = 0f;

            while (true)
            {
                if (!gameObject.activeSelf) break;

                float dt = Time.deltaTime;
                transform.position += dir * speed * dt;
                fireTimer += dt;

                if (fireTimer >= fireInterval && bubbleBulletPrefab != null)
                {
                    fireTimer = 0f;

                    Vector2 rightBase = new Vector2(dir.y, -dir.x);
                    Vector2 leftBase = new Vector2(-dir.y, dir.x);

                    Vector2 rightDir = (rightBase + (Vector2)dir * Random.Range(-0.5f, 0.5f)).normalized;
                    Vector2 leftDir = (leftBase + (Vector2)dir * Random.Range(-0.5f, 0.5f)).normalized;

                    BulletPattern.FireLine(bubbleBulletPrefab, transform.position, 1, rightDir, 5f, 0f, _attackPower, (obj) =>
                    {
                        var b = obj.GetComponent<BulletBase>();
                        if (b != null) { b.useGravity = false; b.ApplyPhysicsSetting(); }
                    });

                    BulletPattern.FireLine(bubbleBulletPrefab, transform.position, 1, leftDir, 5f, 0f, _attackPower, (obj) =>
                    {
                        var b = obj.GetComponent<BulletBase>();
                        if (b != null) { b.useGravity = false; b.ApplyPhysicsSetting(); }
                    });
                }

                Vector3 pos = transform.position;
                if (pos.x < minScreenX - 5f || pos.x > maxScreenX + 5f || pos.y < minScreenY - 5f || pos.y > maxScreenY + 5f)
                {
                    ObjectPoolManager.Instance.Release(gameObject);
                    break;
                }

                await UniTask.Yield(PlayerLoopTiming.Update, token);
            }
        }
        catch (System.OperationCanceledException)
        {
        }
    }
}
