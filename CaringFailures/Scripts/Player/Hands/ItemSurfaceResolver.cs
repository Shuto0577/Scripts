using System.Collections.Generic;
using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// Use Motion が Surface のアイテムの形（メッシュの頂点・道具の先）を調べ、
    /// 面をなぞる間のアイテムの位置と、面をなぞる座標系の向きを求める。
    /// </summary>
    public sealed class ItemSurfaceResolver
    {
        /// <summary>道具の先の中央を求めるとき、先の端から長さのこの割合までを「先」とみなす（モップの頭の部分）</summary>
        private const float TipSliceRatio = 0.1f;

        /// <summary>
        /// 道具の先（モップの頭の中央など）。面をなぞる間、ここをクロスヘアの当たった点に合わせる。
        /// アイテム基準（スケール非依存）
        /// </summary>
        private Vector3 _tipInItemFrame;

        /// <summary>
        /// 見た目の形の点（アイテム基準）。面をなぞる間、一番低い所を面に接する高さへそろえるのに使う。
        /// メッシュの頂点。読めないメッシュだけ、範囲の箱の角で代わりにする
        /// </summary>
        private readonly List<Vector3> _shapePoints = new List<Vector3>();

        /// <summary>
        /// 面をなぞる座標系の向き（上＝面の法線、前＝なぞる方向）。ItemData の Using Local Rotation はこの向きが基準。
        /// </summary>
        public static Quaternion FrameRotation(Vector3 normal, Transform anchor)
        {
            SurfaceStrokeMotion.GetSurfaceAxes(normal, anchor, out Vector3 forward, out _);
            return Quaternion.LookRotation(forward, normal);
        }

        /// <summary>
        /// 面をなぞる間の位置合わせに使う形を求める（アイテムを持った時に一度だけ。Surface 以外のアイテムは空にする）。
        /// 形はメッシュの頂点で取る。範囲の箱では、柄が斜めに付いた道具（金のモップ）で何も無い角が一番低い所になり、浮いてしまうため。
        /// 道具の先は、両手持ち（モップ）なら一番長い方向で手から遠い端の、先の部分（頭）の中央。片手持ち（スポンジ等）はアイテムの原点。
        /// </summary>
        /// <param name="leftGrip">片手持ちなら null</param>
        public void Analyze(GameObject instance, ItemData data, Transform rightGrip, Transform leftGrip)
        {
            _shapePoints.Clear();
            _tipInItemFrame = Vector3.zero;
            if (data == null || data.UseMotion != ItemUseMotion.Surface) return;

            var item = instance.transform;
            Quaternion toItem = Quaternion.Inverse(item.rotation);

            foreach (Renderer itemRenderer in instance.GetComponentsInChildren<Renderer>(true))
            {
                if (EffectRenderers.IsEffect(itemRenderer)) continue;
                AddShapePoints(itemRenderer, item, toItem, warnIfUnreadable: leftGrip != null);
            }

            if (leftGrip == null || _shapePoints.Count == 0) return;

            GetRange(_shapePoints, -1, 0f, 0f, out Vector3 min, out Vector3 max);
            Vector3 size = max - min;
            int longAxis = size.x >= size.y && size.x >= size.z ? 0 : size.y >= size.z ? 1 : 2;
            Vector3 gripCenter = toItem * ((rightGrip.position + leftGrip.position) * 0.5f - item.position);
            bool tipIsMax = Mathf.Abs(max[longAxis] - gripCenter[longAxis]) > Mathf.Abs(min[longAxis] - gripCenter[longAxis]);
            float tipEnd = tipIsMax ? max[longAxis] : min[longAxis];

            // 全体の範囲の中央だと、柄が斜めの道具では頭から外れるので、先の部分だけの範囲の中央を取る
            GetRange(_shapePoints, longAxis, tipEnd, size[longAxis] * TipSliceRatio, out Vector3 tipMin, out Vector3 tipMax);
            _tipInItemFrame = (tipMin + tipMax) * 0.5f;
            _tipInItemFrame[longAxis] = tipEnd;
        }

        /// <summary>
        /// 面をなぞる間のアイテムの位置。道具の先を面の上でクロスヘアの当たった点（往復中はその点のまわり）に合わせ、
        /// 法線方向は、見た目の一番低い所が面から surfaceOffset だけ浮く高さにする。
        /// 角度によっては先より低くなる所（モップの頭の角など）があるので、先ではなく一番低い所で高さを決める。
        /// </summary>
        public Vector3 RestPosition(Vector3 point, Vector3 normal, Quaternion rotation, float surfaceOffset)
        {
            Vector3 position = point - rotation * _tipInItemFrame;

            // 先そのものの高さ（0）も候補に入れる。見た目が無いアイテムでも先が面に接する
            float lowest = 0f;
            foreach (Vector3 shapePoint in _shapePoints)
                lowest = Mathf.Min(lowest, Vector3.Dot(rotation * (shapePoint - _tipInItemFrame), normal));

            return position + normal * (surfaceOffset - lowest);
        }

        /// <summary>Renderer の形の点をアイテム基準で加える。メッシュが読めなければ範囲の箱の角で代わりにする。</summary>
        private void AddShapePoints(Renderer itemRenderer, Transform item, Quaternion toItem, bool warnIfUnreadable)
        {
            Transform rendererTransform = itemRenderer.transform;
            Mesh mesh = itemRenderer is MeshRenderer && itemRenderer.TryGetComponent(out MeshFilter filter) ? filter.sharedMesh : null;
            if (mesh != null && mesh.isReadable)
            {
                foreach (Vector3 vertex in mesh.vertices)
                    _shapePoints.Add(toItem * (rendererTransform.TransformPoint(vertex) - item.position));
                return;
            }

            if (warnIfUnreadable)
            {
                Debug.LogWarning($"[ItemSurfaceResolver] {itemRenderer.name} のメッシュが読めない（FBX の Read/Write が無効）ため、" +
                                 "拭く姿勢の高さを範囲の箱で測る。形によっては浮いて見えるので、FBX の Read/Write を有効にすること。", itemRenderer);
            }

            Bounds local = itemRenderer.localBounds;
            for (int corner = 0; corner < 8; corner++)
            {
                var cornerLocal = new Vector3(
                    (corner & 1) == 0 ? local.min.x : local.max.x,
                    (corner & 2) == 0 ? local.min.y : local.max.y,
                    (corner & 4) == 0 ? local.min.z : local.max.z);
                _shapePoints.Add(toItem * (rendererTransform.TransformPoint(cornerLocal) - item.position));
            }
        }

        /// <summary>点の範囲。axis が 0 以上なら、その軸で end から band 以内の点だけを対象にする。</summary>
        private static void GetRange(List<Vector3> points, int axis, float end, float band, out Vector3 min, out Vector3 max)
        {
            min = Vector3.positiveInfinity;
            max = Vector3.negativeInfinity;
            foreach (Vector3 point in points)
            {
                if (axis >= 0 && Mathf.Abs(point[axis] - end) > band) continue;
                min = Vector3.Min(min, point);
                max = Vector3.Max(max, point);
            }
        }
    }
}
