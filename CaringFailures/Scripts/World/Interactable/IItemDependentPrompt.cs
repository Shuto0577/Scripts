namespace CaringFailures
{
    /// <summary>
    /// 手に持っている物によって、操作したときの行動が変わる対象（世話対象・餌容器など）が実装する。
    /// 画面の操作案内に「撫でる」「体を洗う」のような、実際に起きる行動の名前を出すために使う。
    /// 実装していない対象は、従来どおり IInteractable.GetInteractPrompt() の文言を出す。
    /// </summary>
    public interface IItemDependentPrompt
    {
        /// <param name="selectedItem">手に持っている物。素手なら null</param>
        string GetInteractPrompt(ItemData selectedItem);
    }
}
