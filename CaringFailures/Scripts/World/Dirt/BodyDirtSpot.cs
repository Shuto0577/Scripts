using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// 世話対象の体に出ている汚れ1つぶんの状態。
    ///
    /// 体の汚れは1枚のマスクを共有するため、部屋のシミ（DirtStain）のように
    /// GameObject を持たせる必要がない。UV上の位置と残量だけを覚えておく。
    /// </summary>
    public sealed class BodyDirtSpot
    {
        /// <summary>マスクUV上の中心</summary>
        public Vector2 CenterUv;

        /// <summary>マスクUV上の半径</summary>
        public Vector2 RadiusUv;

        /// <summary>形状画像の回転（度）</summary>
        public float Rotation;

        public Texture2D Splat;

        /// <summary>浮き出るまでの進行度（0～1）</summary>
        public float FadeProgress;

        /// <summary>浮き出ている最中か。完了するまで残量の計測を始めない</summary>
        public bool IsFadingIn = true;

        /// <summary>
        /// 浮き出た直後の被覆率。形状画像は矩形の一部しか塗らないため、
        /// 実測した被覆率をそのまま残量にはできず、この値で正規化する。
        /// 負の間は未計測。
        /// </summary>
        public float InitialCoverage = -1f;

        /// <summary>0（落としきった）～1（浮き出た直後）</summary>
        public float Remaining = 1f;

        /// <summary>擦られてから計測し直していないか</summary>
        public bool IsSampleDue;

        /// <summary>
        /// 読み戻しの結果が返る頃にはこの汚れが消えている可能性があるため、
        /// 生成時に採番して結果の宛先を検証する。
        /// </summary>
        public int Generation;
    }
}
