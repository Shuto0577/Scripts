using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// 持っているアイテムの GripPoint を掴み続ける手（weight = 1）。アイテムが動けば手も付いていく。
    /// 持ち替え直後など weight が1でなければ、blendDuration かけて1へ上げる。
    /// </summary>
    public sealed class HoldGripHandState : IHandState
    {
        private readonly Transform _grip;
        private readonly float _blendDuration;

        public HoldGripHandState(Transform grip, float blendDuration)
        {
            _grip = grip;
            _blendDuration = blendDuration;
        }

        public HandTarget Tick(HandTarget current, float deltaTime)
            => HandTarget.Toward(_grip.position, _grip.rotation,
                HandTarget.StepWeight(current.Weight, 1f, _blendDuration, deltaTime));
    }
}
