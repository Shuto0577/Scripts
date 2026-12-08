using UnityEngine;
using Cysharp.Threading.Tasks;

/// <summary>
/// Saber専用のスラッシュウェーブ弾。
/// SlashWaveBulletと同様の直進→ホーミング→直進の挙動だが、分裂処理は持たない。
/// 各コンボ段で1発ずつObjectPoolからスポーンする。
/// </summary>
public class SaberSlashWaveBullet : BulletBase
{
    [Header("波動設定")]
    public float homingDuration = 1.2f;
    public float homingStrength = 3.0f;
    public float straightDurationBefore = 0.2f;
    public float straightDurationAfter = 0.5f;
    public float speed = 12.0f;

    private Transform _target;

    /// <summary>
    /// 発射前にControllerから武器色を受け取って適用する。
    /// </summary>
    public void SetColor(Color color)
    {
        var sr = GetComponentInChildren<SpriteRenderer>();
        if (sr != null) sr.color = color;

        var rend = GetComponentInChildren<Renderer>();
        if (rend != null && rend.material.HasProperty("_GlowColor"))
            rend.material.SetColor("_GlowColor", color);
    }

    public void Initialize(Transform target)
    {
        _target = target;

        FireSequence().Forget();
    }

    private async UniTaskVoid FireSequence()
    {
        var token = this.GetCancellationTokenOnDestroy();

        // 射出直後のばらけのため
        float elapsed = 0f;
        while (elapsed < straightDurationBefore)
        {
            if (!gameObject.activeSelf) return;
            rb.linearVelocity = -transform.right * speed;
            elapsed += Time.deltaTime;
            await UniTask.Yield(PlayerLoopTiming.Update, token);
        }

        elapsed = 0f;
        while (elapsed < homingDuration)
        {
            if (!gameObject.activeSelf) return;
            if (_target != null)
            {
                Vector2 targetDir = (_target.position - transform.position).normalized;
                float angle = Mathf.Atan2(targetDir.y, targetDir.x) * Mathf.Rad2Deg;
                Quaternion targetRot = Quaternion.Euler(0, 0, angle + 180f);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, homingStrength * Time.deltaTime);
            }
            rb.linearVelocity = -transform.right * speed;
            elapsed += Time.deltaTime;
            await UniTask.Yield(PlayerLoopTiming.Update, token);
        }

        elapsed = 0f;
        while (elapsed < straightDurationAfter)
        {
            if (!gameObject.activeSelf) return;
            rb.linearVelocity = -transform.right * speed;
            elapsed += Time.deltaTime;
            await UniTask.Yield(PlayerLoopTiming.Update, token);
        }

        if (gameObject.activeSelf)
            ObjectPoolManager.Instance.Release(gameObject);
    }
}
