using System;
using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// 面をなぞる道具（撫でる・スポンジ・モップ）の「なぞる点」を、視線先の点を中心に自動で動かす計算。
    /// 視点を振ってこする操作は画面酔いにつながるため、使用ボタンを押している間は道具側が勝手に動く。
    ///
    /// 動きは面の上の2方向で作る。「前」は視線の向きを面へ写した方向（床なら奥行き、体なら上下）、
    /// 「横」は面の法線と前に直交する方向。押し始めるたびに中心から動き始める。
    /// </summary>
    [Serializable]
    public class SurfaceStrokeMotion
    {
        [Tooltip("撫でる・スポンジで円を描く半径（m）")]
        [SerializeField] private float _circleRadius = 0.07f;

        [Tooltip("円を1周する秒数")]
        [SerializeField] private float _circlePeriod = 0.9f;

        [Tooltip("押し始めてから円の大きさが最大になるまでの秒数。いきなり円の端へ飛ばないようにする")]
        [SerializeField] private float _circleGrowDuration = 0.2f;

        [Tooltip("モップを前後に動かす幅（中心から片側, m）")]
        [SerializeField] private float _sweepAmplitude = 0.3f;

        [Tooltip("モップを1往復する秒数")]
        [SerializeField] private float _sweepPeriod = 1.0f;

        /// <summary>視線の向きが面の法線とほぼ平行なとき（体を正面から見ている等）に、前の基準を視点の上へ切り替える境目</summary>
        private const float MinProjectedForward = 0.3f;

        private float _time;
        private int _lastFrame = int.MinValue;

        /// <summary>
        /// このフレームの、なぞる点の中心からのずれ（ワールド、面の上）。なぞっている間は毎フレーム1回呼ぶこと。
        /// 前のフレームに呼ばれていなければ（押し直した等）、動きを最初からやり直す。
        /// </summary>
        public Vector3 Advance(SurfaceStrokePattern pattern, Vector3 normal, Transform view)
        {
            if (_lastFrame < Time.frameCount - 1) _time = 0f;
            else if (_lastFrame != Time.frameCount) _time += Time.deltaTime;
            _lastFrame = Time.frameCount;

            GetSurfaceAxes(normal, view, out Vector3 forward, out Vector3 right);

            if (pattern == SurfaceStrokePattern.BackAndForth)
            {
                float sweep = Mathf.Sin(2f * Mathf.PI * _time / Mathf.Max(0.01f, _sweepPeriod));
                return forward * (_sweepAmplitude * sweep);
            }

            float angle = 2f * Mathf.PI * _time / Mathf.Max(0.01f, _circlePeriod);
            float grow = _circleGrowDuration > 0f ? Mathf.Clamp01(_time / _circleGrowDuration) : 1f;
            return (right * Mathf.Cos(angle) + forward * Mathf.Sin(angle)) * (_circleRadius * grow);
        }

        /// <summary>
        /// 面の上の「前」（往復の方向）と「横」。前は視線の向きを面へ写した方向。
        /// モップの頭の向きを往復の方向と直角にそろえるため、面をなぞる姿勢の計算（ItemSurfaceResolver）からも使う。
        /// </summary>
        public static void GetSurfaceAxes(Vector3 normal, Transform view, out Vector3 forward, out Vector3 right)
        {
            forward = Vector3.ProjectOnPlane(view.forward, normal);
            if (forward.magnitude < MinProjectedForward) forward = Vector3.ProjectOnPlane(view.up, normal);
            if (forward.sqrMagnitude < 0.0001f) forward = Vector3.ProjectOnPlane(Vector3.forward, normal);

            forward.Normalize();
            right = Vector3.Cross(normal, forward).normalized;
        }
    }
}
