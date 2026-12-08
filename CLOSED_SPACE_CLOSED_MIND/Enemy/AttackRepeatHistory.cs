namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 直前に出した攻撃と、それが何回続いたかを覚える。同じ攻撃ばかり続かないよう、選び方を変えるのに使う。
    /// </summary>
    public sealed class AttackRepeatHistory<T>
        where T : struct, System.Enum
    {
        /// <summary>直前に出した攻撃。まだ1回も出していなければ null。</summary>
        public T? Last { get; private set; }

        /// <summary>直前の攻撃が何回続いたか。</summary>
        public int RepeatCount { get; private set; }

        /// <summary>出した攻撃を記録する。</summary>
        public void Record(T kind)
        {
            RepeatCount = Last.HasValue && Last.Value.Equals(kind) ? RepeatCount + 1 : 1;
            Last = kind;
        }

        /// <summary><paramref name="kind"/> を直前に続けて出した回数。直前が別の攻撃なら0。</summary>
        public int RepeatsOf(T kind) => Last.HasValue && Last.Value.Equals(kind) ? RepeatCount : 0;
    }
}
