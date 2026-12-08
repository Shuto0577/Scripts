using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// 持っている間のアイテムの目標姿勢を求める。基本の持ち方（ItemPoseResolver）の上に、
    /// 傾ける（Tilt）と、視線先の面へ寄せる（なぞる）を重ねる。
    /// </summary>
    public sealed class PlayerItemPoseResolver
    {
        private readonly ItemPoseResolver _poses;
        private readonly Transform _anchor;
        private readonly ItemSurfaceResolver _surface = new ItemSurfaceResolver();

        /// <summary>右手GripPointのアイテム基準オフセット（スケール非依存）。傾けるときの支点に使う</summary>
        private Vector3 _rightGripOffsetInItemFrame;

        public PlayerItemPoseResolver(ItemPoseResolver poses, Transform anchor)
        {
            _poses = poses;
            _anchor = anchor;
        }

        /// <summary>持つ物が決まったときに一度だけ呼ぶ。傾ける支点と、面をなぞる形を求める。</summary>
        /// <param name="leftGrip">片手持ちなら null</param>
        public void SetItem(GameObject instance, ItemData data, Transform rightGrip, Transform leftGrip)
        {
            // スケールの影響を受けないよう、ワールド差分をアイテムの回転だけで戻した値を持つ
            var item = instance.transform;
            _rightGripOffsetInItemFrame = Quaternion.Inverse(item.rotation) * (rightGrip.position - item.position);

            _surface.Analyze(instance, data, rightGrip, leftGrip);
        }

        /// <summary>
        /// 保持姿勢。傾けている間は右手GripPointを支点に傾ける（手の位置は動かず、手首だけが返る形になる）。
        /// </summary>
        /// <param name="tiltWeight">傾ける強さ。0＝通常の持ち方、1＝ItemData の Tilt Rotation まで傾ける</param>
        public ItemPose HeldPose(ItemData data, float tiltWeight)
        {
            var basePose = _poses.HeldPose(data);
            if (tiltWeight <= 0f) return basePose;

            Quaternion tilt = Quaternion.Slerp(Quaternion.identity, data.TiltRotation, tiltWeight);

            Vector3 pivot = basePose.Position + basePose.Rotation * _rightGripOffsetInItemFrame;
            return ItemPose.Local(pivot + tilt * (basePose.Position - pivot), tilt * basePose.Rotation);
        }

        /// <summary>
        /// 保持中のアイテム姿勢。表面をなぞっている間は、アイテムを視線先の面へ寄せた姿勢へ補間する。
        /// 角度は、ItemData の使用中の角度（Using Local Rotation）を決めてあればそれをそのまま使い、
        /// 未設定なら保持中の角度のまま。位置は角度から自動で決まる（ItemSurfaceResolver.RestPosition）。
        /// アイテムが動けば手はGripPointごと付いてくるため、手側の指定は要らない。
        /// </summary>
        public ItemPose HoldingPose(ItemData data, float tiltWeight, SurfaceFollowRequest surface, float surfaceOffset)
        {
            var held = HeldPose(data, tiltWeight);
            if (surface.Weight <= 0f) return held;

            held.ResolveWorld(_anchor, out _, out Quaternion heldRotation);
            Quaternion rotation = data.HasUsingPose
                ? ItemSurfaceResolver.FrameRotation(surface.Normal, _anchor) * data.UsingLocalRotation
                : heldRotation;
            var onSurface = ItemPose.World(_surface.RestPosition(surface.Point, surface.Normal, rotation, surfaceOffset), rotation);

            return ItemPose.Lerp(held, onSurface, surface.Weight, _anchor);
        }
    }
}
