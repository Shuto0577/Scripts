using UnityEngine;
using Cysharp.Threading.Tasks;
using System.Threading;

public class BirdFlightController : MonoBehaviour
{
    public enum BirdType
    {
        Sparrow,
        Crow
    }

    [Header("飛行設定")]
    [SerializeField] private BirdType birdType;
    [SerializeField] private float speed = 5f;

    private float lifeTime = 8f;

    private float _timeSinceSpawn;
    private float _startY;
    private CancellationTokenSource _cts;

    private void Start()
    {
        _startY = transform.position.y;
        _cts = new CancellationTokenSource();

        switch (birdType)
        {
            case BirdType.Sparrow:
                SparrowFlightAsync(_cts.Token).Forget();
                break;
            case BirdType.Crow:
                CrowFlightAsync(_cts.Token).Forget();
                break;
        }
    }

    private void Update()
    {
        transform.position += Vector3.right * (speed * Time.deltaTime);

        // オブジェクトの増殖によるメモリとCPU負荷の肥大化を防ぐため
        _timeSinceSpawn += Time.deltaTime;
        if (_timeSinceSpawn > lifeTime)
        {
            Destroy(gameObject);
        }
    }

    private void OnDestroy()
    {
        if (_cts != null)
        {
            _cts.Cancel();
            _cts.Dispose();
        }
    }

    private async UniTask SparrowFlightAsync(CancellationToken token)
    {
        while (!token.IsCancellationRequested)
        {
            // スズメの細かく素早い羽ばたきを表現するための時間固定値
            float flapDuration = 0.3f;
            float flapTimer = 0f;
            while (flapTimer < flapDuration)
            {
                flapTimer += Time.deltaTime;
                transform.position += Vector3.up * (2f * Time.deltaTime);
                await UniTask.Yield(PlayerLoopTiming.Update, token);
            }

            float glideDuration = Random.Range(0.5f, 1.0f);
            float glideTimer = 0f;
            float verticalVelocity = 0f;
            while (glideTimer < glideDuration)
            {
                glideTimer += Time.deltaTime;
                // スズメの緩やかな滑空を表現するため、実際の重力(9.8)の半分を適用する
                verticalVelocity -= 9.8f * 0.5f * Time.deltaTime;
                transform.position += Vector3.up * (verticalVelocity * Time.deltaTime);
                await UniTask.Yield(PlayerLoopTiming.Update, token);
            }
        }
    }

    private async UniTask CrowFlightAsync(CancellationToken token)
    {
        while (!token.IsCancellationRequested)
        {
            float yOffset = Mathf.Sin(Time.time * 2f) * 0.5f;
            Vector3 pos = transform.position;
            pos.y = Mathf.Lerp(pos.y, _startY + yOffset, Time.deltaTime * 2f);
            transform.position = pos;

            await UniTask.Yield(PlayerLoopTiming.Update, token);
        }
    }
}
