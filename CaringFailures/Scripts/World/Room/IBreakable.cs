namespace CaringFailures
{
    public interface IBreakable
    {
        void TakeDamage(float amount);

        /// <summary>
        /// もう壊れているか。メッシュを割って壊れる物は GameObject と破片が残り続けるため、
        /// 殴る相手を探す側はこれを見ないと、破片を「まだ壊れていない物」と取り違えて殴りに行く。
        /// </summary>
        bool IsBroken { get; }
    }
}
