using System;
using UnityEngine;
using UnityEngine.AI;
using Random = UnityEngine.Random;

namespace CaringFailures
{
    /// <summary>
    /// 時間経過で溜まる埃を、お世話部屋の床にシミとして出す。
    ///
    /// 「誰かが汚した」結果ではなく、部屋そのものが勝手に汚れていくぶんだけを受け持つ。
    /// 食べこぼし・排泄は世話対象が（CaringTargetMessEmitter）、
    /// 破壊による破片は壊れたオブジェクト自身が（BreakableObject）出す。
    /// 発生源が自分の口や材質を知っているので、そちらに持たせた方が自然な物が出せる。
    ///
    /// 埃は必ず「モップで拭けるシミ」として出す。部屋の汚れ量へ数値だけを足すと、
    /// 目に見えず拭く対象も無い汚れが溜まり続け、シミを拭いても汚れ量がすぐ埋め戻されて
    /// 掃除が数値に表れなくなる。部屋の汚れ量は、見えている汚れの合計と一致させること。
    /// </summary>
    public class RoomDirtSpawner : MonoBehaviour
    {
        /// <summary>
        /// NavMesh の面は床から少し浮いているため、この高さだけ上から下へ撃って実際の床の面を探す。
        /// </summary>
        private const float FloorProbeStartHeight = 0.5f;

        /// <summary>床を探すレイの長さ。開始位置（NavMesh の面 + FloorProbeStartHeight）から床まで届けばよい</summary>
        private const float FloorProbeDistance = 1.5f;

        /// <summary>
        /// 1回の発生で床の位置を引き直す回数。
        /// モップで拭けない面（RoomDirtSurface の配下でない物）に当たったときに引き直す。
        /// </summary>
        private const int SpawnAttempts = 8;

        public static RoomDirtSpawner Instance { get; private set; }

        [Header("Dust Settings")]
        [Tooltip("埃のシミが出る間隔（秒）の最小値。シミが1つ出るたびに、最小値～最大値の間で次の間隔を決め直す")]
        [SerializeField, Min(0.1f)] private float _intervalMin = 7f;

        [Tooltip("埃のシミが出る間隔（秒）の最大値")]
        [SerializeField, Min(0.1f)] private float _intervalMax = 13f;

        [Header("空気清浄機が動いているとき")]
        [Tooltip("お世話部屋の中で空気清浄機が動いている間の、間隔（秒）の最小値。通常の最小値より長くすること")]
        [SerializeField, Min(0.1f)] private float _purifiedIntervalMin = 14f;

        [Tooltip("お世話部屋の中で空気清浄機が動いている間の、間隔（秒）の最大値。通常の最大値より長くすること")]
        [SerializeField, Min(0.1f)] private float _purifiedIntervalMax = 26f;

        [Header("種別")]
        [Tooltip("埃のシミの種別。未設定なら DirtSystem の Default Profile を使う")]
        [SerializeField] private DirtProfile _dustProfile;

        private DirtProfile _profile;

        /// <summary>
        /// 次のシミまでの進み具合（0～1）。秒数ではなく割合で持つのは、
        /// 途中で空気清浄機が入り切りされても、その瞬間から出る速さを切り替えるため。
        /// </summary>
        private float _progress;

        /// <summary>今回の間隔を最小値～最大値のどこに取るか（0～1）。シミが出るたびに引き直す</summary>
        private float _intervalRatio;

        /// <summary>お世話部屋の床の三角形の頂点（3つで1枚）。埃を出す位置の候補</summary>
        private Vector3[] _floorCorners;

        /// <summary>床の三角形の面積の累積。広い所ほど埃が出やすくなるよう、面積で重み付けして選ぶ</summary>
        private float[] _cumulativeAreas;

        private bool _hasReportedFloorMiss;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Start()
        {
            if (DirtSystem.Instance == null)
            {
                Debug.LogError("[RoomDirtSpawner] DirtSystem がシーンに無いため、埃を出せない。", this);
                enabled = false;
                return;
            }

            _profile = _dustProfile != null ? _dustProfile : DirtSystem.Instance.DefaultProfile;
            if (_profile == null)
            {
                Debug.LogError("[RoomDirtSpawner] 埃の DirtProfile が未設定のため、埃を出せない。" +
                               "Dust Profile か DirtSystem の Default Profile を設定すること。", this);
                enabled = false;
                return;
            }

            if (!BuildCareRoomFloor())
            {
                enabled = false;
                return;
            }

            _intervalRatio = Random.value;
        }

        private void OnValidate()
        {
            _intervalMax = Mathf.Max(_intervalMin, _intervalMax);
            _purifiedIntervalMax = Mathf.Max(_purifiedIntervalMin, _purifiedIntervalMax);
        }

        private void Update()
        {
            // 演出中・準備中は世話時間に含めないため、埃も溜めない
            if (!GameStateMachine.IsCaringPhaseActive) return;

            _progress += Time.deltaTime / CurrentInterval();
            if (_progress < 1f) return;

            _progress = 0f;
            _intervalRatio = Random.value;
            SpawnDust();
        }

