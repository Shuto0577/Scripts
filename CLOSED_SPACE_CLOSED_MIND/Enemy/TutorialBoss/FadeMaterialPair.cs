using System;
using UnityEngine;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 不透明な体のマテリアルと、同じ見た目の透明版・穴あき版の組。<see cref="TBossSmokeFade"/> が使う。
    /// </summary>
    [Serializable]
    public struct FadeMaterialPair
    {
        [Tooltip("普段の（不透明な）マテリアル")]
        [SerializeField]
        private Material _original;

        [Tooltip("同じ見た目の透明版（URP Lit の Surface Type を Transparent にしたもの）")]
        [SerializeField]
        private Material _fade;

        [Tooltip(
            "同じ見た目の穴あき版（IllusionBodyHole シェーダー）。幻影を殴った時に、当たった所に穴を開けるのに使う"
        )]
        [SerializeField]
        private Material _hole;

        public Material Original => _original;

        public Material Fade => _fade;

        public Material Hole => _hole;
    }
}
