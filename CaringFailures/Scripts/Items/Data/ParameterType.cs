namespace CaringFailures
{
    /// <summary>
    /// 世話対象・プレイヤーが持つパラメータの種類。
    /// アイテム効果（ParameterEffect）で使用する。
    /// </summary>
    public enum ParameterType
    {
        Joy,             // 喜
        Anger,           // 怒
        Sorrow,          // 哀
        Fun,             // 楽
        Cleanliness,     // 清潔度
        Fullness,        // 満腹度
        Dissatisfaction, // 不満度
        PlayerHealth,    // プレイヤー体力（サプリメント用）
    }
}