        /// <summary>今の状況での、次のシミまでの間隔（秒）。お世話部屋の空気清浄機が動いていれば延びる</summary>
        private float CurrentInterval()
        {
            AirPurifierBehaviour purifier = AirPurifierBehaviour.Instance;
            bool isPurified = purifier != null && purifier.IsPurifyingCareRoom;

            return isPurified
                ? Mathf.Lerp(_purifiedIntervalMin, _purifiedIntervalMax, _intervalRatio)
                : Mathf.Lerp(_intervalMin, _intervalMax, _intervalRatio);
        }

        private void SpawnDust()
        {
            DirtSystem dirtSystem = DirtSystem.Instance;

            for (int i = 0; i < SpawnAttempts; i++)
            {
                Vector3 navPoint = PickRandomFloorPoint();
                if (!Physics.Raycast(navPoint + Vector3.up * FloorProbeStartHeight, Vector3.down, out RaycastHit hit,
                        FloorProbeDistance, dirtSystem.SurfaceLayers, QueryTriggerInteraction.Ignore))
                {
                    continue;
                }

                // モップで拭けない面に出すと、二度と消せない汚れになる
                if (hit.collider.GetComponentInParent<RoomDirtSurface>() == null) continue;

                dirtSystem.SpawnStain(hit.point, hit.normal, _profile);
                return;
            }

            if (_hasReportedFloorMiss) return;
            _hasReportedFloorMiss = true;
            Debug.LogError("[RoomDirtSpawner] お世話部屋の NavMesh の下に、モップで拭ける床が見つからなかったため埃を出せなかった。" +
                           "床が DirtSystem の Surface Layers に含まれているか、床が RoomDirtSurface の配下にあるかを確認すること。", this);
        }

        /// <summary>
        /// お世話部屋の NavMesh エリアの三角形を集める。
        /// 化け物が歩ける床＝部屋の床なので、配置の設定なしで部屋全体に埃を散らせる。
        /// </summary>
        /// <returns>床が1枚でも見つかったか</returns>
        private bool BuildCareRoomFloor()
        {
            int area = NavMesh.GetAreaFromName(CareRoomArea.AreaName);
            if (area < 0)
            {
                Debug.LogError($"[RoomDirtSpawner] NavMesh エリア \"{CareRoomArea.AreaName}\" が未定義のため、" +
                               "お世話部屋の床が分からず埃を出せない。", this);
                return false;
            }

            NavMeshTriangulation triangulation = NavMesh.CalculateTriangulation();
            int triangleCount = triangulation.indices.Length / 3;

            int careRoomCount = 0;
            for (int t = 0; t < triangleCount; t++)
            {
                if (triangulation.areas[t] == area) careRoomCount++;
            }

            if (careRoomCount == 0)
            {
                Debug.LogError($"[RoomDirtSpawner] NavMesh に \"{CareRoomArea.AreaName}\" エリアの床が無い（未ベイクの可能性）ため、" +
                               "埃を出せない。", this);
                return false;
            }

            _floorCorners = new Vector3[careRoomCount * 3];
            _cumulativeAreas = new float[careRoomCount];

            float totalArea = 0f;
            int index = 0;
            for (int t = 0; t < triangleCount; t++)
            {
                if (triangulation.areas[t] != area) continue;

                Vector3 a = triangulation.vertices[triangulation.indices[t * 3]];
                Vector3 b = triangulation.vertices[triangulation.indices[t * 3 + 1]];
                Vector3 c = triangulation.vertices[triangulation.indices[t * 3 + 2]];

                _floorCorners[index * 3] = a;
                _floorCorners[index * 3 + 1] = b;
                _floorCorners[index * 3 + 2] = c;

                totalArea += Vector3.Cross(b - a, c - a).magnitude * 0.5f;
                _cumulativeAreas[index] = totalArea;
                index++;
            }

            return true;
        }

        /// <summary>お世話部屋の床から、面積に対して均等な確率で1点を選ぶ。</summary>
        private Vector3 PickRandomFloorPoint()
        {
            float totalArea = _cumulativeAreas[_cumulativeAreas.Length - 1];
            int triangle = Array.BinarySearch(_cumulativeAreas, Random.value * totalArea);
            if (triangle < 0) triangle = ~triangle;
            triangle = Mathf.Min(triangle, _cumulativeAreas.Length - 1);

            Vector3 a = _floorCorners[triangle * 3];
            Vector3 b = _floorCorners[triangle * 3 + 1];
            Vector3 c = _floorCorners[triangle * 3 + 2];

            // 平行四辺形に一様に取り、三角形の外に出た半分を折り返して戻す
            float u = Random.value;
            float v = Random.value;
            if (u + v > 1f)
            {
                u = 1f - u;
                v = 1f - v;
            }
            return a + (b - a) * u + (c - a) * v;
        }
    }
}
