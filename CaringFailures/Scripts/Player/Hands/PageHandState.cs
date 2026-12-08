using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// 資料の GripPoint を持ちつつ、めくる間だけ指定されたページの角（Transform）へ付いていく手。
    /// 付いていく先が動けば手も一緒に動くので、ページを回せば手がページをめくっているように見える。
    /// 先を外すと、最後に付いていた位置から持っている位置へ滑らかに戻る。
    /// </summary>
    public sealed class PageHandState : IHandState
    {
        private readonly IHandState _holding;
        private readonly float _blendDuration;

        private Transform _corner;

        /// <summary>ページの角へ寄っている度合い。0＝持っている位置、1＝ページの角</summary>
        private float _weight;

        private Vector3 _position;
        private Quaternion _rotation = Quaternion.identity;

        /// <param name="holding">資料を持っている状態（GripPoint を掴む）</param>
        /// <param name="blendDuration">持っている位置とページの角の間を行き来する秒数</param>
        public PageHandState(IHandState holding, float blendDuration)
        {
            _holding = holding;
            _blendDuration = blendDuration;
        }

        /// <summary>付いていくページの角。null で持っている位置へ戻る</summary>
        public void SetCorner(Transform corner) => _corner = corner;

        public HandTarget Tick(HandTarget current, float deltaTime)
        {
            _weight = HandTarget.StepWeight(_weight, _corner != null ? 1f : 0f, _blendDuration, deltaTime);

            // 戻るときは最後に付いていた位置から持っている位置へ戻す（付いていく先の姿勢は更新しない）
            if (_corner != null)
            {
                _position = _corner.position;
                _rotation = _corner.rotation;
            }

            return HandTarget.Overlay(_holding.Tick(current, deltaTime), _position, _rotation,
                Mathf.SmoothStep(0f, 1f, _weight));
        }
    }
}
