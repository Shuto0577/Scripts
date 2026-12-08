using UnityEngine;

namespace CreativeAI.Gameplay
{
    /// <summary>何も置かない円（プレイヤーとボスの出現位置の周り）。</summary>
    public readonly struct ArenaKeepClear
    {
        public readonly Vector2 Center;
        public readonly float Radius;

        public ArenaKeepClear(Vector2 center, float radius)
        {
            Center = center;
            Radius = radius;
        }
    }
}
