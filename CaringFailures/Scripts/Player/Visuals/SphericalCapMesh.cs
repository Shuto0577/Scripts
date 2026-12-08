using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// 原点を中心とする球面のうち、+Z 方向の一部（お椀状の曲面）を作る。
    /// 原点（目の位置）から見ると、どの方向にも同じ距離にある曲面＝コンタクトレンズの形になる。
    /// UV はレンズを正面から見た円で、中心が (0.5, 0.5)、縁が中心から 0.5 の距離になる。
    /// </summary>
    public static class SphericalCapMesh
    {
        /// <param name="radius">原点から曲面までの距離</param>
        /// <param name="coverAngleDegrees">+Z 軸から縁までの角度</param>
        /// <param name="rings">中心から縁までの分割数</param>
        /// <param name="segments">円周方向の分割数</param>
        public static Mesh Build(float radius, float coverAngleDegrees, int rings, int segments)
        {
            float coverAngle = coverAngleDegrees * Mathf.Deg2Rad;
            float sinCover = Mathf.Sin(coverAngle);

            int ringVertexCount = segments + 1; // UV の継ぎ目のため、周の最初と最後を別の頂点にする
            var vertices = new Vector3[(rings + 1) * ringVertexCount];
            var uvs = new Vector2[vertices.Length];

            for (int ring = 0; ring <= rings; ring++)
            {
                float polar = coverAngle * ring / rings;
                float sinPolar = Mathf.Sin(polar);
                float cosPolar = Mathf.Cos(polar);

                for (int seg = 0; seg <= segments; seg++)
                {
                    float azimuth = 2f * Mathf.PI * seg / segments;
                    float cosAz = Mathf.Cos(azimuth);
                    float sinAz = Mathf.Sin(azimuth);

                    int index = ring * ringVertexCount + seg;
                    vertices[index] = new Vector3(sinPolar * cosAz, sinPolar * sinAz, cosPolar) * radius;

                    // 正面から見た見かけの半径で円に並べる（縁がちょうど半径 0.5）
                    float uvRadius = 0.5f * sinPolar / sinCover;
                    uvs[index] = new Vector2(0.5f + uvRadius * cosAz, 0.5f + uvRadius * sinAz);
                }
            }

            var triangles = new int[rings * segments * 6];
            int t = 0;
            for (int ring = 0; ring < rings; ring++)
            {
                for (int seg = 0; seg < segments; seg++)
                {
                    int a = ring * ringVertexCount + seg;
                    int b = a + 1;
                    int c = a + ringVertexCount;
                    int d = c + 1;

                    triangles[t++] = a; triangles[t++] = c; triangles[t++] = b;
                    triangles[t++] = b; triangles[t++] = c; triangles[t++] = d;
                }
            }

            var mesh = new Mesh
            {
                name = "SphericalCap",
                vertices = vertices,
                uv = uvs,
                triangles = triangles
            };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
