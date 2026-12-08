using System.Collections.Generic;
using UnityEngine;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 検証用ステージに置く物の位置と向きを、乱数で決める。
    /// 置いた物どうし・縁との間は必ず <see cref="ArenaLayoutRequest.MinGap"/> 以上あけるので、
    /// 物が離れて点在する形になり、床のどこからでもどこへでも行ける（行き止まりの袋小路や、通れない細い隙間を作らない）。
    /// 何も置かない円（出現位置の周り）には掛からないようにする。
    /// 乱数は呼ぶ側が渡すので、同じシードなら同じ配置になる。
    /// </summary>
    public static class ArenaLayoutGenerator
    {
        /// <summary>条件に合う配置を作る。場所が見つからなかった物は置かない（数が下限を割ることがある）。</summary>
        public static List<ArenaPlacement> Generate(
            ArenaLayoutRequest request,
            System.Random random
        )
        {
            var placements = new List<ArenaPlacement>();
            foreach (ArenaItemGroup group in request.Groups)
            {
                if (group.Candidates.Count == 0)
                    continue;

                int count = random.Next(group.MinCount, group.MaxCount + 1);
                for (int i = 0; i < count; i++)
                {
                    ArenaItem item = group.Candidates[random.Next(group.Candidates.Count)];
                    if (
                        TryFindSpot(request, item, placements, random, out ArenaFootprint footprint)
                    )
                        placements.Add(new ArenaPlacement(item.Id, footprint));
                }
            }

            return placements;
        }

        private static bool TryFindSpot(
            ArenaLayoutRequest request,
            ArenaItem item,
            List<ArenaPlacement> placed,
            System.Random random,
            out ArenaFootprint footprint
        )
        {
            for (int attempt = 0; attempt < request.AttemptsPerItem; attempt++)
            {
                float yaw = (float)(random.NextDouble() * 360.0);
                // 中心は後で決めるので、まず回した後の大きさだけを知るために原点で作る
                var probe = new ArenaFootprint(Vector2.zero, item.Size, yaw);
                Vector2 extents = probe.BoundsHalfExtents;
                float marginX = extents.x + request.EdgeGap;
                float marginY = extents.y + request.EdgeGap;
                Rect area = request.Area;
                if (area.width < marginX * 2f || area.height < marginY * 2f)
                    continue;

                var center = new Vector2(
                    Lerp(area.xMin + marginX, area.xMax - marginX, random.NextDouble()),
                    Lerp(area.yMin + marginY, area.yMax - marginY, random.NextDouble())
                );
                var candidate = new ArenaFootprint(center, item.Size, yaw);
                if (IsFree(request, candidate, placed))
                {
                    footprint = candidate;
                    return true;
                }
            }

            footprint = default;
            return false;
        }

        private static bool IsFree(
            ArenaLayoutRequest request,
            ArenaFootprint candidate,
            List<ArenaPlacement> placed
        )
        {
            foreach (ArenaKeepClear keepClear in request.KeepClear)
            {
                if (candidate.DistanceTo(keepClear.Center) < keepClear.Radius)
                    return false;
            }

            foreach (ArenaPlacement other in placed)
            {
                if (!candidate.IsSeparatedFrom(other.Footprint, request.MinGap))
                    return false;
            }

            return true;
        }

        private static float Lerp(float from, float to, double t) => from + (to - from) * (float)t;
    }
}
