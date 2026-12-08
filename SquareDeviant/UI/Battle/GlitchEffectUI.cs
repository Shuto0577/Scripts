using UnityEngine;
using UnityEngine.UI;
using Cysharp.Threading.Tasks;
using System;
using System.Threading;
using Random = UnityEngine.Random;

public class GlitchEffectUI : MonoBehaviour
{
    [Header("UI設定")]
    [Tooltip("砂嵐を表示する対象のRawImage")]
    [SerializeField] private RawImage targetImage;
    [Tooltip("ユーザーが指定する既存のノイズテクスチャ")]
    [SerializeField] private Texture2D noiseTexture;

    [Header("エフェクト設定")]
    [Tooltip("ノイズが表示される最小間隔（秒）")]
    [SerializeField] private float minInterval = 0.5f;
    [Tooltip("ノイズが表示される最大間隔（秒）")]
    [SerializeField] private float maxInterval = 3.0f;
    [Tooltip("ノイズが表示されている時間（秒）")]
    [SerializeField] private float duration = 0.1f;
    [Tooltip("ノイズの透明度（0.0 〜 1.0）")]
    [SerializeField] private float noiseAlpha = 0.5f;

    private CancellationTokenSource _cts;

    private void OnEnable()
    {
        if (targetImage != null)
        {
            SetImageAlpha(0f);
            
            if (noiseTexture != null)
            {
                targetImage.texture = noiseTexture;
            }
        }

        _cts?.Cancel();
        _cts?.Dispose();
        _cts = new CancellationTokenSource();
        
        GlitchLoop(_cts.Token).Forget();
    }

    private void OnDisable()
    {
        _cts?.Cancel();
        _cts?.Dispose();
        _cts = null;

        if (targetImage != null)
        {
            SetImageAlpha(0f);
        }
    }

    private async UniTaskVoid GlitchLoop(CancellationToken token)
    {
        if (targetImage == null) return;

        try
        {
            while (!token.IsCancellationRequested)
            {
                // ゲームオーバー演出中でTime.timeScaleが0になるため、影響を受けないようignoreTimeScale = trueを指定する
                float waitTime = Random.Range(minInterval, maxInterval);
                await UniTask.Delay(TimeSpan.FromSeconds(waitTime), ignoreTimeScale: true, cancellationToken: token);

                SetImageAlpha(noiseAlpha);

                await UniTask.Delay(TimeSpan.FromSeconds(duration), ignoreTimeScale: true, cancellationToken: token);

                SetImageAlpha(0f);
            }
        }
        catch (OperationCanceledException)
        {
        }
    }

    private void SetImageAlpha(float alpha)
    {
        if (targetImage != null)
        {
            Color c = targetImage.color;
            c.a = alpha;
            targetImage.color = c;
        }
    }
}
