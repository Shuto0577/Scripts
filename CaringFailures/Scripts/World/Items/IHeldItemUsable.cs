namespace CaringFailures
{
    /// <summary>
    /// 手に持っている状態で、視線先の対象を必要とせずに使えるアイテムの実体側コンポーネント。
    ///
    /// レーザーポインターのように「オンオフを切り替えるだけ」で、
    /// 視線先に世話対象や汚れが無くても成立する道具のためのもの。
    /// 使用ボタンの入力は PlayerInteraction から渡されるため、
    /// 各アイテムが個別に Mouse.current 等を読む必要はない
    /// （個別に入力を読むと、他の操作と競合しても気づけない）。
    /// </summary>
    public interface IHeldItemUsable
    {
        /// <summary>
        /// 使用ボタンを押した瞬間に呼ばれる。
        /// </summary>
        /// <returns>
        /// このアイテム自身が入力を処理した場合は true。
        /// true を返すと、視線先の対象への使用処理は行われない。
        /// </returns>
        bool OnUsePressed(PlayerInteraction interactor);

        /// <summary>使用ボタンを押し続けている間、毎フレーム呼ばれる。</summary>
        void OnUseHeld(PlayerInteraction interactor);
    }
}
