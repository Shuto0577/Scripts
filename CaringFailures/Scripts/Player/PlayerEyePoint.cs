using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// プレイヤーの目の位置（一人称カメラの基準 FPSCameraRoot）を探す。
    /// プレイヤーの原点は足元とは限らないため、高さを数値で決めず、タグの付いた視点基準を使う。
    /// </summary>
    public static class PlayerEyePoint
    {
        /// <summary>一人称カメラの基準に付いているタグ</summary>
        public const string Tag = "CinemachineTarget";

        /// <summary>見つからなければ null を返す。</summary>
        public static Transform Find(Component player)
        {
            if (player == null) return null;

            foreach (var child in player.GetComponentsInChildren<Transform>(true))
            {
                if (child.CompareTag(Tag)) return child;
            }

            return null;
        }
    }
}
