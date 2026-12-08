namespace CaringFailures
{
    /// <summary>
    /// 世話対象の性格。個体差によりランダムで最大3つ付与される。
    /// ステージ開始からクリアまで変わらない。
    /// </summary>
    public enum PersonalityType
    {
        EmotionallyRich, // 感情豊か：喜怒哀楽すべての変動が激しい
        ShortTempered,   // 短気：怒の上昇が激しい。減少が緩い。
        Negative,        // ネガティブ：哀の上昇が激しい。減少が緩い。
        Cheerful,        // 陽気：楽の上昇が激しい。減少が緩い。
        Selfish,         // わがまま：不満度の変動が激しい。
        Cleanly,         // きれい好き：不潔による不満度上昇が激しい。
        Gourmet,         // グルメ：満腹度による不満度上昇が激しい。
        Spoiled,         // 甘えん坊：かまちょになりやすい
        Empathetic,      // 人想い：プレイヤーに与えるダメージが減少
        PlayLover,       // 遊び好き：遊びによる効果が大きくなる
    }
}
