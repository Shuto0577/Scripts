using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Assertions;

namespace CaringFailures
{
    /// <summary>
    /// スキンメッシュの「今の姿勢」の表面に、レイがどこで当たるか（位置・法線・UV）を求める。
    ///
    /// RaycastHit.textureCoord は MeshCollider にしか値が入らない。だが MeshCollider を姿勢に追従させるには、
    /// 全身を BakeMesh して当たり判定を作り直し続けるしかなく、重くて一定間隔でスパイクが出る。
    /// そこで問い合わせが来たときだけ、レイの通り道にある部位の頂点をその場でスキン計算し、
    /// 三角形と直接交差判定する。毎フレーム問い合わせても、その時点の姿勢に当たる。
    ///
    /// 【部位】頂点を一番強く動かすボーンごとに三角形を分けたもの。起動時に1回だけ作る。
    /// 部位の今の範囲（CalculateRegionBounds）は、レイの通らない部位を省くのと、
    /// 体の当たり判定（SkinnedBodyColliders）の形の両方に使う。
    ///
    /// スキン計算は線形ブレンド（品質設定の Skin Weights 4 ボーン前提。このメッシュは最大3ボーン）。
    /// ブレンドシェイプは計算に含めていない（このメッシュには無い）。
    /// </summary>
    public class SkinnedMeshUvProbe : MonoBehaviour
    {
        /// <summary>レイが体の表面に当たった結果</summary>
        public struct SurfaceHit
        {
            /// <summary>当たった位置（ワールド）</summary>
            public Vector3 Point;

            /// <summary>当たった三角形の面の向き（ワールド）</summary>
            public Vector3 Normal;

            /// <summary>当たった位置の UV（第1チャンネル）</summary>
            public Vector2 Uv;

            /// <summary>レイの始点からの距離</summary>
            public float Distance;
        }

        /// <summary>部位の頂点を動かすボーン1本と、そのボーンが動かす頂点のバインドポーズでの範囲（そのボーン基準）</summary>
        private struct Influence
        {
            public int BoneIndex;
            public Bounds Bounds;
        }

        /// <summary>1つのボーンが主に動かす三角形のまとまり</summary>
        private struct BoneRegion
        {
            /// <summary>主に動かすボーン。部位の範囲はこのボーン基準の箱で表す</summary>
            public int BoneIndex;

            /// <summary>部位の三角形の頂点を動かすボーンすべて（重みが少しでもあるもの）</summary>
            public Influence[] Influences;

            /// <summary>部位の三角形（_triangles 上の先頭位置）</summary>
            public int[] TriangleStarts;
        }

        [Tooltip("当たり判定とUVの取得元になるスキンメッシュ")]
        [SerializeField] private SkinnedMeshRenderer _renderer;

        /// <summary>裏向きと、レイとほぼ平行な三角形を除くしきい値</summary>
        private const float ParallelEpsilon = 1e-8f;

        private static readonly Vector3[] BoxCorners =
        {
            new Vector3(-1, -1, -1), new Vector3(1, -1, -1), new Vector3(-1, 1, -1), new Vector3(1, 1, -1),
            new Vector3(-1, -1, 1), new Vector3(1, -1, 1), new Vector3(-1, 1, 1), new Vector3(1, 1, 1),
        };

        private Transform[] _bones;
        private Matrix4x4[] _bindposes;
        private Vector3[] _bindVertices;
        private BoneWeight[] _weights;
        private Vector2[] _uvs;
        private int[] _triangles;
        private BoneRegion[] _regions;

        // 姿勢ごとの作業領域。同じ姿勢の間は、同じボーン・頂点を何度も計算しない。
        // フレーム番号ではなく姿勢の版で見分けるのは、同じフレームでもアニメーション前（Update）と
        // 後（LateUpdate）で姿勢が変わり、混ぜると部位の範囲と頂点が食い違うため
        private int _poseVersion;
        private int _poseFrame = -1;
        private Matrix4x4[] _boneToWorld;
        private Matrix4x4[] _worldToBone;
        private Matrix4x4[] _skinMatrices;
        private Vector3[] _skinnedVertices;
        private int[] _skinnedVersion;

        // 視線は同じ姿勢・同じレイで何度も問い合わせが来る（部位ごとの視線用の箱に1つずつ当たるため）
        private int _cachedVersion = -1;
        private Ray _cachedRay;
        private float _cachedMaxDistance;
        private bool _cachedFound;
        private SurfaceHit _cachedHit;

