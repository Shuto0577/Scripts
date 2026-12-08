namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 音の種類。どのミキサーグループへ流すか（＝どの音量に従うか）を決める。
    /// </summary>
    public enum SoundCategory
    {
        /// <summary>BGM（音楽）</summary>
        Bgm,

        /// <summary>効果音（BGM 以外のすべて。画面の音・鳴り続ける音も含む）</summary>
        Se,
    }
}
