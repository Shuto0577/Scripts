using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// 床などに置かれたアイテムを拾う一連の動作。
    /// ① 手だけを GripPoint へ伸ばす → ② 届いたら掴む（物理を止めて視点の子にする） → ③ 手元の保持姿勢まで引き寄せる。
    /// 終わったらインベントリへ入れて選択する。
    /// </summary>
    [Serializable]
    public sealed class PickUpSequence
    {
        [Tooltip("床のアイテムへ手を伸ばす時間（Rigのweightを0→1へブレンドする時間）")]
        [SerializeField] private float _reachDuration = 0.25f;
        [Tooltip("掴んだアイテムを手元の保持姿勢まで引き寄せる時間")]
        [SerializeField] private float _pullInDuration = 0.3f;

        public async UniTask RunAsync(PlayerHands hands, GameObject worldObject, ItemData data,
            PlayerInventory inventory, CancellationToken ct)
        {
            // 既に何か持っている状態から拾いに行くケース（空きスロットへ追加）。手を伸ばしている間は隠しておく
            if (hands.HeldInstance != null) hands.HideHeldInstance();

            // ① Reach：アイテムは床に置いたまま、手だけを GripPoint へ伸ばす
            hands.SetHeld(worldObject, data);
            hands.ResolveGrips(worldObject, data, out Transform rightGrip, out Transform leftGrip);

            var rightReach = new ReachHandState(rightGrip, _reachDuration);
            hands.RightHand.ChangeState(rightReach);
            hands.LeftHand.ChangeState(leftGrip != null
                ? new ReachHandState(leftGrip, _reachDuration)
                : new IdleHandState(hands.ReleaseDuration));

            await UniTask.WaitUntil(() => rightReach.IsReached, PlayerLoopTiming.Update, ct);

            // ② Grab：物理を止めて視点アンカーの子にする（Destroyしない。見た目は動かさない）
            hands.Mount.Attach(worldObject);
            hands.GripWithHands(rightGrip, leftGrip);

            // ③ PullIn：掴んだ位置から保持姿勢へアイテムごと引き寄せる。手は GripPoint に付いたまま
            await hands.LerpItemPoseAsync(ItemPose.LocalOf(worldObject.transform),
                () => hands.HeldPose(data), _pullInDuration, ct);

            inventory.TryAddItemAndSelect(data, worldObject);
        }
    }
}
