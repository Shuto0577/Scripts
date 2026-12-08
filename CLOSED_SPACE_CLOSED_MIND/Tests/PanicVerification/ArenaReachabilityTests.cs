using System.Collections.Generic;
using CreativeAI.Gameplay;
using NUnit.Framework;
using UnityEngine;

namespace CreativeAI.Tests.EditMode
{
    /// <summary>
    /// 検証用ステージで、体の大きさを考えて行けない場所を見つけられるかの検証。
    /// </summary>
    public class ArenaReachabilityTests
    {
        private static readonly Rect Area = new Rect(0f, 0f, 20f, 20f);
        private const float CellSize = 0.4f;

        [Test]
        public void 何も置かなければ全部行ける()
        {
            int unreachable = ArenaReachability.CountUnreachableCells(
                Area,
                new List<ArenaFootprint>(),
                1f,
                new Vector2(2f, 2f),
                CellSize
            );

            Assert.AreEqual(0, unreachable);
        }

        [Test]
        public void 壁で仕切られた向こう側は行けない()
        {
            // 床を横切る壁で、手前と奥に分ける
            var wall = new ArenaFootprint(new Vector2(10f, 10f), new Vector2(20f, 1f), 0f);

            int unreachable = ArenaReachability.CountUnreachableCells(
                Area,
                new List<ArenaFootprint> { wall },
                1f,
                new Vector2(2f, 2f),
                CellSize
            );

            Assert.Greater(unreachable, 0);
        }

        [Test]
        public void 体より狭いすき間は通れないとみなす()
        {
            // 2枚の壁の間に1.8mのすき間。半径1mの体（直径2m）は通れず、半径0.3mなら通れる
            var left = new ArenaFootprint(new Vector2(4.55f, 10f), new Vector2(9.1f, 1f), 0f);
            var right = new ArenaFootprint(new Vector2(15.45f, 10f), new Vector2(9.1f, 1f), 0f);
            var obstacles = new List<ArenaFootprint> { left, right };

            int narrow = ArenaReachability.CountUnreachableCells(
                Area,
                obstacles,
                1f,
                new Vector2(2f, 2f),
                CellSize
            );
            int small = ArenaReachability.CountUnreachableCells(
                Area,
                obstacles,
                0.3f,
                new Vector2(2f, 2f),
                CellSize
            );

            Assert.Greater(narrow, 0);
            Assert.AreEqual(0, small);
        }

        [Test]
        public void 出発点が埋まっていればマイナス1()
        {
            var block = new ArenaFootprint(new Vector2(2f, 2f), new Vector2(3f, 3f), 0f);

            int unreachable = ArenaReachability.CountUnreachableCells(
                Area,
                new List<ArenaFootprint> { block },
                1f,
                new Vector2(2f, 2f),
                CellSize
            );

            Assert.AreEqual(-1, unreachable);
        }
    }
}
