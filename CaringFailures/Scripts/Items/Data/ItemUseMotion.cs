namespace CaringFailures
{
    /// <summary>
    /// アイテムを使用（インタラクト）した時に手が行う動き。
    /// PlayerHands が手のRigターゲットを動かして表現するため、
    /// AnimationClipやAvatarMaskの用意は不要。
    /// </summary>
    public enum ItemUseMotion
    {
        /// <summary>手の動きを付けない（スイッチ操作等）</summary>
        None,

        /// <summary>
        /// 視線先の対象へ突き出して戻す（モップで汚れを突く等）。
        /// 効果は突き出しの先端に届いたタイミングで適用される。
        /// </summary>
        Thrust,

        /// <summary>
        /// ボタンを押している間アイテムを傾け続ける（餌袋を傾けて容器に入れる等）。
        /// 傾ける角度は ItemData の Tilt Rotation で指定する。
        /// </summary>
        Tilt,

        /// <summary>
        /// ボタンを押している間、視線先の面にアイテムを当て続ける（スポンジで体を洗う・モップで拭く等）。
        /// 当てる位置は視線先の点のまわりを自動で動く（ItemData.SurfaceStrokePattern：円／前後の往復）。
        /// 素手（アイテム未選択）の場合は常にこの動き（円）で、手そのものが面へ向かう。
        /// </summary>
        Surface,
    }
}
