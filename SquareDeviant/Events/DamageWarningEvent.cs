using UnityEngine;
using UnityEngine.UI;
using Cysharp.Threading.Tasks;
using System.Threading;

/// <summary>
/// プレイヤーに自身の拠点（または重要オブジェクト）が危険な状態に陥ったことを視覚的・聴覚的に強く認知させるため。
/// 段階的なダメージによる難易度上昇や切迫感の演出を目的とする。
/// </summary>
public class DamageWarningEvent : MonoBehaviour
{
    [Header("グロー設定")]
    [Tooltip("グローさせる対象 Renderer（マテリアルに _GlowColor / _Intensity が必要）")]
    [SerializeField] private Renderer glowTarget;

    [Tooltip("グローの基準色（HDR）")]
    [ColorUsage(true, true)]
    [SerializeField] private Color glowColor = Color.red;

    [Tooltip("グロー最大 Intensity")]
    [SerializeField] private float maxIntensity = 5f;

    [Tooltip("1回の点滅にかかる時間（秒）")]
    [SerializeField] private float glowCycleDuration = 0.5f;

    [Tooltip("点滅回数")]
    [SerializeField] private int glowRepeatCount = 3;

    [Header("画面赤フラッシュ設定")]
    [Tooltip("画面全体を覆う赤い Image（UI Canvas 上に配置）")]
    [SerializeField] private SpriteRenderer screenRedOverlay;

    [Tooltip("フェードインにかかる時間（秒）")]
    [SerializeField] private float fadeInDuration = 0.3f;

    [Tooltip("フェードアウトにかかる時間（秒）")]
    [SerializeField] private float fadeOutDuration = 0.8f;

    [Tooltip("赤オーバーレイの最大アルファ値（0〜1）")]
    [Range(0f, 1f)]
    [SerializeField] private float maxOverlayAlpha = 0.4f;

    [Header("ブザー音設定")]
    [SerializeField] private AudioClip buzzerClip;

    [Header("スポナー連動設定")]
    [Tooltip("警告時に同時にスポーン上限を増やす対象のスポナー")]
    [SerializeField] private EnemySpawner targetSpawner;

    [Tooltip("一度の警告で増やすスポーン上限の数")]
    [SerializeField] private int increaseSpawnAmount = 1;

    private CancellationTokenSource _cts;
    private static readonly int GlowColorID = Shader.PropertyToID("_GlowColor");
    private static readonly int IntensityID = Shader.PropertyToID("_Intensity");


    /// <summary>
    /// 非同期処理の競合による視覚的破綻（エフェクトの多重再生による強度の異常加算など）を防ぐため、常に既存の処理をキャンセルして状態をリセットする。
    /// </summary>
    public void Play()
    {
        _cts?.Cancel();
        _cts?.Dispose();
        _cts = new CancellationTokenSource();

        if (targetSpawner != null && increaseSpawnAmount > 0)
        {
            targetSpawner.IncreaseMaxEnemies(increaseSpawnAmount);
        }

        RunAllEffects(_cts.Token).Forget();
    }

    public void Stop()
    {
        _cts?.Cancel();
        _cts?.Dispose();
        _cts = null;
        ResetEffects();
    }


    private void OnDisable()
    {
        Stop();
    }


    private async UniTaskVoid RunAllEffects(CancellationToken token)
    {
        try
        {
            if (buzzerClip != null)
                AudioManager.Instance.PlaySE(buzzerClip);

            await UniTask.WhenAll(
                GlowPulseLoop(token),
                ScreenRedFlash(token)
            );
        }
        catch (System.OperationCanceledException) { }
        finally
        {
            ResetEffects();
        }
    }

    private async UniTask GlowPulseLoop(CancellationToken token)
    {
        if (glowTarget == null) return;

        var mat = glowTarget.material;
        float half = glowCycleDuration * 0.5f;

        for (int i = 0; i < glowRepeatCount; i++)
        {
            float elapsed = 0f;
            while (elapsed < half)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / half);
                SetGlow(mat, Mathf.Lerp(0f, maxIntensity, t));
                await UniTask.Yield(PlayerLoopTiming.Update, cancellationToken: token);
            }

            elapsed = 0f;
            while (elapsed < half)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / half);
                SetGlow(mat, Mathf.Lerp(maxIntensity, 0f, t));
                await UniTask.Yield(PlayerLoopTiming.Update, cancellationToken: token);
            }
        }
    }

    private async UniTask ScreenRedFlash(CancellationToken token)
    {
        if (screenRedOverlay == null) return;

        for (int i = 0; i < glowRepeatCount; i++)
        {
            SetOverlayAlpha(0f);
            screenRedOverlay.gameObject.SetActive(true);

            float elapsed = 0f;
            while (elapsed < fadeInDuration)
            {
                elapsed += Time.deltaTime;
                SetOverlayAlpha(Mathf.Lerp(0f, maxOverlayAlpha, elapsed / fadeInDuration));
                await UniTask.Yield(PlayerLoopTiming.Update, cancellationToken: token);
            }
            SetOverlayAlpha(maxOverlayAlpha);

            elapsed = 0f;
            while (elapsed < fadeOutDuration)
            {
                elapsed += Time.deltaTime;
                SetOverlayAlpha(Mathf.Lerp(maxOverlayAlpha, 0f, elapsed / fadeOutDuration));
                await UniTask.Yield(PlayerLoopTiming.Update, cancellationToken: token);
            }

            SetOverlayAlpha(0f);
            screenRedOverlay.gameObject.SetActive(false);
        }
    }

    private void SetGlow(Material mat, float intensity)
    {
        // シェーダー側でのHDRカラーの計算モデル（baseColor * intensity）に合わせることで、他のグローエフェクトと描画の仕様を統一し、マテリアルの使い回しを可能にするため。
        mat.SetColor(GlowColorID, glowColor * intensity);
        mat.SetFloat(IntensityID, intensity);
    }

    private void SetOverlayAlpha(float alpha)
    {
        if (screenRedOverlay == null) return;
        Color c = screenRedOverlay.color;
        c.a = alpha;
        screenRedOverlay.color = c;
    }

    private void ResetEffects()
    {
        if (glowTarget != null)
        {
            var mat = glowTarget.material;
            SetGlow(mat, 0f);
        }

        if (screenRedOverlay != null)
        {
            SetOverlayAlpha(0f);
            screenRedOverlay.gameObject.SetActive(false);
        }
    }
}
