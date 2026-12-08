using UnityEngine;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 三角形の集まり（NavMesh の三角形分割など）から、面のどこかの1点を偏りなく選ぶ。
    /// 三角形ごとに大きさが違うので、面積に比例した確率で三角形を選び、その中から一様に点を選ぶ
    /// （三角形を等確率で選ぶと、細かく分割された場所ばかりに偏るため）。
    /// 乱数は呼ぶ側が渡すので、テストでは結果を固定できる。
    /// </summary>
    public sealed class PanicStressorTriangleSampler
    {
        private readonly Vector3[] _vertices;
        private readonly int[] _indices;
        private readonly float[] _cumulativeAreas;

        /// <param name="vertices">頂点の位置。</param>
        /// <param name="indices">3つずつで1つの三角形を表す頂点の番号。</param>
        public PanicStressorTriangleSampler(Vector3[] vertices, int[] indices)
        {
            _vertices = vertices;
            _indices = indices;
            int triangleCount = indices.Length / 3;
            _cumulativeAreas = new float[triangleCount];
            float total = 0f;
            for (int t = 0; t < triangleCount; t++)
            {
                total += TriangleArea(t);
                _cumulativeAreas[t] = total;
            }
        }

        /// <summary>選べる三角形があるか（面積が 0 なら選べない）。</summary>
        public bool HasArea => _cumulativeAreas.Length > 0 && TotalArea > 0f;

        private float TotalArea => _cumulativeAreas[_cumulativeAreas.Length - 1];

        /// <summary>面のどこかの1点を選ぶ。<see cref="HasArea"/> が false の時は呼ばない。</summary>
        public Vector3 Pick(System.Random random)
        {
            float target = (float)random.NextDouble() * TotalArea;
            int triangle = FindTriangle(target);

            Vector3 a = _vertices[_indices[triangle * 3]];
            Vector3 b = _vertices[_indices[triangle * 3 + 1]];
            Vector3 c = _vertices[_indices[triangle * 3 + 2]];

            // 平行四辺形の中で一様に選び、三角形の外に出た分は折り返す
            float u = (float)random.NextDouble();
            float v = (float)random.NextDouble();
            if (u + v > 1f)
            {
                u = 1f - u;
                v = 1f - v;
            }
            return a + (b - a) * u + (c - a) * v;
        }

        // 累積の面積が target を超える最初の三角形（二分探索）
        private int FindTriangle(float target)
        {
            int low = 0;
            int high = _cumulativeAreas.Length - 1;
            while (low < high)
            {
                int mid = (low + high) / 2;
                if (_cumulativeAreas[mid] < target)
                    low = mid + 1;
                else
                    high = mid;
            }
            return low;
        }

        private float TriangleArea(int triangle)
        {
            Vector3 a = _vertices[_indices[triangle * 3]];
            Vector3 b = _vertices[_indices[triangle * 3 + 1]];
            Vector3 c = _vertices[_indices[triangle * 3 + 2]];
            return Vector3.Cross(b - a, c - a).magnitude * 0.5f;
        }
    }
}
