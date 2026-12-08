using System;
using UnityEngine;

namespace CaringFailures.EditorTools
{
    /// <summary>ライト1灯の影設定。影設定ツールで読み書き・プリセット保存する単位。</summary>
    [Serializable]
    public struct LightShadowState
    {
        public LightShadows Shadows;

        [Tooltip("URP の影の解像度段階。0=Low / 1=Medium / 2=High")]
        public int ResolutionTier;

        [Range(0f, 1f)] public float Strength;
    }
}
