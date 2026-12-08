using UnityEngine;

namespace CreativeAI.Gameplay
{
    /// <summary>検証用ステージの配置で、置く物1種類（床に占める大きさ）。</summary>
    public sealed class ArenaItem
    {
        /// <summary>配置結果から、何を置くかを引くための番号。</summary>
        public readonly int Id;

        /// <summary>回す前の横幅・奥行き（m）。</summary>
        public readonly Vector2 Size;

        public ArenaItem(int id, Vector2 size)
        {
            Id = id;
            Size = size;
        }
    }
}
