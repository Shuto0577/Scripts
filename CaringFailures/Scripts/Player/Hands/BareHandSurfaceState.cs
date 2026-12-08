using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// 何も持っていない右手。なぞる要求がある間は、素手で視線先の面へ手のひらを当ててなぞる。
    /// 要求が無ければ何も持たない手と同じく、腕をベースアニメーションへ戻す。
    /// </summary>
    public sealed class BareHandSurfaceState : IHandState
    {
        private readonly SurfaceFollowRequest _surface;
        private readonly Transform _anchor;
        private readonly float _surfaceOffset;
        private readonly Vector3 _palmEulerOffset;
        private readonly float _releaseDuration;

        /// <param name="surface">なぞる要求（点・法線・強さ）。持ち主が毎フレーム更新する</param>
        /// <param name="surfaceOffset">面からどれだけ浮かせるか</param>
        /// <param name="palmEulerOffset">手のひらが面を向くようにする補正</param>
        /// <param name="releaseDuration">なぞっていない間、ベースアニメーションへ戻りきるまでの秒数</param>
        public BareHandSurfaceState(SurfaceFollowRequest surface, Transform anchor, float surfaceOffset,
            Vector3 palmEulerOffset, float releaseDuration)
        {
            _surface = surface;
            _anchor = anchor;
            _surfaceOffset = surfaceOffset;
            _palmEulerOffset = palmEulerOffset;
            _releaseDuration = releaseDuration;
        }

        public HandTarget Tick(HandTarget current, float deltaTime)
        {
            // なぞる強さそのものが腕の介入量になる（要求の側で既に滑らかに変化しているので、ここで二重にブレンドしない）
            if (_surface.Weight > 0f)
            {
                return HandTarget.Toward(_surface.ContactPoint(_surfaceOffset),
                    TouchHandState.PalmToward(_surface.Normal, _anchor, _palmEulerOffset), _surface.Weight);
            }
            return HandTarget.Free(current, HandTarget.StepWeight(current.Weight, 0f, _releaseDuration, deltaTime));
        }
    }
}
