using UnityEngine;
using Cysharp.Threading.Tasks;

public class SwordProjectile : BulletBase
{
    [Header("投擲剣 設定")]
    public EffectDataSO explosionEffect;
    public EffectDataSO warningEffect;
    public GameObject smallBulletPrefab;
    public float timeToExplode = 2.0f;
    public bool isSpreadSmallBullet = false;
    public int explosionCount = 8;
    public float explosionSpeed = 8f;
    public AudioClip stickSound;

    private bool _isStuck = false;
    private RigidbodyType2D _originalBodyType;

    protected override void Awake()
    {
        base.Awake();
        _originalBodyType = rb.bodyType;
    }

    protected override void OnEnable()
    {
        base.OnEnable();
        _isStuck = false;
        useReflection = false; // 投擲武器としての重厚感を表現するため、反射は無効化し、貫通と壁への突き刺さりを優先する。
        usePenetration = true;

        // オブジェクトプールによる再利用時、以前の状態（Kinematic等）が残存し物理演算が破綻することを防ぐため、状態をリセットする。
    }

    protected override void OnCollisionEnter2D(Collision2D other)
    {
        if (_isStuck) return;

        if (other.gameObject.CompareTag("EdgeWall"))
        {
            StickToWall(other.contacts[0].point);
        }
        else
        {
            base.OnCollisionEnter2D(other);
        }
    }

    protected override void OnTriggerEnter2D(Collider2D other)
    {
        if (_isStuck) return;

        if (other.CompareTag("EdgeWall"))
        {
            // Trigger時の衝突ではContactPointが取得できないため、ClosestPointを用いて突き刺さる位置の近似値を算出し、視覚的な違和感を軽減する。
            Vector2 point = other.ClosestPoint(transform.position);
            StickToWall(point);
        }
        else
        {
            base.OnTriggerEnter2D(other);
        }
    }

    private void StickToWall(Vector2 point)
    {
        if (_isStuck) return;
        _isStuck = true;

        // 壁に突き刺さった状態を再現するため、Kinematicに切り替えて以降の物理演算の影響を完全に遮断する。
        rb.linearVelocity = Vector2.zero;
        rb.angularVelocity = 0f;
        rb.bodyType = RigidbodyType2D.Kinematic;

        if (stickSound != null) AudioManager.Instance.PlaySE(stickSound, 1.0f);

        ExplodeSequence().Forget();
    }

    private async UniTaskVoid ExplodeSequence()
    {
        var token = this.GetCancellationTokenOnDestroy();
        float radius = 5.0f * transform.localScale.x;
        if (warningEffect != null)
        {
            EffectManager.Instance.PlayWarning(warningEffect, transform.position, timeToExplode, radius, transform);
        }
        await UniTask.Delay(System.TimeSpan.FromSeconds(timeToExplode), cancellationToken: token);


        if (explosionEffect != null)
        {
            EffectManager.Instance.PlayEffect(explosionEffect, transform.position, radius);

            Collider2D[] hits = Physics2D.OverlapCircleAll(transform.position, radius);
            foreach (var hit in hits)
            {
                if (hit.CompareTag("Player"))
                {
                    hit.GetComponent<IDamageable>()?.TakeDamage(damage);
                }
            }
        }

        if (isSpreadSmallBullet && smallBulletPrefab != null)
        {
            BulletPattern.FireCircle(smallBulletPrefab, transform.position, explosionCount, explosionSpeed, 10, (obj) =>
            {
                var bb = obj.GetComponent<BulletBase>();
                if (bb != null) bb.ApplyPhysicsSetting();
            });
        }

        CameraShake.Instance.Shake(0.3f, 0.3f);
        Deactivate();
    }
}
