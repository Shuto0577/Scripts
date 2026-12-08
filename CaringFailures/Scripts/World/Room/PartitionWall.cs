using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using RipVertices.QuickDestruction;
using Unity.Cinemachine;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Assertions;
using UnityEngine.Rendering.Universal;
using Random = UnityEngine.Random;

namespace CaringFailures
{
    /// <summary>
    /// 部屋と部屋を隔てる壁。不満度Maxでプレイヤーを追う化け物だけが壊せる。
    /// これの箱に入っていない壁（ステージを構成する壁）は、どんなことがあっても壊れない。
    ///
    /// 【設定は箱1つ＋ベイク1回】
    /// 隔てる壁は扉・窓・壁板など十数個の部品（モジュール）でできていて、名前も同じものが並ぶ。
    /// シーンに置いたこのオブジェクトの NavMeshObstacle の箱を壁全体に被せ、Inspector のボタンで
    /// 箱の中の部品をまとめて選択し、Quick Destruction の Whole Building（建物全体）モードで1回だけベイクする。
    /// 部品ごとに破壊物を作らないので設定の手間が無く、破片の総数も Max Parts の1つ分で収まる。
    /// 窓ガラスだけは割れ方（Glass）が違うので、ガラスの部品だけを別に1回焼く（マテリアル名で自動的に分ける）。
    ///
    /// 【殴った所だけ壊れる】
    /// ・見た目：箱にかかる Quick Destruction の破壊物を、殴った地点を中心に Hole Radius の範囲だけ割る。
    /// 　追跡以外の理由（物がぶつかる等）で割れないよう、起動時に DestructibleBreakLock で封じておく。
    /// ・経路：箱を壁の長い方向に一定幅（Cell Width）の区画へ分け、区画ごとに NavMeshObstacle（Carve）を置く。
    /// 　穴の範囲の区画だけ外すので、そこだけ通れるようになる。
    /// ・自動ドア：羽はアニメーションで動くのでベイクに含めない（含めると開かない壁として焼かれる）。
    /// 　穴が扉にかかったらドアを止め、羽を物理で吹き飛ばす。
    /// ・ベイクに含まれていない静的な部品が穴にかかった場合は、消すだけになる（警告を出す）。
    /// </summary>
    [RequireComponent(typeof(NavMeshObstacle))]
    public class PartitionWall : MonoBehaviour

    {
        [Header("集める部品")]
        [Tooltip("壁の部品として集めるレイヤー。化け物・プレイヤー・道具は Rigidbody を持つため、レイヤーに関係なく集めない")]
        [SerializeField] private LayerMask _wallLayers = ~0;

        [Tooltip("箱の厚みに加えて、壁の面から前後どこまでにある部品を集めるか（m）。" +
                 "部品の中心は壁の面ちょうどにあるとは限らないため、箱を薄くしても集められるようにする")]
        [SerializeField] private float _depthTolerance = 0.6f;

        [Header("穴（一撃で貫通させる）")]
        [Tooltip("穴の幅の半分（m）。殴った所から壁に沿って左右この距離までを一撃で抜く。" +
                 "NavMesh は残った区画の NavMeshObstacle から Agent の半径（1.25m）だけ削られるため、半幅が 1.25 を十分超えないと NavMesh が穴を通らない")]
        [SerializeField] private float _holeRadius = 1.5f;

        [Tooltip("穴の高さ（箱の下端から, m）。床からこの高さまでを一撃で抜く。化け物の背丈より高くする")]
        [SerializeField] private float _holeHeight = 2.6f;

        [Tooltip("抜けた破片が殴られた向きへ吹き飛ぶ速さ（m/s）。インパクトの強さ")]
        [SerializeField] private float _punchSpeed = 9f;

        [Tooltip("破片の飛ぶ向きのばらつき（0＝殴った向きへ一直線、1＝かなり散る）")]
        [SerializeField, Range(0f, 1f)] private float _punchSpread = 0.35f;

        [Tooltip("割れる瞬間の破壊エネルギー（Quick Destruction へ渡す値。破片の初速の元）")]
        [SerializeField] private float _breakEnergy = 40f;

        [Tooltip("割れた破片を、続けて殴られた所でさらに細かく割るか（Quick Destruction の Runtime Fragment Splitting）。" +
                 "穴は縦に並べた点で何度も割るため、オンだと2回目以降がすべて実行時の切り分けになり、割れた瞬間に大きくカクつく。" +
                 "オフでも穴にかかる破片は外れて飛ぶ（細かくならないだけ）")]
        [SerializeField] private bool _splitFragmentsOnHit = false;

