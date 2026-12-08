namespace CaringFailures
{
    /// <summary>
    /// 物の材質。跳ね返り・摩擦の基準値を PhysicsMaterialTable から引くために使う。
    /// 値はシリアライズ済みの整数として保存されるため、並びを変えたり途中に挿入したりしない（追加は末尾へ）。
    /// </summary>
    public enum PhysicalMaterialKind
    {
        /// <summary>プラスチック（薬の容器・家電の外装等）</summary>
        Plastic,

        /// <summary>ゴム（ボール等）。よく跳ねる</summary>
        Rubber,

        /// <summary>ガラス・陶器</summary>
        Glass,

        /// <summary>金属</summary>
        Metal,

        /// <summary>木</summary>
        Wood,

        /// <summary>布（人形・サンドバッグ・ゴミ袋等）。ほとんど跳ねない</summary>
        Cloth,

        /// <summary>柔らかい物（スポンジ・食べ物等）。ほとんど跳ねない</summary>
        Soft,
    }
}
