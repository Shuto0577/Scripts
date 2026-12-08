using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// 設置物のスイッチ等へ手を伸ばして触れる一連の動作。届いた時点で onContact を呼ぶ。
    ///
    /// 使う手は「空いている手」を優先する。素手なら右手、片手持ちなら空いている左手（アイテムは持ったまま）、
    /// 両手持ちなら右手だけ一時的にアイテムから離す（左手は持ったまま）。
    /// </summary>
    [Serializable]
    public sealed class TouchSequence
    {
        [Tooltip("設置物のスイッチ等へ手を伸ばしきるまでの秒数")]
        [SerializeField] private float _reachDuration = 0.2f;
        [Tooltip("触れたあと、手が元の位置へ戻るまでの秒数")]
        [SerializeField] private float _returnDuration = 0.25f;

        public async UniTask RunAsync(PlayerHands hands, Vector3 worldPoint, Vector3 worldNormal, Action onContact,
            CancellationToken ct)
        {
            var hand = PickHand(hands);
            var touch = new TouchHandState(hand.State, worldPoint, worldNormal, hands.SurfaceOffset, hands.Anchor,
                hands.PalmEulerOffset);
            hand.ChangeState(touch);

            try
            {
                await touch.PlayAsync(_reachDuration, _returnDuration, onContact, ct);
            }
            finally
            {
                hand.ChangeState(touch.ReturnTo);
            }
        }

        private static HandController PickHand(PlayerHands hands)
        {
            if (hands.HeldInstance == null) return hands.RightHand;
            if (!hands.IsTwoHanded && hands.LeftHand.IsAssigned) return hands.LeftHand;
            return hands.RightHand;
        }
    }
}
