using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// 持っているアイテムを視線先の対象へ突き出して戻す一連の動作（モップで汚れを突く等）。
    /// アイテム自体が動き、手は GripPoint を掴んだまま付いていく。
    /// 突き出しの先端に届いた時点で onContact を呼ぶため、「先に効果だけ出て、あとから手が動く」ようには見えない。
    /// </summary>
    [Serializable]
    public sealed class ThrustSequence
    {
        [Tooltip("アイテムを突き出す距離。対象がこれより近い場合は対象までで止まる")]
        [SerializeField] private float _thrustDistance = 0.35f;
        [Tooltip("突き出しきるまでの秒数")]
        [SerializeField] private float _outDuration = 0.1f;
        [Tooltip("突き出した位置から元の持ち方へ戻るまでの秒数")]
        [SerializeField] private float _returnDuration = 0.18f;

        public async UniTask RunAsync(PlayerHands hands, Vector3 worldPoint, Action onContact, CancellationToken ct)
        {
            var data = hands.HeldData;
            Vector3 offset = ThrustOffset(hands, data, worldPoint);

            await hands.LerpItemPoseAsync(hands.HeldPose(data), () => ThrustPose(hands, data, offset), _outDuration, ct);
            onContact?.Invoke();
            await hands.LerpItemPoseAsync(ThrustPose(hands, data, offset), () => hands.HeldPose(data), _returnDuration, ct);
        }

        /// <summary>
        /// 突き出す方向と量（視点ローカルのオフセット）。
        /// 保持姿勢からの相対量なので、突き出している最中に移動しても手元が置き去りにならない。
        /// </summary>
        private Vector3 ThrustOffset(PlayerHands hands, ItemData data, Vector3 worldPoint)
        {
            var anchor = hands.Anchor;
            Vector3 holdPosition = anchor.TransformPoint(hands.Poses.HeldPose(data).Position);
            Vector3 toPoint = worldPoint - holdPosition;
            Vector3 direction = toPoint.sqrMagnitude > 0.0001f ? toPoint.normalized : anchor.forward;
            return anchor.InverseTransformDirection(direction * Mathf.Min(_thrustDistance, toPoint.magnitude));
        }

        /// <summary>保持姿勢から視点ローカルで offset だけ突き出した姿勢</summary>
        private static ItemPose ThrustPose(PlayerHands hands, ItemData data, Vector3 offset)
        {
            var held = hands.HeldPose(data);
            return ItemPose.Local(held.Position + offset, held.Rotation);
        }
    }
}
