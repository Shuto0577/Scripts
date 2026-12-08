using UnityEngine;

namespace CreativeAI.Gameplay
{
    /// <summary>配置結果1個。</summary>
    public readonly struct ArenaPlacement
    {
        public readonly int ItemId;
        public readonly ArenaFootprint Footprint;

        public ArenaPlacement(int itemId, ArenaFootprint footprint)
        {
            ItemId = itemId;
            Footprint = footprint;
        }
    }
}
