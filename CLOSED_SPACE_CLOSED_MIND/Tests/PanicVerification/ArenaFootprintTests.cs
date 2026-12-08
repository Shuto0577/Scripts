using CreativeAI.Gameplay;
using NUnit.Framework;
using UnityEngine;

namespace CreativeAI.Tests.EditMode
{
    /// <summary>
    /// 検証用ステージで物が床に占める範囲（回した長方形）の、内外・距離・すき間の判定の検証。
    /// </summary>
    public class ArenaFootprintTests
    {
        [Test]
        public void 回した向きがUnityのY軸回転と一致する()
        {
            var footprint = new ArenaFootprint(Vector2.zero, new Vector2(10f, 1f), 30f);
            Vector3 tip = Quaternion.Euler(0f, 30f, 0f) * new Vector3(4.9f, 0f, 0f);

            Assert.IsTrue(footprint.Contains(new Vector2(tip.x, tip.z)));
        }

        [Test]
        public void 縁までの距離を測る()
        {
            var footprint = new ArenaFootprint(Vector2.zero, new Vector2(2f, 2f), 0f);

            Assert.AreEqual(0f, footprint.DistanceTo(new Vector2(0.5f, 0f)), 1e-4f);
            Assert.AreEqual(2f, footprint.DistanceTo(new Vector2(3f, 0f)), 1e-4f);
            Assert.AreEqual(Mathf.Sqrt(2f), footprint.DistanceTo(new Vector2(2f, 2f)), 1e-4f);
        }

        [Test]
        public void すき間が足りるかを判定する()
        {
            var a = new ArenaFootprint(Vector2.zero, new Vector2(2f, 2f), 0f);
            var near = new ArenaFootprint(new Vector2(4f, 0f), new Vector2(2f, 2f), 0f);

            // 縁どうしの間は 2m
            Assert.IsTrue(a.IsSeparatedFrom(near, 1.9f));
            Assert.IsFalse(a.IsSeparatedFrom(near, 2.1f));
        }

        [Test]
        public void 回した物の外接範囲を求める()
        {
            var footprint = new ArenaFootprint(Vector2.zero, new Vector2(2f, 2f), 45f);

            Vector2 extents = footprint.BoundsHalfExtents;

            Assert.AreEqual(Mathf.Sqrt(2f), extents.x, 1e-4f);
            Assert.AreEqual(Mathf.Sqrt(2f), extents.y, 1e-4f);
        }
    }
}
