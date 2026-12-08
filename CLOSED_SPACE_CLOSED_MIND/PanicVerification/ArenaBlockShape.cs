using System;
using UnityEngine;

namespace CreativeAI.Gameplay
{
    /// <summary>検証用ステージに置く、箱形の障害物1種類（柱・薄い壁）の大きさと数。</summary>
    [Serializable]
    public sealed class ArenaBlockShape
    {
        [Tooltip("横幅・高さ・奥行き（m）")]
        [SerializeField]
        private Vector3 _size = new Vector3(2f, 8f, 2f);

        [SerializeField]
        [Min(0)]
        private int _minCount;

        [SerializeField]
        [Min(0)]
        private int _maxCount;

        public Vector3 Size => _size;
        public int MinCount => _minCount;
        public int MaxCount => Mathf.Max(_minCount, _maxCount);
    }
}