        [Tooltip("経路を塞ぐ区画の幅（m）。小さいほど穴の大きさが正確になるが、NavMeshObstacle の数が増える")]
        [SerializeField] private float _cellWidth = 1f;

        [Header("ベイク")]
        [Tooltip("マテリアル名にこの文字を含む部品をガラスとして扱い、壁とは別に（Glass の割り方で）焼けるようにする")]
        [SerializeField] private string _glassMaterialKeyword = "Glass";

        [Header("自動ドアの羽")]
        [Tooltip("穴が扉にかかったとき、羽が殴られた向きへ飛ぶ速さ（m/s）")]
        [SerializeField] private float _doorWingLaunchSpeed = 6f;

        [Tooltip("吹き飛んだ羽の重さ（kg）")]
        [SerializeField] private float _doorWingMass = 30f;

        [Header("音")]
        [Tooltip("穴が開いたときの壁が壊れる音")]
        [SerializeField] private SoundCue _breakSound;

        [Header("カメラの揺れ")]
        [Tooltip("穴が開いたときにカメラを揺らす Impulse Source。殴った地点から発生させる。" +
                 "強さは Default Velocity、揺れ方・距離による減衰は Impulse Definition で調整する。" +
                 "プレイヤーの CinemachineCamera に CinemachineImpulseListener が付いていないと揺れない")]
        [SerializeField] private CinemachineImpulseSource _breakImpulse;

        /// <summary>壁の部品1つと、壁に沿った方向に占める範囲</summary>
        private struct Part<T> where T : Component

        {
            public T Component;
            public float Min;
            public float Max;
        }

        private static readonly List<PartitionWall> ActiveWalls = new List<PartitionWall>();

        // 壁を割ったフレームの重さをビルドの Profiler で見分けるための目印（Quick Destruction 側は "QD." で始まる）
        private static readonly ProfilerMarker BreakAtMarker = new ProfilerMarker("CF.Wall.BreakAt");
        private static readonly ProfilerMarker PunchThroughMarker = new ProfilerMarker("CF.Wall.PunchThrough");
        private static readonly ProfilerMarker LaunchFragmentsMarker = new ProfilerMarker("CF.Wall.LaunchFragments");

        private NavMeshObstacle _volume;
        private Bounds _box;
        private bool _alongX;

        private NavMeshObstacle[] _cells;
        private bool[] _cellOpen;

        private readonly List<Part<DestructibleRoot>> _destructibles = new List<Part<DestructibleRoot>>();
        private readonly List<Part<Renderer>> _looseRenderers = new List<Part<Renderer>>();
        private readonly List<Part<Collider>> _looseColliders = new List<Part<Collider>>();
        private readonly List<Part<DecalProjector>> _decals = new List<Part<DecalProjector>>();
        private readonly List<Part<CareRoomDoor>> _doors = new List<Part<CareRoomDoor>>();
        private readonly List<DestructionProfile> _runtimeProfiles = new List<DestructionProfile>();
        private readonly List<(DestructibleRoot Root, Action<int> Handler)> _fragmentActivationHandlers =
            new List<(DestructibleRoot, Action<int>)>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState() => ActiveWalls.Clear();

        private void Awake()
        {
            Assert.IsNotNull(_breakImpulse, $"[PartitionWall] {name}：Break Impulse が未設定。壊れてもカメラが揺れない。");

            _volume = GetComponent<NavMeshObstacle>();
            RefreshBox();

            // 箱そのものは範囲の指定にだけ使い、経路は区画ごとの NavMeshObstacle で塞ぐ
            _volume.enabled = false;
            CreateCells();
        }

        /// <summary>シーンの全オブジェクトが揃ってから集める（Awake 同士の順番に左右されないように）</summary>
        private void Start()
        {
            CollectParts();
        }

        private void OnEnable() => ActiveWalls.Add(this);

        private void OnDisable() => ActiveWalls.Remove(this);

        private void OnDestroy()
        {
            foreach (DestructionProfile profile in _runtimeProfiles) Destroy(profile);
            foreach (var (root, handler) in _fragmentActivationHandlers)
            {
                if (root != null) root.FragmentActivated -= handler;
            }
        }

        private static void MakeFragmentRubble(DestructibleRoot root, int index)
        {
            // Quick Destruction は Rigidbody を用意できた破片にだけこのイベントを出す
            NonBlockingRubble.Apply(root.Fragments[index].Body);
        }

        private void RefreshBox()
        {
            if (_volume == null) _volume = GetComponent<NavMeshObstacle>();
            _box = new Bounds(_volume.center, _volume.size);
            _alongX = _box.size.x >= _box.size.z;
        }

