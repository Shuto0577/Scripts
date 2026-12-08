using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// 床などにあるアイテムの GripPoint へ手を伸ばす手。reachDuration かけて weight を1へ上げ、上がりきったら届いたことにする。
    /// アイテムはまだ動かさない。
    /// </summary>
    public sealed class ReachHandState : IHandState
    {
        private readonly Transform _grip;
        private readonly float _reachDuration;

        /// <summary>手が GripPoint に届いたか（weight が1になった）</summary>
        public bool IsReached { get; private set; }

        public ReachHandState(Transform grip, float reachDuration)
        {
            _grip = grip;
            _reachDuration = reachDuration;
        }

        public HandTarget Tick(HandTarget current, float deltaTime)
        {
            float weight = HandTarget.StepWeight(current.Weight, 1f, _reachDuration, deltaTime);
            IsReached = weight >= 1f;
            return HandTarget.Toward(_grip.position, _grip.rotation, weight);
        }
    }
}
