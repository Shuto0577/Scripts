using UnityEngine;
using Cysharp.Threading.Tasks;
using System.Threading;

[RequireComponent(typeof(SpriteRenderer))]
public class StarTwinkleController : MonoBehaviour
{
    [Header("サイズ設定")]
    [SerializeField] private float minScale = 0.5f;
    [SerializeField] private float maxScale = 1.5f;

    [SerializeField] private float minTwinkleTime = 0.5f;
    [SerializeField] private float maxTwinkleTime = 2.0f;

    [Header("HDR Color Settings")]
    [ColorUsage(true, true)]
    [SerializeField] private Color hdrColorOn = new Color(2f, 2f, 2f, 1f);
    [ColorUsage(true, true)]
    [SerializeField] private Color hdrColorOff = new Color(0f, 0f, 0f, 0f);

    private SpriteRenderer _spriteRenderer;
    private CancellationTokenSource _cts;

    private void Start()
    {
        _spriteRenderer = GetComponent<SpriteRenderer>();
        _cts = new CancellationTokenSource();

        _spriteRenderer.color = hdrColorOn;

        // 全ての星が同じ大きさになることによる不自然さを防ぐため、初期スケールにランダム性を持たせる
        float randomScale = Random.Range(minScale, maxScale);
        transform.localScale = new Vector3(randomScale, randomScale, 1f);

        TwinkleAsync(_cts.Token).Forget();
    }

    private void OnDestroy()
    {
        if (_cts != null)
        {
            _cts.Cancel();
            _cts.Dispose();
        }
    }

    private async UniTask TwinkleAsync(CancellationToken token)
    {
        while (!token.IsCancellationRequested)
        {
            // 複数の星が完全に同期して明滅するのを防ぎ、有機的な星空を表現するため
            float waitTime = Random.Range(minTwinkleTime, maxTwinkleTime);
            await UniTask.Delay(System.TimeSpan.FromSeconds(waitTime), cancellationToken: token);

            float duration = 1.0f;
            float timer = 0f;

            while (timer < duration)
            {
                timer += Time.deltaTime;
                _spriteRenderer.color = Color.Lerp(hdrColorOn, hdrColorOff, timer / duration);
                await UniTask.Yield(PlayerLoopTiming.Update, token);
            }

            timer = 0f;
            while (timer < duration)
            {
                timer += Time.deltaTime;
                _spriteRenderer.color = Color.Lerp(hdrColorOff, hdrColorOn, timer / duration);
                await UniTask.Yield(PlayerLoopTiming.Update, token);
            }
        }
    }
}
