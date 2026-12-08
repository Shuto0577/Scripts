using UnityEngine;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 床を上から見た、Y軸で回した長方形。検証用ステージに置く家具・柱・壁が床のどこを占めるかを表す。
    /// 座標はワールドの (x, z) を Vector2 の (x, y) に入れて扱う。回転は Unity の Y 軸回転（度）と同じ向き。
    /// </summary>
    public readonly struct ArenaFootprint
    {
        /// <summary>長方形の中心（ワールドの x, z）。</summary>
        public readonly Vector2 Center;

        /// <summary>回す前の横幅・奥行きの半分（ローカルの x, z）。</summary>
        public readonly Vector2 HalfSize;

        /// <summary>Y 軸の回転（度）。</summary>
        public readonly float YawDegrees;

        private readonly Vector2 _axisX;
        private readonly Vector2 _axisZ;

        public ArenaFootprint(Vector2 center, Vector2 size, float yawDegrees)
        {
            Center = center;
            HalfSize = size * 0.5f;
            YawDegrees = yawDegrees;

            // Quaternion.Euler(0, yaw, 0) でローカルの +X は (cos, -sin)、+Z は (sin, cos) へ向く
            float radians = yawDegrees * Mathf.Deg2Rad;
            float cos = Mathf.Cos(radians);
            float sin = Mathf.Sin(radians);
            _axisX = new Vector2(cos, -sin);
            _axisZ = new Vector2(sin, cos);
        }

        /// <summary>回した後の、軸にそろった外接長方形の半分の大きさ。</summary>
        public Vector2 BoundsHalfExtents =>
            new Vector2(
                Mathf.Abs(_axisX.x) * HalfSize.x + Mathf.Abs(_axisZ.x) * HalfSize.y,
                Mathf.Abs(_axisX.y) * HalfSize.x + Mathf.Abs(_axisZ.y) * HalfSize.y
            );

        /// <summary>点が、各辺を <paramref name="inflate"/> だけ外へ広げた長方形の中にあるか。</summary>
        public bool Contains(Vector2 point, float inflate = 0f)
        {
            Vector2 local = point - Center;
            return Mathf.Abs(Vector2.Dot(local, _axisX)) <= HalfSize.x + inflate
                && Mathf.Abs(Vector2.Dot(local, _axisZ)) <= HalfSize.y + inflate;
        }

        /// <summary>点から長方形の縁までの距離。中にあれば 0。</summary>
        public float DistanceTo(Vector2 point)
        {
            Vector2 local = point - Center;
            float dx = Mathf.Max(Mathf.Abs(Vector2.Dot(local, _axisX)) - HalfSize.x, 0f);
            float dz = Mathf.Max(Mathf.Abs(Vector2.Dot(local, _axisZ)) - HalfSize.y, 0f);
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        /// <summary>
        /// 2つの長方形の間に <paramref name="gap"/> 以上のすき間があるか。
        /// 両方の各辺を gap/2 ずつ広げて重ならないかで調べるので、角どうしでは実際より近いとみなす（安全側）。
        /// </summary>
        public bool IsSeparatedFrom(ArenaFootprint other, float gap)
        {
            float pad = gap * 0.5f;
            Vector2 offset = other.Center - Center;
            return IsSeparatedAlong(_axisX, other, offset, pad)
                || IsSeparatedAlong(_axisZ, other, offset, pad)
                || IsSeparatedAlong(other._axisX, other, offset, pad)
                || IsSeparatedAlong(other._axisZ, other, offset, pad);
        }

        private bool IsSeparatedAlong(Vector2 axis, ArenaFootprint other, Vector2 offset, float pad)
        {
            float distance = Mathf.Abs(Vector2.Dot(offset, axis));
            return distance > ProjectedRadius(axis) + other.ProjectedRadius(axis) + pad * 2f;
        }

        private float ProjectedRadius(Vector2 axis) =>
            HalfSize.x * Mathf.Abs(Vector2.Dot(_axisX, axis))
            + HalfSize.y * Mathf.Abs(Vector2.Dot(_axisZ, axis));
    }
}
