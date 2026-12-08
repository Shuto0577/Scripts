using System.Collections.Generic;
using CreativeAI.Gameplay;
using NUnit.Framework;
using UnityEngine;

namespace CreativeAI.Tests.EditMode
{
    /// <summary>
    /// 検証用ステージの配置が、すき間・縁・出現位置の決まりを守り、どこへでも行けるかの検証。
    /// </summary>
    public class ArenaLayoutGeneratorTests
    {
        private const float MinGap = 3.5f;
        private const float EdgeGap = 3.5f;
        private const float BodyRadius = 1.25f;
        private const float KeepClearRadius = 8f;

        private static readonly Rect Area = new Rect(-20f, -45f, 40f, 90f);
        private static readonly Vector2 PlayerSpawn = new Vector2(0f, -38f);
        private static readonly Vector2 BossSpawn = new Vector2(1f, 39f);

        private static ArenaLayoutRequest CreateRequest()
        {
            var request = new ArenaLayoutRequest
            {
                Area = Area,
                MinGap = MinGap,
                EdgeGap = EdgeGap,
            };
            request.KeepClear.Add(new ArenaKeepClear(PlayerSpawn, KeepClearRadius));
            request.KeepClear.Add(new ArenaKeepClear(BossSpawn, KeepClearRadius));
            request.Groups.Add(Group(10f, 0.6f, 2, 4, id: 0));
            request.Groups.Add(Group(2f, 2f, 3, 5, id: 1));
            request.Groups.Add(Group(4.8f, 1.6f, 15, 25, id: 2));
            return request;
        }

        private static ArenaItemGroup Group(float width, float depth, int min, int max, int id) =>
            new ArenaItemGroup(new[] { new ArenaItem(id, new Vector2(width, depth)) }, min, max);

        private static List<ArenaPlacement> Generate(int seed) =>
            ArenaLayoutGenerator.Generate(CreateRequest(), new System.Random(seed));

        [Test]
        public void 同じシードなら同じ配置になる()
        {
            List<ArenaPlacement> first = Generate(1234);
            List<ArenaPlacement> second = Generate(1234);

            Assert.AreEqual(first.Count, second.Count);
            for (int i = 0; i < first.Count; i++)
            {
                Assert.AreEqual(first[i].ItemId, second[i].ItemId);
                Assert.AreEqual(first[i].Footprint.Center, second[i].Footprint.Center);
                Assert.AreEqual(first[i].Footprint.YawDegrees, second[i].Footprint.YawDegrees);
            }
        }

        [Test]
        public void 違うシードなら違う配置になる()
        {
            List<ArenaPlacement> first = Generate(1);
            List<ArenaPlacement> second = Generate(2);

            Assert.AreNotEqual(first[0].Footprint.Center, second[0].Footprint.Center);
        }

        [Test]
        public void 置いた物どうしはすき間をあけ縁と出現位置の周りを避ける(
            [NUnit.Framework.Range(0, 49)] int seed
        )
        {
            List<ArenaPlacement> placements = Generate(seed);

            for (int i = 0; i < placements.Count; i++)
            {
                ArenaFootprint footprint = placements[i].Footprint;
                Vector2 extents = footprint.BoundsHalfExtents;
                Assert.GreaterOrEqual(footprint.Center.x - extents.x, Area.xMin + EdgeGap - 0.001f);
                Assert.LessOrEqual(footprint.Center.x + extents.x, Area.xMax - EdgeGap + 0.001f);
                Assert.GreaterOrEqual(footprint.Center.y - extents.y, Area.yMin + EdgeGap - 0.001f);
                Assert.LessOrEqual(footprint.Center.y + extents.y, Area.yMax - EdgeGap + 0.001f);
                Assert.GreaterOrEqual(footprint.DistanceTo(PlayerSpawn), KeepClearRadius);
                Assert.GreaterOrEqual(footprint.DistanceTo(BossSpawn), KeepClearRadius);

                for (int j = i + 1; j < placements.Count; j++)
                    Assert.IsTrue(footprint.IsSeparatedFrom(placements[j].Footprint, MinGap));
            }
        }

        [Test]
        public void 配置の後も出現位置から床のどこへでも行ける(
            [NUnit.Framework.Range(0, 49)] int seed
        )
        {
            List<ArenaPlacement> placements = Generate(seed);
            var footprints = placements.ConvertAll(placement => placement.Footprint);

            int unreachable = ArenaReachability.CountUnreachableCells(
                Area,
                footprints,
                BodyRadius,
                PlayerSpawn,
                0.4f
            );

            Assert.AreEqual(0, unreachable);
        }

        [Test]
        public void 数の範囲の中で置く()
        {
            List<ArenaPlacement> placements = Generate(7);

            int pillars = placements.FindAll(placement => placement.ItemId == 1).Count;
            Assert.That(pillars, Is.InRange(0, 5));
            Assert.LessOrEqual(placements.Count, 4 + 5 + 25);
            Assert.Greater(placements.Count, 0);
        }
    }
}
