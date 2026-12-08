using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// 持っているアイテムを置く一連の動作。
    /// アイテムを設置姿勢へ動かす（手は GripPoint を掴んだまま付いていく） → 接地させて手放す。
    /// 手放した時点で onReleased を呼ぶ（インベントリのスロット確定用）。
    /// </summary>
    [Serializable]
    public sealed class DropSequence
    {
        [Tooltip("アイテムを設置姿勢まで動かす時間")]
        [SerializeField] private float _putDownDuration = 0.3f;
        [Tooltip("手放す瞬間、真下の床を探して接地させる距離。床が見つからなければその場で手放す。" +
                 "0にすると接地させず、その高さからそのまま落とす")]
        [SerializeField] private float _groundSnapDistance = 1.5f;

        public async UniTask RunAsync(PlayerHands hands, GameObject instance, ItemData data, Action onReleased,
            CancellationToken ct)
        {
            // PutDown：アイテムを設置姿勢へ動かす
            await hands.LerpItemPoseAsync(ItemPose.LocalOf(instance.transform),
                () => hands.Poses.PlacementPose(data), _putDownDuration, ct);

            // Release：接地させてから物理を戻す（速度は与えない）
            hands.Mount.DetachToWorld(instance, _groundSnapDistance);
            onReleased?.Invoke();

            // 掴む対象が無くなるので weight は0へ戻り、手はベースアニメーションへ戻る
            hands.ClearHeld();
        }
    }
}
