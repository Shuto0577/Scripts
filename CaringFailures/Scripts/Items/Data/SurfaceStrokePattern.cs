namespace CaringFailures
{
    /// <summary>
    /// 面をなぞる道具（ItemUseMotion.Surface）を、使用ボタンを押している間に自動で動かす動き方。
    /// 視点を振ってこする操作は画面酔いにつながるため、視線先の点を中心に自動で動かす。
    /// </summary>
    public enum SurfaceStrokePattern
    {
        /// <summary>小さな円を描く（撫でる・スポンジで洗う）</summary>
        Circle,

        /// <summary>視線の前後方向に往復する（モップで拭く）。面に当てている間は柄を手の方へ傾けた姿勢になる</summary>
        BackAndForth,
    }
}
