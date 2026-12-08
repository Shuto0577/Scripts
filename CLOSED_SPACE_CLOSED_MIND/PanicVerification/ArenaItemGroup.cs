using System.Collections.Generic;

namespace CreativeAI.Gameplay
{
    /// <summary>まとめて数を決めて置く物の組（「背の低い家具を13〜21個」など）。1個ごとに候補から1つを選ぶ。</summary>
    public sealed class ArenaItemGroup
    {
        public readonly IReadOnlyList<ArenaItem> Candidates;
        public readonly int MinCount;
        public readonly int MaxCount;

        public ArenaItemGroup(IReadOnlyList<ArenaItem> candidates, int minCount, int maxCount)
        {
            Candidates = candidates;
            MinCount = minCount;
            MaxCount = maxCount;
        }
    }
}
