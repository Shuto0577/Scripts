namespace CreativeAI.Gameplay
{
    /// <summary>振り返りで見せる場面の種類。答える人には、どちらの場面かを見せない。</summary>
    public enum PanicMomentKind
    {
        /// <summary>指標が焦りの兆候を検知し始めた瞬間。</summary>
        Detected,

        /// <summary>比べるための基準として、交戦中から無作為に選んだ瞬間。</summary>
        Control,

        /// <summary>焦らせる演出（検証用）の最中の瞬間。演出1回につき1つ、振り返りに必ず入れる。</summary>
        Stressor,
    }

    /// <summary><see cref="PanicMomentKind"/> をログに書く文字にする。</summary>
    public static class PanicMomentKindExtensions
    {
        public static string ToDisplayName(this PanicMomentKind kind) =>
            kind switch
            {
                PanicMomentKind.Detected => "検知",
                PanicMomentKind.Stressor => "演出",
                _ => "基準",
            };
    }
}
