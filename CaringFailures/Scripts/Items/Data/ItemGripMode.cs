namespace CaringFailures
{
    /// <summary>
    /// アイテムを何本の手で持つか。ItemData 側に持たせ、PlayerHands が
    /// 左手のRig（MultiParentConstraint）のweightを切り替える判断に使う。
    /// </summary>
    public enum ItemGripMode
    {
        /// <summary>右手だけで持つ。左手はベースアニメーションのまま（左手Rigのweightは0）</summary>
        OneHanded,

        /// <summary>
        /// 両手で持つ。左手はアイテム側の ItemGripPoints.Secondary へ追従する
        /// （左手Rigのweightを1へブレンドする）。
        /// </summary>
        TwoHanded,
    }
}
