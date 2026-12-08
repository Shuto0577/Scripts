using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// PlayerAnimatorController のパラメータ名ハッシュ定義。
    /// プレイヤーは種別分岐がないため、CaringTarget側（CommonAnimHashes等）のような
    /// 継承構造は取らず、単独の static class として定義する。
    /// </summary>
    public static class PlayerAnimHashes
    {
        // 移動系（Locomotion / Sprint BlendTree用）
        public static readonly int VelocityX = Animator.StringToHash("VelocityX");
        public static readonly int VelocityZ = Animator.StringToHash("VelocityZ");
        public static readonly int Sprint  = Animator.StringToHash("Sprint");

        // ステータス系
        public static readonly int IsStun = Animator.StringToHash("IsStun");

        // 表情系（瞬き、AvatarMaskで瞼ボーンのみ適用したレイヤーで使用）
        public static readonly int Blink = Animator.StringToHash("Blink");
    }
}