        /// <summary>表面の元になっているスキンメッシュ</summary>
        public SkinnedMeshRenderer Renderer => _renderer;

        /// <summary>部位の数。頂点を主に動かすことのないボーン（IK用など）は部位にならない</summary>
        public int RegionCount => _regions != null ? _regions.Length : 0;

        /// <summary>部位を主に動かすボーン。CalculateRegionBounds の範囲はこのボーン基準</summary>
        public Transform GetRegionBone(int region) => _bones[_regions[region].BoneIndex];

        private void Awake()
        {
            Assert.IsNotNull(_renderer, "[SkinnedMeshUvProbe] スキンメッシュが未設定のため、体の当たり判定を作れない。");

            Mesh mesh = _renderer.sharedMesh;
            if (mesh == null || !mesh.isReadable)
            {
                Debug.LogError("[SkinnedMeshUvProbe] スキンメッシュのメッシュが無いか、Read/Write が無効なため頂点を読めない。" +
                               "体に触れず、体も洗えない。", this);
                return;
            }

            _bones = _renderer.bones;
            _bindposes = mesh.bindposes;
            _bindVertices = mesh.vertices;
            _weights = mesh.boneWeights;
            _uvs = mesh.uv;
            _triangles = mesh.triangles;

            _boneToWorld = new Matrix4x4[_bones.Length];
            _worldToBone = new Matrix4x4[_bones.Length];
            _skinMatrices = new Matrix4x4[_bones.Length];
            _skinnedVertices = new Vector3[_bindVertices.Length];
            _skinnedVersion = new int[_bindVertices.Length];

            _regions = BuildRegions();
        }

        /// <summary>
        /// 三角形を、頂点を一番強く動かすボーンごとに分ける。
        /// 境目の三角形は、関係する部位すべてに入れる（どちらの部位を通るレイでも見つけられるように）。
        /// </summary>
        private BoneRegion[] BuildRegions()
        {
            int boneCount = _bones.Length;

            var dominantBone = new int[_bindVertices.Length];
            for (int v = 0; v < dominantBone.Length; v++) dominantBone[v] = DominantBone(_weights[v]);

            var regionOfBone = new int[boneCount];
            for (int b = 0; b < boneCount; b++) regionOfBone[b] = -1;

            var regionBones = new List<int>();
            var triangleStarts = new List<List<int>>();
            for (int t = 0; t < _triangles.Length; t += 3)
            {
                for (int corner = 0; corner < 3; corner++)
                {
                    int bone = dominantBone[_triangles[t + corner]];
                    if (_bones[bone] == null) continue;

                    if (regionOfBone[bone] < 0)
                    {
                        regionOfBone[bone] = regionBones.Count;
                        regionBones.Add(bone);
                        triangleStarts.Add(new List<int>());
                    }

                    List<int> starts = triangleStarts[regionOfBone[bone]];
                    if (starts.Count == 0 || starts[starts.Count - 1] != t) starts.Add(t);
                }
            }

            var regions = new BoneRegion[regionBones.Count];
            for (int r = 0; r < regions.Length; r++)
            {
                regions[r] = new BoneRegion
                {
                    BoneIndex = regionBones[r],
                    TriangleStarts = triangleStarts[r].ToArray(),
                    Influences = BuildInfluences(triangleStarts[r]),
                };
            }
            return regions;
        }

        /// <summary>
        /// 部位の三角形の頂点を、それを動かすボーンごとに、そのボーン基準のバインドポーズの位置で囲む。
        /// </summary>
        private Influence[] BuildInfluences(List<int> triangleStarts)
        {
            var boundsOfBone = new Dictionary<int, Bounds>();
            foreach (int start in triangleStarts)
            {
                for (int corner = 0; corner < 3; corner++)
                {
                    int vertex = _triangles[start + corner];
                    BoneWeight w = _weights[vertex];
                    Encapsulate(boundsOfBone, w.boneIndex0, w.weight0, vertex);
                    Encapsulate(boundsOfBone, w.boneIndex1, w.weight1, vertex);
                    Encapsulate(boundsOfBone, w.boneIndex2, w.weight2, vertex);
                    Encapsulate(boundsOfBone, w.boneIndex3, w.weight3, vertex);
                }
            }

            var influences = new List<Influence>(boundsOfBone.Count);
            foreach (var pair in boundsOfBone) influences.Add(new Influence { BoneIndex = pair.Key, Bounds = pair.Value });
            return influences.ToArray();
        }

