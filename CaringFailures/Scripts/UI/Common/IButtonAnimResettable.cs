namespace CaringFailures
{
    /// <summary>
    /// 選択演出を持つボタン。画面を切り替えるときに、選択中の見た目が残らないよう元へ戻すために使う。
    /// </summary>
    public interface IButtonAnimResettable
    {
        void ResetState();
    }
}