        // ---------------- エディタ：ベイクする部品を選ぶ ----------------

        /// <summary>
        /// Quick Destruction でベイクする壁の部品（メッシュを持つ静的なオブジェクト）を集める。
        /// 自動ドアの羽（アニメーションで動く）と、動く物（Rigidbody）と、ベイク済みの破壊物は含めない。
        /// ガラスは割れ方（Glass）が違うので、壁とは分けて集める。PartitionWallEditor のボタンから呼ばれる。
        /// </summary>
        /// <param name="glass">true ならガラスの部品だけ、false ならガラス以外の部品だけを集める</param>
        public List<GameObject> CollectBakeTargets(bool glass)
        {
            RefreshBox();

            HashSet<Transform> doorWings = CollectDoorWings();

            var targets = new List<GameObject>();
            foreach (MeshFilter filter in FindObjectsByType<MeshFilter>(FindObjectsInactive.Exclude))
            {
                var meshRenderer = filter.GetComponent<MeshRenderer>();
                if (filter.sharedMesh == null || meshRenderer == null || !meshRenderer.enabled) continue;
                if (IsUnderAny(filter.transform, doorWings)) continue;
                if (filter.GetComponentInParent<DestructibleRoot>() != null) continue;
                if (!IsWallPart(filter.gameObject, meshRenderer.bounds.center)) continue;
                if (IsGlass(meshRenderer) != glass) continue;

                targets.Add(filter.gameObject);
            }

            return targets;
        }

