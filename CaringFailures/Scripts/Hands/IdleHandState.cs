namespace CaringFailures
{
    /// <summary>何も持っていない手。weight を0へ戻し、腕をベースアニメーションへ戻す。</summary>
    public sealed class IdleHandState : IHandState
    {
        private readonly float _releaseDuration;

        /// <param name="releaseDuration">ベースアニメーションへ戻りきるまでの秒数</param>
        public IdleHandState(float releaseDuration) => _releaseDuration = releaseDuration;

        public HandTarget Tick(HandTarget current, float deltaTime)
            => HandTarget.Free(current, HandTarget.StepWeight(current.Weight, 0f, _releaseDuration, deltaTime));
    }
}
