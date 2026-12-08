using UnityEngine;

/// <summary>
/// 敵のランク（エリート・ボス等）によって放出される視覚情報の粒度を変えるため、パーツごとの再生を個別に管理・統括する。
/// </summary>
public class DeathEffectController : MonoBehaviour
{
    [Header("各パーティクルパーツ")]
    [SerializeField] private ParticleSystem shockwavePS;
    [SerializeField] private ParticleSystem cubesPS;
    [SerializeField] private ParticleSystem sparksPS;
    [SerializeField] private ParticleSystem eliteLinesPS;

    public void PlayEffect(Color charaColor, bool isStrongChar)
    {
        ApplyColorToParticle(shockwavePS, charaColor);
        ApplyColorToParticle(cubesPS, charaColor);
        ApplyColorToParticle(sparksPS, charaColor);
        ApplyColorToParticle(eliteLinesPS, charaColor);

        if (shockwavePS != null) shockwavePS.Play();
        if (cubesPS != null) cubesPS.Play();
        if (sparksPS != null) sparksPS.Play();

        if (isStrongChar && eliteLinesPS != null)
        {
            eliteLinesPS.Play();
        }
    }

    private void ApplyColorToParticle(ParticleSystem ps, Color color)
    {
        if (ps == null) return;

        var main = ps.main;
        main.startColor = color;
    }
}