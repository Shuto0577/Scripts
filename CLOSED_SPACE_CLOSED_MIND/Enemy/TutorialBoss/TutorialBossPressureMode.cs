namespace CreativeAI.Gameplay
{
    /// <summary>ボスの追い込みの状態。<see cref="TutorialBossPanicPressure"/> が管理する。</summary>
    public enum TutorialBossPressureMode
    {
        /// <summary>追い込みなし（相手が平常、または交戦していない）</summary>
        None,

        /// <summary>軽い追い込み（相手が動揺している）</summary>
        Tense,

        /// <summary>系統ごとの本格的な追い込み（相手が焦っている）</summary>
        Pressing,

        /// <summary>息継ぎ（追い込みすぎを防ぐため、一定時間追い込まない）</summary>
        Breather,
    }

    public static class TutorialBossPressureModeExtensions
    {
        /// <summary>デバッグ表示・ログに使う日本語名。</summary>
        public static string ToDisplayName(this TutorialBossPressureMode mode) =>
            mode switch
            {
                TutorialBossPressureMode.None => "なし",
                TutorialBossPressureMode.Tense => "軽い追い込み",
                TutorialBossPressureMode.Pressing => "追い込み中",
                TutorialBossPressureMode.Breather => "息継ぎ",
                _ => mode.ToString(),
            };
    }
}
