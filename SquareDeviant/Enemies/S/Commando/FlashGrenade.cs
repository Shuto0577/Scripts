using UnityEngine;
using Cysharp.Threading.Tasks;

public class FlashGrenade : MonoBehaviour
{
    [Tooltip("転がる時間（秒）")]
    public float rollDuration = 1.0f;
    [Tooltip("爆発（閃光）までの遅延（秒）")]
    public float fuseTime = 1.5f;
    [Tooltip("閃光エフェクトのPrefab (MadScreenFlashと同じもの)")]
    public GameObject flashEffectPrefab;
    public AudioClip fuseSound;

    private Rigidbody2D _rb;

    private void Awake()
    {
        _rb = GetComponent<Rigidbody2D>();
    }

    public void Launch(Vector2 initialVelocity)
    {
        if (_rb != null) _rb.linearVelocity = initialVelocity;
        RollAndFlash().Forget();
    }

    private async UniTaskVoid RollAndFlash()
    {
        var token = this.GetCancellationTokenOnDestroy();
        float elapsed = 0f;
        Vector2 startVelocity = _rb != null ? _rb.linearVelocity : Vector2.zero;

        try
        {
            while (elapsed < rollDuration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / rollDuration);
                if (_rb != null)
                    _rb.linearVelocity = Vector2.Lerp(startVelocity, Vector2.zero, t);

                await UniTask.Yield(PlayerLoopTiming.Update, token);
            }

            if (_rb != null) _rb.linearVelocity = Vector2.zero;

            if (fuseSound != null) AudioManager.Instance.PlaySE(fuseSound);

            await UniTask.Delay(
                System.TimeSpan.FromSeconds(fuseTime - rollDuration),
                cancellationToken: token);

            if (flashEffectPrefab != null)
            {
                GameObject fx = ObjectPoolManager.Instance.GetObject(
                    flashEffectPrefab, transform.position, Quaternion.identity);

                var flash = fx.GetComponent<MadScreenFlash>();
                if (flash != null) flash.Initialize();
            }
        }
        catch (System.OperationCanceledException) { }
        finally
        {
            if (gameObject.activeInHierarchy)
                ObjectPoolManager.Instance.Release(gameObject);
        }
    }
}
