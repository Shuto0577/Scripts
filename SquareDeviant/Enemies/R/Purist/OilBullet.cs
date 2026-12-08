using UnityEngine;
using Cysharp.Threading.Tasks;


[RequireComponent(typeof(Rigidbody2D))]
public class OilBullet : BulletBase
{
    [Header("油弾設定")]
    [SerializeField] private GameObject oilSplatterPrefab;
    [SerializeField] private float minBurstTime = 1.0f;
    [SerializeField] private float maxBurstTime = 3.0f;
    [SerializeField] private float speedSlowMultiplier = 0.5f;
    [SerializeField] private float slowDuration = 2.0f;

    protected override void Awake()
    {
        base.Awake();
    }

    protected override void OnEnable()
    {
        ScheduleBurst().Forget();
    }

    private async UniTaskVoid ScheduleBurst()
    {
        float delay = Random.Range(minBurstTime, maxBurstTime);
        await UniTask.Delay(System.TimeSpan.FromSeconds(delay),
            cancellationToken: this.GetCancellationTokenOnDestroy());
        Burst();
    }

    protected override void OnTriggerEnter2D(Collider2D other)
    {
        if (other.CompareTag("Player"))
        {
            var cs = other.GetComponent<CharacterStatus>();
            cs?.ApplySpeedModifier(speedSlowMultiplier, slowDuration);
        }

        if (other.gameObject.layer == LayerMask.NameToLayer("EdgeWall") ||
            other.gameObject.layer == LayerMask.NameToLayer("Default"))
        {
            Burst();
        }
    }

    private void Burst()
    {
        if (oilSplatterPrefab != null)
        {
            ObjectPoolManager.Instance.GetObject(oilSplatterPrefab, transform.position, Quaternion.identity);
        }
        ObjectPoolManager.Instance.Release(gameObject);
    }
}
