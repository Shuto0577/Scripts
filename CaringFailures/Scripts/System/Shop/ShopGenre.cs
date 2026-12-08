namespace CaringFailures
{
    /// <summary>
    /// ショップの商品ジャンル。仕様書「＜ショップ＞」の5分類に対応する。
    /// ショップ画面左側のジャンル一覧は、この並び順で表示される。
    /// </summary>
    public enum ShopGenre
    {
        CaringTool, // 世話道具
        Food,       // 餌
        Toy,        // 遊び道具
        Supplement, // サプリメント
        Medicine,   // 薬
    }
}