        private bool IsGlass(Renderer meshRenderer)
        {
            if (string.IsNullOrEmpty(_glassMaterialKeyword)) return false;

            foreach (Material material in meshRenderer.sharedMaterials)
            {
                if (material != null && material.name.IndexOf(_glassMaterialKeyword, StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
            }
            return false;
        }

        // ---------------- 準備 ----------------

        private void CreateCells()
        {
            float length = Along(_box.size);
            int count = Mathf.Max(1, Mathf.CeilToInt(length / Mathf.Max(0.1f, _cellWidth)));
            float width = length / count;

            _cells = new NavMeshObstacle[count];
            _cellOpen = new bool[count];

            for (int i = 0; i < count; i++)
            {
                var cellObject = new GameObject($"Cell_{i}");
                cellObject.transform.SetParent(transform, false);

                var cell = cellObject.AddComponent<NavMeshObstacle>();
                cell.shape = NavMeshObstacleShape.Box;
                cell.carving = true;

                float centerAlong = Along(_box.min) + width * (i + 0.5f);

                Vector3 center = _box.center;

                Vector3 size = _box.size;
                if (_alongX) { center.x = centerAlong; size.x = width; }
                else { center.z = centerAlong; size.z = width; }

                cell.center = center;
                cell.size = size;
                _cells[i] = cell;
            }
        }

        private void CollectParts()
        {

            HashSet<Transform> doorWings = CollectDoorWings();

            foreach (DestructibleRoot root in FindObjectsByType<DestructibleRoot>(FindObjectsInactive.Exclude))
            {
                // 壊れる道具（遊び道具・世話道具）は自分の耐久値で壊れるので対象外。
                // Rigidbody の有無では判断しない：焼いた壁もルートに壊れる前の本体用の Rigidbody を持っている
                if (root.GetComponentInParent<BreakableObject>() != null) continue;
                if (!TryGetRendererBounds(root.gameObject, out Bounds bounds) || !Overlaps(bounds)) continue;

                _destructibles.Add(MakePart(root, bounds));
                DestructionProfile profile = DestructibleBreakLock.Apply(root, name);
                if (profile != null)
                {
                    _runtimeProfiles.Add(profile);

                    // 同時に動かす破片の上限で後回しにされると、穴の所に破片が残ったまま通れる扱いになる。
                    // 一撃で抜くため、この壁では上限を使わない
                    profile.EnforceActiveBodyBudget = false;
                    profile.RuntimeFragmentSplitting = _splitFragmentsOnHit;

                    // 割る音は壁の Break Sound で1回だけ鳴らす。Quick Destruction も BreakNow のたびに音を出すため、
                    // 「部品の数 × 縦の点の数」だけ重なってうるさくなる。エフェクトは割った点ごとに出したい
                    // （広く割れたのに煙が1か所だとしょぼい）ので、止めるのは音だけ
                    profile.UseDefaultHitSound = false;
                    profile.HitSound = null;
                    profile.HitSoundVariants.Clear();
                }

                // プロファイルの「初回破壊で全破片を動かす」がオンだと、1回殴っただけで壁全体が崩れる。
                // 殴った所だけを崩すため、設定に関係なくこの破壊物では当たった範囲だけを動かす
                root.FirstBreakActivation = FirstBreakActivationOverride.Local;

                // 割った瞬間に破片の当たり判定やエフェクトを用意するとカクつくため、読み込み時に済ませておく。
                // エフェクトは割った点ごと（縦の点の数だけ）同時に出るので、その数を置き場に作る
                DestructibleColliderPrebaker.Prebake(root, this);
                if (root.TryGetComponent(out DestructionBreakEffects effects)) effects.Prewarm(GetHoleHeights(out _, out _));

                Action<int> onActivated = index => MakeFragmentRubble(root, index);
                root.FragmentActivated += onActivated;
                _fragmentActivationHandlers.Add((root, onActivated));
            }

            foreach (Renderer partRenderer in FindObjectsByType<Renderer>(FindObjectsInactive.Exclude))
            {
                if (IsUnderAny(partRenderer.transform, doorWings)) continue;
                if (partRenderer.GetComponentInParent<DestructibleRoot>() != null) continue;
                if (IsWallPart(partRenderer.gameObject, partRenderer.bounds.center))
                    _looseRenderers.Add(MakePart(partRenderer, partRenderer.bounds));
            }

            foreach (Collider partCollider in FindObjectsByType<Collider>(FindObjectsInactive.Exclude))
            {
                if (partCollider.attachedRigidbody != null || partCollider.isTrigger) continue;
                if (IsUnderAny(partCollider.transform, doorWings)) continue;
                if (partCollider.GetComponentInParent<DestructibleRoot>() != null) continue;
                if (IsWallPart(partCollider.gameObject, partCollider.bounds.center))
                    _looseColliders.Add(MakePart(partCollider, partCollider.bounds));
            }

            foreach (DecalProjector decal in FindObjectsByType<DecalProjector>(FindObjectsInactive.Exclude))
            {
                if (IsInside(decal.transform.position)) _decals.Add(MakePart(decal, decal.transform.position));
            }

            foreach (CareRoomDoor door in FindObjectsByType<CareRoomDoor>(FindObjectsInactive.Exclude))
            {
                if (!IsInside(door.transform.position)) continue;

                var trigger = door.GetComponent<Collider>();
                _doors.Add(trigger != null ? MakePart(door, trigger.bounds) : MakePart(door, door.transform.position));
            }

            if (_destructibles.Count == 0)
            {

                Debug.LogWarning($"[PartitionWall] {name} の箱にかかる Quick Destruction の破壊物が無い。" +
                                 "穴が開いても割れず、部品が消えるだけになる。Inspector の「ベイクする部品を選択」から" +
                                 "Whole Building でベイクすること。", this);
            }


            Debug.Log($"[PartitionWall] {name}：破壊物{_destructibles.Count}・ベイクしていない部品{_looseRenderers.Count}・" +
                      $"自動ドア{_doors.Count}・経路の区画{_cells.Length} を用意した。", this);
        }

        /// <summary>箱の中にある自動ドアの羽。アニメーションで動くので、ベイクにも静的な部品の扱いにも含めない</summary>
        private HashSet<Transform> CollectDoorWings()
        {
            var wings = new HashSet<Transform>();
            foreach (CareRoomDoor door in FindObjectsByType<CareRoomDoor>(FindObjectsInactive.Exclude))
            {
                if (door.Wing != null && IsInside(door.transform.position)) wings.Add(door.Wing.transform);
            }
            return wings;
        }

        /// <summary>
        /// 壁の部品か。箱の中にあり、決めたレイヤーで、動く物（Rigidbody を持つ化け物・プレイヤー・道具）ではないこと。
        /// このオブジェクト自身は除く。
        /// </summary>
        private bool IsWallPart(GameObject part, Vector3 center)
        {
            if ((_wallLayers.value & (1 << part.layer)) == 0) return false;
            if (part.transform.IsChildOf(transform)) return false;
            if (part.GetComponentInParent<Rigidbody>() != null) return false;
            return IsInside(center);
        }

        private static bool IsUnderAny(Transform target, HashSet<Transform> roots)
        {
            for (Transform t = target; t != null; t = t.parent)
            {
                if (roots.Contains(t)) return true;
            }
            return false;
        }

        private static bool TryGetRendererBounds(GameObject root, out Bounds bounds)
        {
            bounds = default;
            bool found = false;
            foreach (Renderer r in root.GetComponentsInChildren<Renderer>())
            {
                if (!found) { bounds = r.bounds; found = true; }
                else bounds.Encapsulate(r.bounds);
            }
            return found;
        }

        private Part<T> MakePart<T>(T component, Bounds worldBounds) where T : Component

        {
            GetAlongRange(worldBounds, out float min, out float max);
            return new Part<T> { Component = component, Min = min, Max = max };
        }

        private Part<T> MakePart<T>(T component, Vector3 worldPoint) where T : Component

        {
            float along = Along(transform.InverseTransformPoint(worldPoint));
            return new Part<T> { Component = component, Min = along, Max = along };
        }

        /// <summary>ワールドの箱の8隅を壁の向きへ直し、壁に沿った方向の範囲を取る</summary>
        private void GetAlongRange(Bounds worldBounds, out float min, out float max)
        {
            min = float.MaxValue;
            max = float.MinValue;

            Vector3 c = worldBounds.center;

            Vector3 e = worldBounds.extents;

            for (int i = 0; i < 8; i++)
            {

                Vector3 corner = c + new Vector3((i & 1) == 0 ? -e.x : e.x, (i & 2) == 0 ? -e.y : e.y, (i & 4) == 0 ? -e.z : e.z);
                float along = Along(transform.InverseTransformPoint(corner));
                min = Mathf.Min(min, along);
                max = Mathf.Max(max, along);
            }
        }

        /// <summary>ワールドの箱（破壊物の見た目の範囲）が、部品を集める範囲に重なるか</summary>
        private bool Overlaps(Bounds worldBounds)
        {
            GetAlongRange(worldBounds, out float min, out float max);
            if (max < Along(_box.min) || min > Along(_box.max)) return false;

            Vector3 local = transform.InverseTransformPoint(worldBounds.center);
            return Mathf.Abs(Depth(local)) <= HalfDepth + worldBounds.extents.magnitude;
        }

        // ---------------- 座標の扱い ----------------

        /// <summary>壁に沿った方向の成分（箱の長い方の軸）</summary>
        private float Along(Vector3 local) => _alongX ? local.x : local.z;

        /// <summary>壁の厚み方向の、箱の中心からのずれ</summary>
        private float Depth(Vector3 local) => _alongX ? local.z - _box.center.z : local.x - _box.center.x;

        private float HalfDepth => (_alongX ? _box.extents.z : _box.extents.x) + _depthTolerance;

        /// <summary>
        /// 壁の部品の範囲か。壁に沿った方向と高さは箱の範囲、厚み方向は箱の厚み＋Depth Tolerance まで。
        /// </summary>
        private bool IsInside(Vector3 worldPoint)
        {

            Vector3 local = transform.InverseTransformPoint(worldPoint);
            if (local.y < _box.min.y || local.y > _box.max.y) return false;
            if (Along(local) < Along(_box.min) || Along(local) > Along(_box.max)) return false;
            return Mathf.Abs(Depth(local)) <= HalfDepth;
        }

        private int CellIndexAt(float along)
        {
            float t = Mathf.InverseLerp(Along(_box.min), Along(_box.max), along);
            return Mathf.Clamp(Mathf.FloorToInt(t * _cells.Length), 0, _cells.Length - 1);
        }

        /// <summary>壁の厚み方向（壁を通り抜ける向き）。ワールド空間の単位ベクトル</summary>
        private Vector3 DepthDirection => transform.TransformDirection(_alongX ? Vector3.forward : Vector3.right).normalized;

        // ---------------- 追跡側から使う ----------------

        /// <summary>
        /// 殴りに行く位置と、殴る壁上の点。壁のうちプレイヤーに一番近い位置（両端は穴の幅ぶん内側）を、
        /// 化け物のいる側から殴る。
        /// </summary>
        public void GetBreakPoints(Vector3 from, Vector3 toward, float standDistance, out Vector3 standPoint, out Vector3 hitPoint)
        {
            float along = Along(transform.InverseTransformPoint(toward));
            float lower = Along(_box.min) + _holeRadius;
            float upper = Along(_box.max) - _holeRadius;
            along = lower <= upper ? Mathf.Clamp(along, lower, upper) : (Along(_box.min) + Along(_box.max)) * 0.5f;

            hitPoint = HolePoint(along, Mathf.Min(_holeHeight * 0.5f, _box.size.y * 0.5f));
            standPoint = hitPoint + DepthDirection * (SideOf(from) * standDistance);
            standPoint.y = from.y;
        }

        /// <summary>指定位置が壁のどちら側にあるか（+1 / -1）</summary>
        public float SideOf(Vector3 worldPoint)
        {

            Vector3 offset = worldPoint - transform.TransformPoint(_box.center);
            return Vector3.Dot(offset, DepthDirection) >= 0f ? 1f : -1f;
        }

        private bool TryGetCrossing(Vector3 from, Vector3 to, out Vector3 localEntry)
        {
            localEntry = Vector3.zero;

            Vector3 localFrom = transform.InverseTransformPoint(from);

            Vector3 direction = transform.InverseTransformPoint(to) - localFrom;
            float distance = direction.magnitude;
            if (distance < 0.0001f) return false;

            direction /= distance;
            if (!_box.IntersectRay(new Ray(localFrom, direction), out float hitDistance) || hitDistance > distance) return false;

            localEntry = localFrom + direction * hitDistance;
            return true;
        }

        /// <summary>2点を結ぶ線をこの壁が遮っているか。線が穴を通る場合は遮っていない。</summary>
        public bool Blocks(Vector3 from, Vector3 to)
            => TryGetCrossing(from, to, out Vector3 entry) && !_cellOpen[CellIndexAt(Along(entry))];

        /// <summary>2点の間を遮っている隔てる壁があるか。</summary>
        public static bool AnyBlocks(Vector3 from, Vector3 to)
        {
            foreach (PartitionWall wall in ActiveWalls)
            {
                if (wall.Blocks(from, to)) return true;
            }
            return false;
        }

        /// <summary>
        /// 2点を隔てている（壁の面の反対側どうしにある）隔てる壁を返す。無ければ null。
        /// 線が壁を横切るかではなく面のどちら側かで見るので、プレイヤーが角の向こうにいても見つけられる。
        /// 壁の長さの範囲から大きく外れた位置どうしは隔てていないものとする。
        /// </summary>
        public static PartitionWall FindSeparating(Vector3 a, Vector3 b)
        {
            foreach (PartitionWall wall in ActiveWalls)
            {
                if (wall.SideOf(a) == wall.SideOf(b)) continue;
                if (!wall.IsAlongsideWall(a) && !wall.IsAlongsideWall(b)) continue;
                return wall;
            }
            return null;
        }

        /// <summary>壁の長さの範囲（前後の余裕込み）に入っているか</summary>
        private bool IsAlongsideWall(Vector3 worldPoint)
        {
            float along = Along(transform.InverseTransformPoint(worldPoint));
            return along >= Along(_box.min) - _holeRadius && along <= Along(_box.max) + _holeRadius;
        }

        // ---------------- 壊す ----------------

        /// <summary>
        /// 殴った所を一撃で貫通させ、床から Hole Height までの穴を開けて通れるようにする。
        ///
        /// Whole Building で焼いた破壊物は、割るときに向きを渡すと「当たった点に一番近い構造グループ
        /// （部品のまとまり）」1つ分しか崩さない。それではガラスだけ割れて壁が残るので、向きは渡さず、
        /// 穴の高さに沿って縦に並べた点で割り、すべてのグループ（壁の表裏・ガラス）をまとめて抜く。
        /// 抜けた破片は、割った直後に殴った向きへ吹き飛ばす（インパクトを出すため）。
        /// </summary>
        /// <param name="hitPoint">殴った壁上の点（高さは使わず、壁に沿った位置だけを使う）</param>
        /// <param name="hitDirection">殴った向き。破片と扉の羽はこの向きへ飛ぶ</param>
        /// <returns>新しく穴が開いたか（すでに開いていた所や、割れる物が無い所なら false）</returns>
        public bool BreakAt(Vector3 hitPoint, Vector3 hitDirection)
        {
            using var breakAtScope = BreakAtMarker.Auto();

            float center = Along(transform.InverseTransformPoint(hitPoint));
            float min = center - _holeRadius;
            float max = center + _holeRadius;

            // 割れる物が何も無い所は開けない。開けると、壁はそのままなのに化け物だけがすり抜けてしまう
            if (!HasBreakablePartIn(min, max))
            {

                Debug.LogError($"[PartitionWall] {name}：殴った所に割れる部品が無いため、穴を開けない。" +
                               "Quick Destruction でベイクした破壊物が箱にかかっているか確認すること。", this);
                return false;
            }

            if (!OpenCells(min, max)) return false;

            using (PunchThroughMarker.Auto()) PunchThrough(center, hitDirection);
            WorldSoundPlayer.Play(_breakSound, hitPoint, this);
            _breakImpulse.GenerateImpulseAtPositionWithVelocity(hitPoint, _breakImpulse.DefaultVelocity);

            foreach (var part in _doors) if (InRange(part, min, max)) BlowOffDoor(part.Component, hitDirection);
            foreach (var part in _decals) if (InRange(part, min, max)) part.Component.enabled = false;

            int hiddenLooseParts = 0;
            foreach (var part in _looseRenderers)
            {
                if (!InRange(part, min, max) || !part.Component.enabled) continue;
                part.Component.enabled = false;
                hiddenLooseParts++;
            }
            foreach (var part in _looseColliders) if (InRange(part, min, max)) part.Component.enabled = false;

            if (hiddenLooseParts > 0)
            {

                Debug.LogWarning($"[PartitionWall] {name}：Quick Destruction でベイクしていない部品が {hiddenLooseParts} 個" +
                                 "穴にかかったため、消すだけにした。", this);
            }


            Debug.Log($"[PartitionWall] {name} に穴が開いた。", this);
            return true;
        }

        /// <summary>穴の範囲にかかる破壊物を、穴の高さに沿って縦に並べた点でまとめて割り、破片を吹き飛ばす。</summary>
        private void PunchThrough(float centerAlong, Vector3 hitDirection)
        {
            hitDirection.y = 0f;
            hitDirection = hitDirection.sqrMagnitude > 0.0001f ? hitDirection.normalized : DepthDirection;

            float min = centerAlong - _holeRadius;
            float max = centerAlong + _holeRadius;

            int count = GetHoleHeights(out float bottom, out float top);

            var punched = new List<DestructibleRoot>();
            foreach (var part in _destructibles)
            {
                if (!InRange(part, min, max)) continue;
                punched.Add(part.Component);

                for (int i = 0; i < count; i++)
                {
                    float height = count == 1 ? bottom : Mathf.Lerp(bottom, top, i / (float)(count - 1));

                    Vector3 point = HolePoint(centerAlong, height);

                    // 向きは渡さない（渡すと構造グループ1つ分しか崩れない）。飛ばす向きは下で与える
                    part.Component.BreakNow(new BreakContext(point, -hitDirection, _holeRadius, _breakEnergy));
                }
            }

            if (punched.Count > 0)
                LaunchPunchedFragmentsAsync(punched, centerAlong, hitDirection, destroyCancellationToken).Forget();
        }

        /// <summary>
        /// 穴を割る点を縦に何個並べるかと、一番下・一番上の高さ（箱の下端から）。
        /// 球の範囲で割るので、隙間ができないよう半径より狭い間隔で並べる。
        /// </summary>
        private int GetHoleHeights(out float bottom, out float top)
        {
            bottom = _holeRadius * 0.5f;
            top = Mathf.Max(bottom, _holeHeight - _holeRadius * 0.5f);
            return Mathf.Max(1, Mathf.CeilToInt((top - bottom) / (_holeRadius * 0.8f)) + 1);
        }

        /// <summary>壁の面（箱の厚みの真ん中）上の、指定した位置・高さの点</summary>
        private Vector3 HolePoint(float along, float heightFromBottom)
        {

            Vector3 local = _box.center;
            if (_alongX) local.x = along; else local.z = along;
            local.y = _box.min.y + heightFromBottom;
            return transform.TransformPoint(local);
        }

        /// <summary>
        /// 抜けた破片を殴った向きへ吹き飛ばす。
        /// Quick Destruction は割った破片を数フレームに分けて動かし始めることがあるため、少しの間見張って、
        /// 動き出した破片から順に一度ずつ飛ばす。
        /// </summary>
        private async UniTaskVoid LaunchPunchedFragmentsAsync(List<DestructibleRoot> roots, float centerAlong, Vector3 hitDirection, CancellationToken ct)
        {
            var launched = new HashSet<Rigidbody>();
            float elapsed = 0f;

            while (elapsed < FragmentLaunchWatchSeconds)
            {
                // 1回目は割った同じフレームに走るため、そのフレームの重さの内訳として測る
                using (LaunchFragmentsMarker.Auto())
                {
                    foreach (DestructibleRoot root in roots)
                    {
                        if (root == null || root.Fragments == null) continue;

                        foreach (FragmentRecord fragment in root.Fragments)
                        {
                            Rigidbody body = fragment?.Body;
                            if (body == null || body.isKinematic || !fragment.Activated) continue;
                            if (!IsInPunchedArea(body.worldCenterOfMass, centerAlong) || !launched.Add(body)) continue;

                            Vector3 direction = (hitDirection + Random.insideUnitSphere * _punchSpread + Vector3.up * 0.15f).normalized;
                            body.linearVelocity = direction * (_punchSpeed * Random.Range(0.7f, 1.1f));
                            body.angularVelocity = Random.insideUnitSphere * 8f;
                        }
                    }
                }

                await UniTask.WaitForFixedUpdate(ct);
                elapsed += Time.fixedDeltaTime;
            }
        }

        /// <summary>破片が動き出すのを見張る時間（秒）</summary>
        private const float FragmentLaunchWatchSeconds = 0.3f;

        private bool IsInPunchedArea(Vector3 worldPoint, float centerAlong)
        {

            Vector3 local = transform.InverseTransformPoint(worldPoint);
            float margin = _holeRadius * 0.3f;
            return Mathf.Abs(Along(local) - centerAlong) <= _holeRadius + margin
                   && local.y <= _box.min.y + _holeHeight + margin;
        }

        private bool HasBreakablePartIn(float min, float max)
        {
            foreach (var part in _destructibles) if (InRange(part, min, max)) return true;
            foreach (var part in _looseRenderers) if (InRange(part, min, max) && part.Component.enabled) return true;
            return false;
        }

        /// <summary>範囲にかかる区画の経路を開ける。新しく開いた区画があれば true</summary>
        private bool OpenCells(float min, float max)
        {
            bool opened = false;
            for (int i = CellIndexAt(min); i <= CellIndexAt(max); i++)
            {
                if (_cellOpen[i]) continue;

                _cellOpen[i] = true;
                _cells[i].enabled = false;
                opened = true;
            }
            return opened;
        }

        private static bool InRange<T>(Part<T> part, float min, float max) where T : Component => part.Component != null && part.Max >= min && part.Min <= max;

        /// <summary>
        /// 自動ドアを止め、羽を物理で吹き飛ばす。
        /// 羽を残したままトリガーが生きていると、開閉の音だけ鳴り続けるため、ドアごと止める。
        /// </summary>
        private void BlowOffDoor(CareRoomDoor door, Vector3 hitDirection)
        {
            foreach (var doorCollider in door.GetComponents<Collider>()) doorCollider.enabled = false;
            door.enabled = false;

            Animation wing = door.Wing;
            if (wing == null || wing.GetComponent<Rigidbody>() != null) return;

            wing.Stop();
            wing.enabled = false;
            wing.transform.SetParent(null, true);

            if (wing.GetComponentInChildren<Collider>() == null && TryGetRendererBounds(wing.gameObject, out Bounds bounds))
            {
                var box = wing.gameObject.AddComponent<BoxCollider>();
                box.center = wing.transform.InverseTransformPoint(bounds.center);
                box.size = wing.transform.InverseTransformVector(bounds.size);
                box.size = new Vector3(Mathf.Abs(box.size.x), Mathf.Abs(box.size.y), Mathf.Abs(box.size.z));
            }

            var body = wing.gameObject.AddComponent<Rigidbody>();
            body.mass = _doorWingMass;
            NonBlockingRubble.Apply(body);
            body.AddForce((hitDirection + Vector3.up * 0.3f).normalized * _doorWingLaunchSpeed, ForceMode.VelocityChange);
            body.AddTorque(Random.insideUnitSphere * 2f, ForceMode.VelocityChange);
        }

        // ---------------- 表示 ----------------

        private void OnDrawGizmos()
        {
            var volume = GetComponent<NavMeshObstacle>();
            if (volume == null) return;

            Gizmos.color = new Color(1f, 0.3f, 0.2f, 0.8f);

            Gizmos.matrix = transform.localToWorldMatrix;

            Gizmos.DrawWireCube(volume.center, volume.size);

            Gizmos.matrix = Matrix4x4.identity;
        }

        /// <summary>選択中は、部品を集める範囲（厚みの余裕込み）を黄色で表示する</summary>
        private void OnDrawGizmosSelected()
        {
            var volume = GetComponent<NavMeshObstacle>();
            if (volume == null) return;

            Vector3 size = volume.size;
            if (size.x >= size.z) size.z += _depthTolerance * 2f;
            else size.x += _depthTolerance * 2f;

            Gizmos.color = new Color(1f, 0.9f, 0.2f, 0.6f);

            Gizmos.matrix = transform.localToWorldMatrix;

            Gizmos.DrawWireCube(volume.center, size);

            Gizmos.matrix = Matrix4x4.identity;
        }

        private void OnValidate()
        {
            _depthTolerance = Mathf.Max(0f, _depthTolerance);
            _holeRadius = Mathf.Max(0.4f, _holeRadius);
            _holeHeight = Mathf.Max(_holeRadius, _holeHeight);
            _punchSpeed = Mathf.Max(0f, _punchSpeed);
            _cellWidth = Mathf.Max(0.25f, _cellWidth);
            _doorWingLaunchSpeed = Mathf.Max(0f, _doorWingLaunchSpeed);
            _doorWingMass = Mathf.Max(0.1f, _doorWingMass);
        }
    }
}
