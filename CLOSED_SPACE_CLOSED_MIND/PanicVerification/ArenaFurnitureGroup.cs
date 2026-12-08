using System;
using UnityEngine;

namespace CreativeAI.Gameplay
{
    /// <summary>まとめて数を決めて置く家具の組（「背の高い家具を2〜4個」など）。1個ごとに候補から1つを選ぶ。</summary>
    [Serializable]
    public sealed class ArenaFurnitureGroup
    {
        [SerializeField]
        private ArenaFurnitureEntry[] _candidates = Array.Empty<ArenaFurnitureEntry>();

        [SerializeField]
        [Min(0)]
        private int _minCount;

        [SerializeField]
        [Min(0)]
        private int _maxCount;

        public ArenaFurnitureEntry[] Candidates => _candidates;
        public int MinCount => _minCount;
        public int MaxCount => Mathf.Max(_minCount, _maxCount);
    }
}
