using System;
using UnityEngine;

namespace CreativeAI.Gameplay
{
    /// <summary>検証用ステージに置く家具1種類（モデルと、置く時の倍率）。</summary>
    [Serializable]
    public sealed class ArenaFurnitureEntry
    {
        [Tooltip("置くモデル（Art/Models/Environment の .glb など）")]
        [SerializeField]
        private GameObject _model;

        [Tooltip(
            "置く時の倍率。モデルは実寸なので、2.5倍のプレイヤーに合わせて大きくする（フィールドの椅子は3倍）"
        )]
        [SerializeField]
        [Min(0.01f)]
        private float _scale = 3f;

        public GameObject Model => _model;
        public float Scale => _scale;
    }
}
