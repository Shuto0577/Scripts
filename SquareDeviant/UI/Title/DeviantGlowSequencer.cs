using UnityEngine;
using Cysharp.Threading.Tasks;
using System.Threading;
using System;

/// <summary>
/// Deviant文字の出現に合わせて視線を誘導するため、輝度を動的に変化させる演出を担当する。
/// </summary>
[RequireComponent(typeof(SpriteRenderer))]
public class DeviantGlowSequencer : MonoBehaviour
{
    [Header("発光色設定")]
    [ColorUsage(true, true)]
    [SerializeField] private Color peakColor = new Color(5f, 5f, 5f, 1f);
    [ColorUsage(true, true)]
    [SerializeField] private Color steadyColor = new Color(2f, 2f, 2f, 1f);

    [Header("発光タイミング設定")]
    [SerializeField] private float riseDuration = 0.3f;
    [SerializeField] private float fallDuration = 1.0f;

    private SpriteRenderer _spriteRenderer;
    private Material _material;

    private void Awake()
    {
        _spriteRenderer = GetComponent<SpriteRenderer>();
        // 同一マテリアルを使用する他のオブジェクトの発光状態まで変わってしまうのを防ぐため、個別のインスタンスを保持する
        _material = _spriteRenderer.material;
    }

    private void OnDestroy()
    {
        // メモリリークを防ぐため
        if (_material != null) Destroy(_material);
    }

    /// <summary>
    /// スキップ操作が行われた際にも発光状態が中途半端に残らないよう、finallyで確実に定常状態へ移行させる設計としている。
    /// </summary>
    public async UniTask PlayGlowSequenceAsync(CancellationToken token)
    {
        ApplyColor(steadyColor);

        await UniTask.Delay(System.TimeSpan.FromSeconds(1f), cancellationToken: token);
        try
        {
            float timer = 0f;
            while (timer < riseDuration)
            {
                timer += Time.deltaTime;
                ApplyColor(Color.Lerp(steadyColor, peakColor, timer / riseDuration));
                await UniTask.Yield(PlayerLoopTiming.Update, token);
            }
            ApplyColor(peakColor);

            timer = 0f;
            while (timer < fallDuration)
            {
                timer += Time.deltaTime;
                ApplyColor(Color.Lerp(peakColor, steadyColor, timer / fallDuration));
                await UniTask.Yield(PlayerLoopTiming.Update, token);
            }
        }
        catch (OperationCanceledException)
        {
            // スキップ時の不自然な発光残りを防ぐため
        }
        finally
        {
            ApplyColor(steadyColor);
        }
    }

    public void SkipToSteady()
    {
        if (_spriteRenderer == null) _spriteRenderer = GetComponent<SpriteRenderer>();
        if (_material == null) _material = _spriteRenderer.material;
        ApplyColor(steadyColor);
    }

    private void ApplyColor(Color color)
    {
        _spriteRenderer.color = color;
        _material.SetColor("_GlowColor", color);
        // 個別のカラーチャンネルごとに発光強度を手動調整する煩雑さを避けるため、グレースケール値を基準にして自動算出させる
        _material.SetFloat("_Intensity", color.grayscale);
    }
}