        private void Encapsulate(Dictionary<int, Bounds> boundsOfBone, int bone, float weight, int vertex)
        {
            if (weight <= 0f || _bones[bone] == null) return;

            // バインドポーズの行列で、メッシュの頂点をボーン基準の位置に直す
            Vector3 local = _bindposes[bone].MultiplyPoint3x4(_bindVertices[vertex]);
            if (boundsOfBone.TryGetValue(bone, out Bounds bounds))
            {
                bounds.Encapsulate(local);
                boundsOfBone[bone] = bounds;
            }
            else
            {
                boundsOfBone[bone] = new Bounds(local, Vector3.zero);
            }
        }

        private static int DominantBone(BoneWeight weight)
        {
            int bone = weight.boneIndex0;
            float best = weight.weight0;
            if (weight.weight1 > best) { bone = weight.boneIndex1; best = weight.weight1; }
            if (weight.weight2 > best) { bone = weight.boneIndex2; best = weight.weight2; }
            if (weight.weight3 > best) { bone = weight.boneIndex3; }
            return bone;
        }

        /// <summary>
        /// 今の姿勢での全部位の範囲を求める。範囲は部位を主に動かすボーン（GetRegionBone）基準の箱。
        /// アニメーションの後（LateUpdate）に呼べば、その時点の姿勢になる。
        /// </summary>
        /// <param name="results">部位の数以上の長さの配列</param>
        public void CalculateRegionBounds(Bounds[] results)
        {
            if (_regions == null) return;

            RefreshPose();
            for (int r = 0; r < _regions.Length; r++) results[r] = RegionBounds(r);
        }

        /// <summary>
        /// 部位の範囲を、主に動かすボーン基準の箱で返す。
        /// 頂点の位置は「動かす各ボーンだけで動かした位置」を重みで混ぜたものなので、必ずそれらを包む箱の中に入る。
        /// そこで、各ボーンが動かす頂点の範囲（箱）の角を今の姿勢で動かし、全部を包む箱にする。
        /// 口のように2本のボーンが半分ずつ動かす所も、関節の曲げも、はみ出さない。
        /// </summary>
        private Bounds RegionBounds(int region)
        {
            BoneRegion r = _regions[region];
            Matrix4x4 worldToDominant = _worldToBone[r.BoneIndex];

            bool first = true;
            var result = new Bounds();
            foreach (Influence influence in r.Influences)
            {
                Matrix4x4 toDominant = worldToDominant * _boneToWorld[influence.BoneIndex];
                Vector3 center = influence.Bounds.center;
                Vector3 extents = influence.Bounds.extents;

                foreach (Vector3 corner in BoxCorners)
                {
                    Vector3 point = toDominant.MultiplyPoint3x4(center + Vector3.Scale(corner, extents));
                    if (first)
                    {
                        result = new Bounds(point, Vector3.zero);
                        first = false;
                    }
                    else
                    {
                        result.Encapsulate(point);
                    }
                }
            }
            return result;
        }

        /// <summary>
        /// 今の姿勢の体の表面に、レイがどこで当たるかを求める。
        /// </summary>
        /// <returns>maxDistance 以内で体の表側に当たったか</returns>
        public bool TryRaycast(Ray ray, float maxDistance, out SurfaceHit hit)
        {
            if (_regions == null)
            {
                hit = default;
                return false;
            }

            // 1フレームに1回だけ姿勢を読み直す。同じフレームの問い合わせは同じ姿勢で答える
            if (_poseFrame != Time.frameCount) RefreshPose();

            bool sameQuery = _cachedVersion == _poseVersion
                             && ray.origin == _cachedRay.origin
                             && ray.direction == _cachedRay.direction
                             && Mathf.Approximately(maxDistance, _cachedMaxDistance);
            if (!sameQuery)
            {
                _cachedFound = Raycast(ray, maxDistance, out _cachedHit);
                _cachedVersion = _poseVersion;
                _cachedRay = ray;
                _cachedMaxDistance = maxDistance;
            }

            hit = _cachedHit;
            return _cachedFound;
        }

        private void RefreshPose()
        {
            _poseFrame = Time.frameCount;
            _poseVersion++;

            for (int i = 0; i < _bones.Length; i++)
            {
                if (_bones[i] == null) continue;
                _boneToWorld[i] = _bones[i].localToWorldMatrix;
                _worldToBone[i] = _bones[i].worldToLocalMatrix;
                _skinMatrices[i] = _boneToWorld[i] * _bindposes[i];
            }
        }

