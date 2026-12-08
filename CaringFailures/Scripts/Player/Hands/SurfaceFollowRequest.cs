using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// 視線先の面をなぞる要求と、その強さ。アイテムの姿勢（面へ寄せる）と素手の右手（面へ当てる）の両方が同じ値を使う。
    ///
    /// 「押している間だけ true」というフラグを持たせず、最後に要求された時刻で判定している。
    /// ボタンを離した通知が届かなくても必ず元へ戻る。
    /// </summary>
    public sealed class SurfaceFollowRequest
    {
        private float _holdUntil = -1f;

        /// <summary>なぞっている面の点（ワールド）</summary>
        public Vector3 Point { get; private set; }

        /// <summary>なぞっている面の法線（ワールド・正規化済み）</summary>
        public Vector3 Normal { get; private set; } = Vector3.up;

        /// <summary>面へ寄せる強さ。0＝通常の姿勢、1＝視線先の面に当てている</summary>
        public float Weight { get; private set; }

        /// <param name="releaseDelay">要求が途切れてから戻り始めるまでの猶予（秒）</param>
        public void Request(Vector3 worldPoint, Vector3 worldNormal, float releaseDelay)
        {
            _holdUntil = Time.time + releaseDelay;
            Point = worldPoint;
            Normal = worldNormal.sqrMagnitude > 0.0001f ? worldNormal.normalized : Vector3.up;
        }

        /// <summary>要求が続いている間だけ強さを上げる。毎フレーム呼ぶ</summary>
        /// <param name="blocked">演出中など、なぞってはいけない間は true（要求があっても戻す）</param>
        public void UpdateWeight(float blendDuration, bool blocked)
        {
            bool requested = Time.time <= _holdUntil && !blocked;
            float step = blendDuration > 0f ? Time.deltaTime / blendDuration : 1f;
            Weight = Mathf.MoveTowards(Weight, requested ? 1f : 0f, step);
        }

        /// <summary>面から offset だけ浮かせた接触位置</summary>
        public Vector3 ContactPoint(float offset) => Point + Normal * offset;
    }
}
