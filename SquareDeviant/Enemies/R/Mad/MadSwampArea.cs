using UnityEngine;
using Cysharp.Threading.Tasks;

public class MadSwampArea : MonoBehaviour
{
    [SerializeField] private float duration = 10f;
    [SerializeField] private float speedModifier = 0.5f;
    [SerializeField] private float fadeDuration = 1.0f;
    [SerializeField] private AudioClip swampSound;
    private Collider2D _col;
    private SpriteRenderer _sr;
    private bool _isFading = false;

    private void Awake()
    {
        _col = GetComponent<Collider2D>();
        _sr = GetComponent<SpriteRenderer>();
    }

    public void Initialize()
    {
        AudioManager.Instance.PlaySE(swampSound);
        _isFading = false;
        if (_col != null) _col.enabled = true;

        if (_sr != null)
        {
            Color c = _sr.color;
            c.a = 0.75f;
            _sr.color = c;
        }

        LifespanRoutine().Forget();
    }

    private async UniTaskVoid LifespanRoutine()
    {
        var token = this.GetCancellationTokenOnDestroy();
        try
        {
            float waitTime = Mathf.Max(0, duration - fadeDuration);
            await UniTask.Delay(System.TimeSpan.FromSeconds(waitTime), cancellationToken: token);

            _isFading = true;
            if (_col != null) _col.enabled = false;

            if (_sr != null)
            {
                float elapsed = 0f;
                Color startColor = _sr.color;
                while (elapsed < fadeDuration)
                {
                    elapsed += Time.deltaTime;
                    float t = elapsed / fadeDuration;
                    _sr.color = new Color(startColor.r, startColor.g, startColor.b, Mathf.Lerp(startColor.a, 0f, t));
                    await UniTask.Yield(PlayerLoopTiming.Update, token);
                }
            }
            else
            {
                await UniTask.Delay(System.TimeSpan.FromSeconds(fadeDuration), cancellationToken: token);
            }
        }
        catch (System.OperationCanceledException) { }
        finally
        {
            if (gameObject.activeInHierarchy) ObjectPoolManager.Instance.Release(gameObject);
        }
    }

    private void OnTriggerStay2D(Collider2D collision)
    {
        if (collision.CompareTag("Player"))
        {
            if (_isFading) return;

            var status = collision.GetComponent<CharacterStatus>() ?? collision.GetComponentInParent<CharacterStatus>();
            if (status != null)
            {
                // エリア内にいる間は0.15秒間だけSpeedを下げる（毎フレームStayで呼ばれるため上書きされ続ける）
                status.ApplySpeedModifier(speedModifier, 0.15f);
            }
        }
    }
}
