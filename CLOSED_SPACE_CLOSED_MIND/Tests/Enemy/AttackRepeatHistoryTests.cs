using CreativeAI.Gameplay;
using NUnit.Framework;

namespace CreativeAI.Tests.EditMode
{
    /// <summary>
    /// 直前の攻撃と連続回数の記録（AttackRepeatHistory）が、同じ攻撃で増え、別の攻撃で戻るかの確認。
    /// </summary>
    public sealed class AttackRepeatHistoryTests
    {
        private enum Kind
        {
            A,
            B,
        }

        [Test]
        public void Initially_HasNoLastAttack()
        {
            var history = new AttackRepeatHistory<Kind>();

            Assert.IsNull(history.Last);
            Assert.AreEqual(0, history.RepeatsOf(Kind.A));
        }

        [Test]
        public void Record_SameKind_CountsUp()
        {
            var history = new AttackRepeatHistory<Kind>();
            history.Record(Kind.A);
            history.Record(Kind.A);

            Assert.AreEqual(Kind.A, history.Last);
            Assert.AreEqual(2, history.RepeatCount);
            Assert.AreEqual(2, history.RepeatsOf(Kind.A));
            Assert.AreEqual(0, history.RepeatsOf(Kind.B));
        }

        [Test]
        public void Record_DifferentKind_StartsOver()
        {
            var history = new AttackRepeatHistory<Kind>();
            history.Record(Kind.A);
            history.Record(Kind.A);
            history.Record(Kind.B);

            Assert.AreEqual(Kind.B, history.Last);
            Assert.AreEqual(1, history.RepeatCount);
            Assert.AreEqual(0, history.RepeatsOf(Kind.A));
        }
    }
}
