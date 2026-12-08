using UnityEngine;
using Cysharp.Threading.Tasks;

public class MadScreenFlash : MonoBehaviour
{
    [SerializeField] private float flashTime = 1f;
    [SerializeField] private AudioClip flashSound;
    private SpriteRenderer _sr;

    private void Awake()
    {
        _sr = GetComponent<SpriteRenderer>();
    }

    public void Initialize()
    {
        if (_sr == null)
        {
            ObjectPoolManager.Instance.Release(gameObject, 5f);
            return;
        }

        Vector3 initialScale = Vector3.one;
        transform.localScale = initialScale;

        Color c = _sr.color;
        c.a = 1f;
        _sr.color = c;

        FlashRoutine(initialScale).Forget();
    }

    private async UniTaskVoid FlashRoutine(Vector3 initialScale)
    {
        var token = this.GetCancellationTokenOnDestroy();
        try
        {
            AudioManager.Instance.PlaySE(flashSound);

            Vector3 targetScale = initialScale * 30f;
            float expandDuration = 0.5f;
            float fadeDuration = 1.0f;
            float elapsed = 0f;

            while (elapsed < expandDuration)
            {
                elapsed += Time.deltaTime;
                transform.localScale = Vector3.Lerp(initialScale, targetScale, elapsed / expandDuration);
                await UniTask.Yield(PlayerLoopTiming.Update, cancellationToken: token);
            }

            await UniTask.Delay(System.TimeSpan.FromSeconds(flashTime), cancellationToken: token);
            elapsed = 0f;
            while (elapsed < fadeDuration)
            {
                elapsed += Time.deltaTime;
                Color c = _sr.color;
                c.a = Mathf.Lerp(1f, 0f, elapsed / fadeDuration);
                _sr.color = c;
                await UniTask.Yield(PlayerLoopTiming.Update, cancellationToken: token);
            }
        }
        catch (System.OperationCanceledException) { }
        finally
        {
            if (gameObject.activeInHierarchy)
            {
                ObjectPoolManager.Instance.Release(gameObject);
            }
        }
    }
}
