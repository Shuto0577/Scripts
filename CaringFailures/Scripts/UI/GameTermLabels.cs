namespace CaringFailures
{
    /// <summary>
    /// 列挙型を画面表示用の日本語名へ変換する対応表。
    /// 同じ訳語が複数のUIに散らばるのを避けるため、表示名はここだけで定義する。
    /// </summary>
    public static class GameTermLabels
    {
        public static string Of(ParameterType type) => type switch
        {
            ParameterType.Joy => "喜",
            ParameterType.Anger => "怒",
            ParameterType.Sorrow => "哀",
            ParameterType.Fun => "楽",
            ParameterType.Cleanliness => "清潔度",
            ParameterType.Fullness => "満腹度",
            ParameterType.Dissatisfaction => "不満度",
            ParameterType.PlayerHealth => "体力",
            _ => type.ToString(),
        };

        public static string Of(StatusType type) => type switch
        {
            StatusType.Hungry => "空腹",
            StatusType.Dirty => "不潔",
            StatusType.HighTension => "ハイテンション",
            StatusType.Eruption => "噴火",
            StatusType.Melancholy => "メランコリー",
            StatusType.Cheerful => "ルンルン",
            StatusType.Napping => "居眠り",
            StatusType.Fat => "デブ",
            StatusType.Clingy => "かまちょ",
            StatusType.SleepDeprived => "寝不足",
            StatusType.RampageCrisis => "暴走危機",
            _ => type.ToString(),
        };

        public static string Of(ParameterChangeCause cause) => cause switch
        {
            ParameterChangeCause.TimePassage => "時間経過",
            ParameterChangeCause.Stroke => "撫でる",
            ParameterChangeCause.OverStroke => "撫ですぎ",
            ParameterChangeCause.RoomTemperature => "室温が好みの範囲外",
            ParameterChangeCause.RoomGarbage => "部屋のゴミ・排泄物",
            ParameterChangeCause.DirtContact => "床の汚れ・ゴミに接触",
            ParameterChangeCause.Hungry => "空腹",
            ParameterChangeCause.Dirty => "不潔",
            ParameterChangeCause.Melancholy => "メランコリー",
            ParameterChangeCause.RestfulStatus => "居眠り・ルンルン",
            ParameterChangeCause.AngerPressure => "怒の高さ",
            ParameterChangeCause.SorrowPressure => "哀の高さ",
            ParameterChangeCause.JoyRelief => "喜の高さ",
            ParameterChangeCause.FunRelief => "楽の高さ",
            ParameterChangeCause.DissatisfactionRise => "不満度の上昇",
            ParameterChangeCause.WakeUp => "居眠りを起こした",
            ParameterChangeCause.Food => "餌",
            ParameterChangeCause.Play => "遊び",
            ParameterChangeCause.Medicine => "薬",
            ParameterChangeCause.CaringTool => "世話道具",
            ParameterChangeCause.Wash => "洗浄",
            ParameterChangeCause.Shift => "シフト",
            ParameterChangeCause.Debug => "デバッグ",
            ParameterChangeCause.Excrete => "排泄",
            _ => cause.ToString(),
        };

        public static string Of(TendencyLevel level) => level switch
        {
            TendencyLevel.High => "高め",
            _ => "低め",
        };

        public static string Of(PersonalityType type) => type switch
        {
            PersonalityType.EmotionallyRich => "感情豊か",
            PersonalityType.ShortTempered => "短気",
            PersonalityType.Negative => "ネガティブ",
            PersonalityType.Cheerful => "陽気",
            PersonalityType.Selfish => "わがまま",
            PersonalityType.Cleanly => "きれい好き",
            PersonalityType.Gourmet => "グルメ",
            PersonalityType.Spoiled => "甘えん坊",
            PersonalityType.Empathetic => "人想い",
            PersonalityType.PlayLover => "遊び好き",
            _ => type.ToString(),
        };

        /// <summary>性格の効果の説明（仕様書の文言）。資料の表紙に載せる</summary>
        public static string EffectOf(PersonalityType type) => type switch
        {
            PersonalityType.EmotionallyRich => "喜怒哀楽すべての変動が激しい",
            PersonalityType.ShortTempered => "怒が上がりやすく、下がりにくい",
            PersonalityType.Negative => "哀が上がりやすく、下がりにくい",
            PersonalityType.Cheerful => "楽が上がりやすく、下がりにくい",
            PersonalityType.Selfish => "不満度の変動が激しい",
            PersonalityType.Cleanly => "不潔による不満度の上昇が激しい",
            PersonalityType.Gourmet => "空腹による不満度の上昇が激しい",
            PersonalityType.Spoiled => "かまちょになりやすい",
            PersonalityType.Empathetic => "プレイヤーに与えるダメージが少ない",
            PersonalityType.PlayLover => "遊びによる効果が大きい",
            _ => string.Empty,
        };

        public static string Of(TimeOfDay timeOfDay) => timeOfDay switch
        {
            TimeOfDay.Morning => "朝",
            TimeOfDay.Noon => "昼",
            TimeOfDay.Night => "夜",
            _ => timeOfDay.ToString(),
        };

        public static string Of(Weather weather) => weather switch
        {
            Weather.Sunny => "晴れ",
            Weather.Cloudy => "曇り",
            Weather.Rainy => "雨",
            _ => weather.ToString(),
        };

        public static string Of(Season season) => season switch
        {
            Season.Spring => "春",
            Season.Summer => "夏",
            Season.Autumn => "秋",
            Season.Winter => "冬",
            _ => season.ToString(),
        };
    }
}
