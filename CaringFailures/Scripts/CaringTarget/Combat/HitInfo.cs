using UnityEngine;

namespace CaringFailures
{
    /// <summary>当たり判定のヒット情報を格納する構造体</summary>
    public struct HitInfo
    {
        public Collider HitCollider;
        public Vector3 HitPoint;
        /// <summary>打撃方向（化け物 → ヒット対象方向）</summary>
        public Vector3 KnockbackDirection;
        public string DetectorName;

        /// <summary>
        /// 触れ続けている相手も毎回報告する判定（HitDetector の Rehit On Reenter）からのヒットか。
        /// true のとき、受け取り側は「一度離れてから再び触れた」ときだけ効果を与える。
        /// </summary>
        public bool RehitOnReenter;

        /// <summary>このコライダーが前回の物理更新では触れていなかった（触れ始めた）か</summary>
        public bool IsFirstTouch;
    }
}
