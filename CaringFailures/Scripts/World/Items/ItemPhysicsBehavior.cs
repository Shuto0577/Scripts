namespace CaringFailures
{
    /// <summary>
    /// ワールドに置かれたアイテムの物理的な振る舞いの種類。
    /// ItemPhysicsSetup がこの値に応じてRigidbody/Constraints/Jointを自動構成する。
    /// </summary>
    public enum ItemPhysicsBehavior
    {
        /// <summary>完全に固定。動かない（餌入れ容器等の設置物）</summary>
        Static,

        /// <summary>自由に転がる（ボール等）</summary>
        RollFree,

        /// <summary>殴られると動くが転がったり倒れたりしない（回転をY軸のみ許可）</summary>
        KnockbackOnly,

        /// <summary>上部を軸に吊り下げられて揺動する（サンドバッグ等。HingeJointで構成）</summary>
        Swinging,
    }
}
