namespace CaringFailures
{
    /// <summary>
    /// 世話対象のステータス種類。
    /// すべての世話対象種類で共通。
    /// 喜怒哀楽由来のステータス（HighTension/Eruption/Melancholy/Cheerful）は排他的に付与される。
    /// 優先度：Eruption > Melancholy > HighTension > Cheerful
    /// </summary>
    public enum StatusType
    {
        Hungry,        // 空腹（満腹度が一定値以下）
        Dirty,         // 不潔（清潔度が一定値以下）
        HighTension,   // ハイテンション（喜の値が一定値以上）
        Eruption,      // 噴火（怒の値が一定値以上）
        Melancholy,    // メランコリー（哀の値が一定値以上）
        Cheerful,      // ルンルン（楽の値が一定値以上）
        Napping,       // 居眠り（寝不足付与中にランダム確率で付与。15秒間）
        Fat,           // デブ（満腹度が一定値以上）
        Clingy,        // かまちょ（ランダム確率で付与、一定時間で解除）
        SleepDeprived, // 寝不足（初期ランダム付与。居眠りで解除）
        RampageCrisis, // 暴走危機（不満度が一定値以上）
    }
}
