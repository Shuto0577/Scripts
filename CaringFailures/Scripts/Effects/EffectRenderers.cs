using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// エフェクト用の Renderer（ParticleSystem・Trail・Line）の見分け。
    /// 物の見た目の範囲（Renderer の bounds）から形を測る処理は、これを除いてメッシュだけで測る。
    /// エフェクトの範囲は出ている粒で伸び縮みするため、物に子として付けると形の測定が狂う（柄の先端・接地の高さなど）。
    /// </summary>
    public static class EffectRenderers
    {
        public static bool IsEffect(Renderer renderer) =>
            renderer is ParticleSystemRenderer || renderer is TrailRenderer || renderer is LineRenderer;
    }
}
