using System.Linq;
using CreativeAI.Gameplay;
using NUnit.Framework;

namespace CreativeAI.Tests.EditMode
{
    /// <summary>
    /// 焦り度検証用ビルドで遊ぶ順番が、ボスごとに決めた回数ずつ続けて並び、最初のボスが無作為に変わるかの検証。
    /// </summary>
    public class PanicVerificationBootTests
    {
        private static readonly string[] Bosses = { "PanicVerify_TBoss", "PanicVerify_Kurage" };

        [Test]
        public void ボスごとに2回ずつ続けて並ぶ()
        {
            string[] sequence = PanicVerificationBoot.BuildSequence(
                Bosses,
                2,
                new System.Random(1)
            );

            Assert.That(sequence.Length, Is.EqualTo(4));
            Assert.That(sequence[0], Is.EqualTo(sequence[1]));
            Assert.That(sequence[2], Is.EqualTo(sequence[3]));
            Assert.That(sequence[0], Is.Not.EqualTo(sequence[2]));
            CollectionAssert.AreEquivalent(Bosses, sequence.Distinct().ToArray());
        }

        [Test]
        public void 最初のボスは乱数で両方とも選ばれうる()
        {
            var firsts = Enumerable
                .Range(0, 50)
                .Select(seed =>
                    PanicVerificationBoot.BuildSequence(Bosses, 2, new System.Random(seed))[0]
                )
                .Distinct()
                .ToArray();

            CollectionAssert.AreEquivalent(Bosses, firsts);
        }
    }
}
