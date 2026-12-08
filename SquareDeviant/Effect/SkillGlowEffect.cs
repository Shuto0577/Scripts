using UnityEngine;
using UnityEngine.UI;
using Cysharp.Threading.Tasks;
using System.Threading;

[RequireComponent(typeof(Image))]
public class SkillGlowEffect : MonoBehaviour
{
    [Header("マテリアル プロパティ名")]
    [SerializeField] private string _colorPropName = "_GlowColor";
    [SerializeField] private string _intensityPropName = "_Intensity";

    [Header("光の色と強さ設定")]
    // ブルーム効果を適用し、スキルの発動可能状態を視覚的に強調するためHDRカラーを使用する
    [ColorUsage(true, true)]
    [SerializeField] private Color _glowColor = Color.white;
    [SerializeField] private float _baseGlow = 1.0f;
    [SerializeField] private float _peakGlow = 5.0f;
    [SerializeField] private float _decayDuration = 0.5f;

    private Image _image;
    private Material _materialInstance;
    private int _colorPropId;
    private int _intensityPropId;
    private bool _isReady = false;
    private CancellationTokenSource _cts;

    private void Awake()
    {
        _image = GetComponent<Image>();
        _colorPropId = Shader.PropertyToID(_colorPropName);
        _intensityPropId = Shader.PropertyToID(_intensityPropName);

        if (_image.material != null)
        {
            // 他のUI要素へマテリアルのパラメータ変更が波及するのを防ぐため、インスタンスを複製して独立させる
            _materialInstance = new Material(_image.material);
            _image.material = _materialInstance;

            _materialInstance.SetColor(_colorPropId, _glowColor);
        }
        else
        {
            Debug.LogError("Imageにマテリアルが設定されていません。光の演出は無効になります。", gameObject);
            enabled = false;
        }
    }

    private void Start()
    {
        if (_isReady)
        {
            SetGlowStrength(_baseGlow);
        }
        else
        {
            SetGlowStrength(0f);
        }
    }

    public void PlayReadyEffect()
    {
        _isReady = true;

        SetGlowStrength(_peakGlow);

        _cts?.Cancel();
        _cts = CancellationTokenSource.CreateLinkedTokenSource(this.GetCancellationTokenOnDestroy());
        DecayGlowRoutine(_cts.Token).Forget();
    }

    public void SetReadyStatus(bool isReady)
    {
        _isReady = isReady;

        _cts?.Cancel();
        _cts = null;

        if (isReady)
        {
            SetGlowStrength(_baseGlow);
        }
        else
        {
            SetGlowStrength(0f);
        }
    }

    private async UniTaskVoid DecayGlowRoutine(CancellationToken token)
    {
        float startTime = Time.time;
        float elapsed = 0f;

        while (elapsed < _decayDuration && _isReady)
        {
            elapsed = Time.time - startTime;
            float t = elapsed / _decayDuration;

            // リニアな減衰による不自然さを解消するため、Ease-Out Quadを適用して光の余韻を滑らかにする
            t = t * (2f - t);

            float currentGlow = Mathf.Lerp(_peakGlow, _baseGlow, t);
            SetGlowStrength(currentGlow);

            await UniTask.Yield(PlayerLoopTiming.Update, token);
        }

        if (_isReady)
        {
            SetGlowStrength(_baseGlow);
        }
    }

    private void SetGlowStrength(float strength)
    {
        if (_materialInstance != null)
        {
            _materialInstance.SetFloat(_intensityPropId, strength);
        }
    }

    private void OnDestroy()
    {
        if (_materialInstance != null)
        {
            Destroy(_materialInstance);
        }
        _cts?.Cancel();
        _cts?.Dispose();
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        if (_materialInstance != null && Application.isPlaying)
        {
            _materialInstance.SetColor(Shader.PropertyToID(_colorPropName), _glowColor);
        }
    }
#endif
}