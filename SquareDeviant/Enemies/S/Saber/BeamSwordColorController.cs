using UnityEngine;

[RequireComponent(typeof(Renderer))]
public class BeamSwordColorController : MonoBehaviour
{
    [Header("グロー設定")]
    [Tooltip("HDRグロー強度（明るさを確保する乗数）")]
    public float glowIntensity = 4f;

    [Tooltip("色相の候補（0〜1の範囲、灰色を避けるため最低彩度しきい値を超えるものだけ使う）")]
    public float minSaturation = 0.7f;

    [Tooltip("明度の最低値")]
    public float minValue = 0.8f;

    private Renderer _renderer;
    private SaberController _controller;

    private void Awake()
    {
        _renderer = GetComponent<Renderer>();
        _controller = GetComponentInParent<SaberController>();
    }

    private void OnEnable()
    {
        Color chosen = GenerateBrightVividColor();
        ApplyColor(chosen);

        if (_controller != null)
            _controller.weaponColor = chosen;
    }

    private Color GenerateBrightVividColor()
    {
        // 最大試行回数を設けて無限ループを防ぐ
        for (int attempt = 0; attempt < 30; attempt++)
        {
            float hue = Random.value;
            float sat = Random.Range(minSaturation, 1.0f);
            float val = Random.Range(minValue, 1.0f);

            Color baseColor = Color.HSVToRGB(hue, sat, val);

            float maxC = Mathf.Max(baseColor.r, Mathf.Max(baseColor.g, baseColor.b));
            float minC = Mathf.Min(baseColor.r, Mathf.Min(baseColor.g, baseColor.b));
            if ((maxC - minC) < 0.15f) continue;

            return baseColor;
        }

        return Color.red;
    }

    private void ApplyColor(Color color)
    {
        if (_renderer == null) return;

        if (_renderer.material.HasProperty("_GlowColor"))
            _renderer.material.SetColor("_GlowColor", color);
            
        if (_renderer.material.HasProperty("_Intensity"))
            _renderer.material.SetFloat("_Intensity", glowIntensity);

        var sr = GetComponent<SpriteRenderer>();
        if (sr != null) sr.color = color;
    }
}
