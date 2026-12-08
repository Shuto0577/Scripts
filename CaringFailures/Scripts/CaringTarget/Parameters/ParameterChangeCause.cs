namespace CaringFailures
{
    /// <summary>
    /// パラメータが変動した原因。
    /// 「何が要因でパラメータが動いているのか」をデバッグ表示で確かめるために、変動ごとに添える。
    /// </summary>
    public enum ParameterChangeCause
    {
        TimePassage,         // 時間経過による自然な増減
        Stroke,              // 撫でる
        OverStroke,          // しつこく撫ですぎた
        RoomTemperature,     // 室温が好みの範囲外
        RoomGarbage,         // 部屋に落ちているゴミ・排泄物
        DirtContact,         // 床の汚れ・ゴミに触れた
        Hungry,              // 空腹
        Dirty,               // 不潔
        Melancholy,          // メランコリー
        RestfulStatus,       // 居眠り・ルンルンによる不満度の減少
        AngerPressure,       // 怒の高さによる不満度の上昇
        SorrowPressure,      // 哀の高さによる不満度の上昇
        JoyRelief,           // 喜の高さによる不満度の減少
        FunRelief,           // 楽の高さによる不満度の減少
        DissatisfactionRise, // 不満度が上がったことによる怒の上昇
        WakeUp,              // 居眠り中に起こした
        Food,                // 餌
        Play,                // 遊び道具で遊んだ
        Medicine,            // 薬
        CaringTool,          // 世話道具の効果
        Wash,                // 体を洗った
        Shift,               // シフトの初期設定
        Debug,               // デバッグ操作
        Excrete,             // 排泄した
    }
}
