using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// ItemData と視点から、持つ・置くときのアイテムの目標姿勢を求める。
    /// </summary>
    public sealed class ItemPoseResolver
    {
        private readonly Transform _anchor;

        /// <summary>持ち主（プレイヤー）。置く姿勢の正面の向きに使う</summary>
        private readonly Transform _owner;

        public ItemPoseResolver(Transform anchor, Transform owner)
        {
            _anchor = anchor;
            _owner = owner;
        }

        /// <summary>視点の上下の角度（度）。水平が0、下向きが正</summary>
        public float ViewPitchDown
            => Mathf.Asin(Mathf.Clamp(-_anchor.forward.y, -1f, 1f)) * Mathf.Rad2Deg;

        /// <summary>
        /// ItemData の保持姿勢（視点アンカー基準）。視点の上下の角度で持ち方が変わるアイテムは、今の角度の姿勢になる。
        /// </summary>
        public ItemPose HeldPose(ItemData data)
        {
            data.GetHeldLocalPose(ViewPitchDown, out var position, out var rotation);
            return ItemPose.Local(position, rotation);
        }

        /// <summary>
        /// 置く瞬間のアイテム姿勢。持ち主の正面・水平を基準にするため、
        /// カメラを下に向けていてもアイテムは傾かず、置いた後に転がりにくい。
        /// </summary>
        public ItemPose PlacementPose(ItemData data)
        {
            Quaternion facing = Quaternion.Euler(0f, _owner.eulerAngles.y, 0f);
            return ItemPose.World(
                _anchor.position + facing * data.DropLocalPosition,
                facing * data.DropLocalRotation);
        }
    }
}
