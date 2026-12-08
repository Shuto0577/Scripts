using UnityEngine;
using UnityEngine.AI;

namespace CaringFailures
{
    /// <summary>
    /// お世話部屋の範囲。床の NavMesh Modifier が付けた "CareRoom" エリアで内外を判定する。
    ///
    /// 部屋の範囲を別の箱やタグで二重に持つと、間仕切りを動かしたときに食い違うため、
    /// 化け物の行動範囲と同じ NavMesh のエリアを唯一の基準にしている。
    /// </summary>
    public static class CareRoomArea
    {
        /// <summary>お世話部屋の床に設定する NavMesh エリア名</summary>
        public const string AreaName = "CareRoom";

        /// <summary>
        /// 物の位置から、いちばん近い NavMesh の床を探す距離。
        /// 机の上に置いた物でも、机のまわりの床（家具の周りは NavMesh が削られている）まで届くようにする。
        /// </summary>
        private const float FloorSearchRadius = 2f;

        /// <summary>
        /// 指定した位置がお世話部屋の中かどうか。
        /// いちばん近い床が CareRoom エリアかで判定する（エリアを絞って探すと、
        /// 壁の向こうのお世話部屋の床を拾って「中にある」と誤判定するため、全エリアから最寄りを取る）。
        /// </summary>
        public static bool Contains(Vector3 position)
        {
            int area = NavMesh.GetAreaFromName(AreaName);
            if (area < 0)
            {
                Debug.LogError($"[CareRoomArea] NavMesh エリア \"{AreaName}\" が未定義のため、お世話部屋の内外を判定できない。");
                return false;
            }

            if (!NavMesh.SamplePosition(position, out NavMeshHit hit, FloorSearchRadius, NavMesh.AllAreas)) return false;
            return (hit.mask & (1 << area)) != 0;
        }
    }
}