        private bool Raycast(Ray ray, float maxDistance, out SurfaceHit hit)
        {
            hit = default;

            Vector3 origin = ray.origin;
            Vector3 direction = ray.direction;
            float nearest = maxDistance;
            int nearestStart = -1;
            float nearestU = 0f, nearestV = 0f;

            for (int region = 0; region < _regions.Length; region++)
            {
                if (!RayPassesRegion(ray, region)) continue;

                foreach (int start in _regions[region].TriangleStarts)
                {
                    Vector3 p0 = GetSkinnedVertex(_triangles[start]);
                    Vector3 p1 = GetSkinnedVertex(_triangles[start + 1]);
                    Vector3 p2 = GetSkinnedVertex(_triangles[start + 2]);

                    if (!IntersectFrontFace(origin, direction, p0, p1, p2, out float distance, out float u, out float v)) continue;
                    if (distance >= nearest) continue;

                    nearest = distance;
                    nearestStart = start;
                    nearestU = u;
                    nearestV = v;
                }
            }

            if (nearestStart < 0) return false;

            int i0 = _triangles[nearestStart];
            int i1 = _triangles[nearestStart + 1];
            int i2 = _triangles[nearestStart + 2];
            Vector3 a = _skinnedVertices[i0];
            Vector3 b = _skinnedVertices[i1];
            Vector3 c = _skinnedVertices[i2];

            hit = new SurfaceHit
            {
                Point = origin + direction * nearest,
                // Unity の三角形は表から見て時計回りなので、この外積が表向きになる
                Normal = Vector3.Cross(b - a, c - a).normalized,
                Uv = _uvs[i0] * (1f - nearestU - nearestV) + _uvs[i1] * nearestU + _uvs[i2] * nearestV,
                Distance = nearest,
            };
            return true;
        }

        /// <summary>レイが部位の今の範囲を通るか。範囲はボーン基準なので、レイの方をボーン基準に直して比べる</summary>
        private bool RayPassesRegion(Ray ray, int region)
        {
            Matrix4x4 toLocal = _worldToBone[_regions[region].BoneIndex];
            var localRay = new Ray(toLocal.MultiplyPoint3x4(ray.origin), toLocal.MultiplyVector(ray.direction));
            return RegionBounds(region).IntersectRay(localRay);
        }

        /// <summary>頂点の今の位置（ワールド）。描画と同じ線形ブレンドで求める</summary>
        private Vector3 GetSkinnedVertex(int vertex)
        {
            if (_skinnedVersion[vertex] == _poseVersion) return _skinnedVertices[vertex];

            BoneWeight w = _weights[vertex];
            Vector3 p = _bindVertices[vertex];
            Vector3 skinned = _skinMatrices[w.boneIndex0].MultiplyPoint3x4(p) * w.weight0;
            if (w.weight1 > 0f) skinned += _skinMatrices[w.boneIndex1].MultiplyPoint3x4(p) * w.weight1;
            if (w.weight2 > 0f) skinned += _skinMatrices[w.boneIndex2].MultiplyPoint3x4(p) * w.weight2;
            if (w.weight3 > 0f) skinned += _skinMatrices[w.boneIndex3].MultiplyPoint3x4(p) * w.weight3;

            _skinnedVertices[vertex] = skinned;
            _skinnedVersion[vertex] = _poseVersion;
            return skinned;
        }

        /// <summary>
        /// レイと三角形の交差（Möller–Trumbore）。表から当たった場合だけ当たりにする。
        /// MeshCollider へのレイキャストも裏面には当たらない（Queries Hit Backfaces がオフ）ので、それに合わせている。
        /// </summary>
        private static bool IntersectFrontFace(Vector3 origin, Vector3 direction, Vector3 p0, Vector3 p1, Vector3 p2,
            out float distance, out float u, out float v)
        {
            distance = u = v = 0f;

            Vector3 edge1 = p1 - p0;
            Vector3 edge2 = p2 - p0;
            Vector3 pvec = Vector3.Cross(direction, edge2);
            float det = Vector3.Dot(edge1, pvec);
            if (det <= ParallelEpsilon) return false;

            float invDet = 1f / det;
            Vector3 tvec = origin - p0;
            u = Vector3.Dot(tvec, pvec) * invDet;
            if (u < 0f || u > 1f) return false;

            Vector3 qvec = Vector3.Cross(tvec, edge1);
            v = Vector3.Dot(direction, qvec) * invDet;
            if (v < 0f || u + v > 1f) return false;

            distance = Vector3.Dot(edge2, qvec) * invDet;
            return distance > 0f;
        }
    }
}
