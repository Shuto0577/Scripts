using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// 手に持つアイテムの目標姿勢。視点アンカーのローカル座標系か、ワールド座標系のどちらかで表す。
    /// ローカル指定の場合はアイテムが視点アンカーの子であることを利用してそのまま代入するため、
    /// カメラが動いてもズレようがない。
    /// </summary>
    public readonly struct ItemPose
    {
        public readonly Vector3 Position;
        public readonly Quaternion Rotation;
        public readonly bool IsWorldSpace;

        private ItemPose(Vector3 position, Quaternion rotation, bool isWorldSpace)
        {
            Position = position;
            Rotation = rotation;
            IsWorldSpace = isWorldSpace;
        }

        public static ItemPose Local(Vector3 position, Quaternion rotation)
            => new ItemPose(position, rotation, false);

        public static ItemPose World(Vector3 position, Quaternion rotation)
            => new ItemPose(position, rotation, true);

        /// <summary>Transform の今のローカル姿勢。演出をその場から始めるときの起点に使う</summary>
        public static ItemPose LocalOf(Transform item)
            => Local(item.localPosition, item.localRotation);

        public void ResolveWorld(Transform anchor, out Vector3 position, out Quaternion rotation)
        {
            if (IsWorldSpace || anchor == null)
            {
                position = Position;
                rotation = Rotation;
                return;
            }
            position = anchor.TransformPoint(Position);
            rotation = anchor.rotation * Rotation;
        }

        /// <summary>
        /// 2つの姿勢を補間する。同じ座標系どうしならその座標系のまま補間し、
        /// 異なる場合（保持姿勢→設置姿勢など）だけワールドへ変換して補間する。
        /// </summary>
        public static ItemPose Lerp(ItemPose from, ItemPose to, float t, Transform anchor)
        {
            if (from.IsWorldSpace == to.IsWorldSpace)
            {
                return new ItemPose(
                    Vector3.Lerp(from.Position, to.Position, t),
                    Quaternion.Slerp(from.Rotation, to.Rotation, t),
                    from.IsWorldSpace);
            }

            from.ResolveWorld(anchor, out var fromPosition, out var fromRotation);
            to.ResolveWorld(anchor, out var toPosition, out var toRotation);
            return World(
                Vector3.Lerp(fromPosition, toPosition, t),
                Quaternion.Slerp(fromRotation, toRotation, t));
        }
    }
}
