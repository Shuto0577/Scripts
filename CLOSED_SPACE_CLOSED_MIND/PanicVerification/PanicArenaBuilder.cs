using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Assertions;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 焦り度の検証用ステージに、家具・柱・薄い壁を毎回違う配置で置く。
    /// 同じステージで遊び慣れて焦らなくなるのを避けるため、シーンを読み込むたびに位置と向きを乱数で決める。
    /// 床・外周の壁（柵）・ライトはシーンに固定で置き、ここでは置かない。
    ///
    /// 流れ: 家具の大きさを測る → 配置を決める（<see cref="ArenaLayoutGenerator"/>）
    /// → 行けない場所がないか確かめる（<see cref="ArenaReachability"/>。あればシードを変えて作り直す）
    /// → 置く → 必要なら NavMesh を作り直す → 使ったシードを焦り度ログに残す。
    /// 敵の Awake より先に置き終えるため、実行順を早くしている（戦闘ステージの PlaytestBattleStage より前）。
    /// </summary>
    [DefaultExecutionOrder(-2000)]
    public sealed class PanicArenaBuilder : MonoBehaviour
    {
        private const string SeedNoteKey = "検証用ステージ";
        private const string ObstacleLayerName = "Obstacle";

        // 行けない場所があった時に、シードを変えて作り直す回数
        private const int MaxLayoutTries = 10;

        // 行けるかを調べる格子の細かさ（m）。通り道の最小幅（すき間 − 体の直径）より十分細かくする
        private const float ReachCellSize = 0.4f;

        // 家具の大きさを測る時に一瞬だけ置く場所（画面に映らない遠く）
        private static readonly Vector3 MeasurePosition = new Vector3(0f, -10000f, 0f);

        [SerializeField]
        private PanicArenaSettings _settings;

        [Tooltip("置いてよい床の広さ（x, z の m）。このオブジェクトの位置が中心、高さが床面")]
        [SerializeField]
        private Vector2 _areaSize = new Vector2(40f, 90f);

        [Tooltip("周りに何も置かないもの（プレイヤーとボス）。先頭のものから行けるかを調べる")]
        [SerializeField]
        private Transform[] _keepClearAround = System.Array.Empty<Transform>();

        [Tooltip("0 なら毎回違う配置。焦り度ログに残ったシードを入れると、その配置を再現する")]
        [SerializeField]
        private int _fixedSeed;

        [Header("NavMesh（NavMesh で歩くボスの時だけ）")]
        [SerializeField]
        private bool _bakeNavMesh;

        [Tooltip("ボスの NavMeshAgent と同じエージェントの種類")]
        [SerializeField]
        private int _navMeshAgentTypeId;

        [Tooltip("障害物からどれだけ離して歩かせるか（m）。ボスの体の半径に合わせる")]
        [SerializeField]
        [Min(0.05f)]
        private float _navMeshAgentRadius = 1.25f;

        [Tooltip("NavMesh の元にする当たり判定のレイヤー（床と障害物）。敵やトリガーは含めない")]
        [SerializeField]
        private LayerMask _navMeshLayers;

        [Tooltip("NavMesh を作る高さの範囲（床面から上、m）")]
        [SerializeField]
        [Min(1f)]
        private float _navMeshHeight = 20f;

        private readonly List<CatalogItem> _catalog = new List<CatalogItem>();
        private readonly List<ArenaItemGroup> _groups = new List<ArenaItemGroup>();
        private NavMeshDataInstance _navMesh;
        private int _obstacleLayer;

        /// <summary>今回の配置に使ったシード。</summary>
        public int Seed { get; private set; }

        private Rect Area =>
            new Rect(
                transform.position.x - _areaSize.x * 0.5f,
                transform.position.z - _areaSize.y * 0.5f,
                _areaSize.x,
                _areaSize.y
            );

        private void Awake()
        {
            Assert.IsNotNull(
                _settings,
                $"{name}: 配置設定（PanicArenaSettings）が設定されていません"
            );
            Assert.IsTrue(
                _keepClearAround.Length > 0,
                $"{name}: プレイヤーの位置が設定されていません"
            );
            _obstacleLayer = LayerMask.NameToLayer(ObstacleLayerName);
            Assert.AreNotEqual(
                -1,
                _obstacleLayer,
                $"{name}: {ObstacleLayerName} レイヤーがありません"
            );

            BuildCatalog();
            ArenaLayoutRequest request = CreateRequest();
            List<ArenaPlacement> placements = GenerateConnectedLayout(request);
            Place(placements);

            if (_bakeNavMesh)
                BakeNavMesh();

            PanicSessionNotes.Set(SeedNoteKey, DescribeLayout(placements));
        }

        private void OnDestroy()
        {
            if (_navMesh.valid)
                _navMesh.Remove();
            PanicSessionNotes.Remove(SeedNoteKey);
        }

        private void BuildCatalog()
        {
            _catalog.Clear();
            _groups.Clear();
            AddBlocks(_settings.ThinWalls, BlockKind.ThinWall);
            AddBlocks(_settings.Pillars, BlockKind.Pillar);
            AddFurniture(_settings.TallFurniture);
            AddFurniture(_settings.LowFurniture);
        }

        private void AddBlocks(ArenaBlockShape shape, BlockKind kind)
        {
            if (shape.MaxCount == 0)
                return;
            var item = CatalogItem.ForBlock(_catalog.Count, shape.Size, kind);
            _catalog.Add(item);
            _groups.Add(
                new ArenaItemGroup(new[] { item.ToArenaItem() }, shape.MinCount, shape.MaxCount)
            );
        }

        private void AddFurniture(ArenaFurnitureGroup group)
        {
            if (group.MaxCount == 0)
                return;
            var candidates = new List<ArenaItem>(group.Candidates.Length);
            foreach (ArenaFurnitureEntry entry in group.Candidates)
            {
                Assert.IsNotNull(entry.Model, $"{name}: 家具の候補にモデルが空の欄があります");
                var item = CatalogItem.ForFurniture(_catalog.Count, entry, MeasureModel(entry));
                _catalog.Add(item);
                candidates.Add(item.ToArenaItem());
            }
            _groups.Add(new ArenaItemGroup(candidates, group.MinCount, group.MaxCount));
        }

        /// <summary>家具を倍率どおりに一瞬置いて、根元からの見た目の範囲を測る（モデルによって原点が中心・足元からずれているため）。</summary>
        private static Bounds MeasureModel(ArenaFurnitureEntry entry)
        {
            GameObject probe = Instantiate(entry.Model, MeasurePosition, Quaternion.identity);
            probe.transform.localScale *= entry.Scale;
            Renderer[] renderers = probe.GetComponentsInChildren<Renderer>();
            Assert.IsTrue(
                renderers.Length > 0,
                $"{entry.Model.name}: 見た目（Renderer）がありません"
            );

            Bounds bounds = renderers[0].bounds;
            foreach (Renderer renderer in renderers)
                bounds.Encapsulate(renderer.bounds);
            bounds.center -= probe.transform.position;

            probe.SetActive(false);
            Destroy(probe);
            return bounds;
        }

        private ArenaLayoutRequest CreateRequest()
        {
            var request = new ArenaLayoutRequest
            {
                Area = Area,
                MinGap = _settings.MinGap,
                EdgeGap = _settings.EdgeGap,
            };

            foreach (Transform target in _keepClearAround)
            {
                Assert.IsNotNull(target, $"{name}: 何も置かない対象に空の欄があります");
                request.KeepClear.Add(
                    new ArenaKeepClear(ToFloor(target.position), _settings.KeepClearRadius)
                );
            }

            request.Groups.AddRange(_groups);
            return request;
        }

        /// <summary>行けない場所のない配置ができるまで、シードを1つずつずらして作り直す。</summary>
        private List<ArenaPlacement> GenerateConnectedLayout(ArenaLayoutRequest request)
        {
            int baseSeed = _fixedSeed != 0 ? _fixedSeed : System.Environment.TickCount;
            Vector2 start = ToFloor(_keepClearAround[0].position);

            for (int attempt = 0; attempt < MaxLayoutTries; attempt++)
            {
                Seed = baseSeed + attempt;
                List<ArenaPlacement> placements = ArenaLayoutGenerator.Generate(
                    request,
                    new System.Random(Seed)
                );
                var footprints = new List<ArenaFootprint>(placements.Count);
                foreach (ArenaPlacement placement in placements)
                    footprints.Add(placement.Footprint);

                int unreachable = ArenaReachability.CountUnreachableCells(
                    request.Area,
                    footprints,
                    _settings.BodyRadius,
                    start,
                    ReachCellSize
                );
                if (unreachable == 0)
                    return placements;

                Debug.LogWarning(
                    $"{name}: シード {Seed} の配置に行けない場所がありました（{unreachable} マス）。作り直します"
                );
            }

            Debug.LogError(
                $"{name}: {MaxLayoutTries} 回作り直しても行けない場所のない配置になりませんでした。"
                    + "家具を置かずに始めます。配置設定のすき間と数を見直してください"
            );
            return new List<ArenaPlacement>();
        }

        private void Place(List<ArenaPlacement> placements)
        {
            var root = new GameObject("GeneratedLayout").transform;
            root.SetParent(transform, worldPositionStays: true);
            float floorY = transform.position.y;

            foreach (ArenaPlacement placement in placements)
            {
                CatalogItem item = _catalog[placement.ItemId];
                GameObject placed = item.IsFurniture
                    ? PlaceFurniture(item, placement.Footprint, floorY)
                    : PlaceBlock(item, placement.Footprint, floorY);
                placed.transform.SetParent(root, worldPositionStays: true);
                SetLayerRecursively(placed, _obstacleLayer);
            }
        }

        private static GameObject PlaceFurniture(
            CatalogItem item,
            ArenaFootprint footprint,
            float floorY
        )
        {
            Quaternion rotation = Quaternion.Euler(0f, footprint.YawDegrees, 0f);
            Bounds bounds = item.MeasuredBounds;
            // 見た目の中心が配置の中心に来るよう、原点のずれを回して差し引く
            Vector3 offset = rotation * new Vector3(bounds.center.x, 0f, bounds.center.z);
            var position = new Vector3(
                footprint.Center.x - offset.x,
                floorY - bounds.min.y,
                footprint.Center.y - offset.z
            );

            GameObject placed = Instantiate(item.Furniture.Model, position, rotation);
            placed.name = item.Furniture.Model.name;
            placed.transform.localScale *= item.Furniture.Scale;

            // .glb の家具には当たり判定が無いので、見た目の範囲に合わせた箱を付ける
            var collider = placed.AddComponent<BoxCollider>();
            Vector3 scale = placed.transform.lossyScale;
            collider.center = Divide(bounds.center, scale);
            collider.size = Divide(bounds.size, scale);
            return placed;
        }

        private GameObject PlaceBlock(CatalogItem item, ArenaFootprint footprint, float floorY)
        {
            GameObject block = GameObject.CreatePrimitive(PrimitiveType.Cube);
            block.name = item.Kind == BlockKind.Pillar ? "Pillar" : "ThinWall";
            Vector3 size = item.BlockSize;
            block.transform.SetPositionAndRotation(
                new Vector3(footprint.Center.x, floorY + size.y * 0.5f, footprint.Center.y),
                Quaternion.Euler(0f, footprint.YawDegrees, 0f)
            );
            block.transform.localScale = size;
            if (_settings.BlockMaterial != null)
                block.GetComponent<MeshRenderer>().sharedMaterial = _settings.BlockMaterial;
            return block;
        }

        private void BakeNavMesh()
        {
            var bounds = new Bounds(
                transform.position + Vector3.up * (_navMeshHeight * 0.5f - 1f),
                new Vector3(_areaSize.x + 2f, _navMeshHeight, _areaSize.y + 2f)
            );
            _navMesh = ArenaNavMeshBaker.Bake(
                bounds,
                _navMeshAgentTypeId,
                _navMeshAgentRadius,
                _navMeshLayers
            );
        }

        private string DescribeLayout(List<ArenaPlacement> placements)
        {
            int furniture = 0;
            int pillars = 0;
            int walls = 0;
            foreach (ArenaPlacement placement in placements)
            {
                CatalogItem item = _catalog[placement.ItemId];
                if (item.IsFurniture)
                    furniture++;
                else if (item.Kind == BlockKind.Pillar)
                    pillars++;
                else
                    walls++;
            }

            return $"シード {Seed}（家具 {furniture}・柱 {pillars}・薄い壁 {walls}）";
        }

        private static Vector2 ToFloor(Vector3 position) => new Vector2(position.x, position.z);

        private static Vector3 Divide(Vector3 value, Vector3 by) =>
            new Vector3(value.x / by.x, value.y / by.y, value.z / by.z);

        private static void SetLayerRecursively(GameObject target, int layer)
        {
            foreach (Transform child in target.GetComponentsInChildren<Transform>(true))
                child.gameObject.layer = layer;
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = new Color(1f, 0.6f, 0.1f, 0.8f);
            Gizmos.DrawWireCube(transform.position, new Vector3(_areaSize.x, 0.1f, _areaSize.y));
            if (_settings == null)
                return;
            Gizmos.color = new Color(0.2f, 0.9f, 0.3f, 0.6f);
            foreach (Transform target in _keepClearAround)
            {
                if (target != null)
                    Gizmos.DrawWireSphere(target.position, _settings.KeepClearRadius);
            }
        }

        private enum BlockKind
        {
            Furniture,
            ThinWall,
            Pillar,
        }

        /// <summary>配置の候補1種類（家具なら測った見た目の範囲、柱・壁なら箱の大きさ）。</summary>
        private sealed class CatalogItem
        {
            public int Id;
            public BlockKind Kind;
            public ArenaFurnitureEntry Furniture;
            public Bounds MeasuredBounds;
            public Vector3 BlockSize;

            public bool IsFurniture => Kind == BlockKind.Furniture;

            public Vector2 FloorSize =>
                IsFurniture
                    ? new Vector2(MeasuredBounds.size.x, MeasuredBounds.size.z)
                    : new Vector2(BlockSize.x, BlockSize.z);

            public ArenaItem ToArenaItem() => new ArenaItem(Id, FloorSize);

            public static CatalogItem ForBlock(int id, Vector3 size, BlockKind kind) =>
                new CatalogItem
                {
                    Id = id,
                    Kind = kind,
                    BlockSize = size,
                };

            public static CatalogItem ForFurniture(
                int id,
                ArenaFurnitureEntry entry,
                Bounds bounds
            ) =>
                new CatalogItem
                {
                    Id = id,
                    Kind = BlockKind.Furniture,
                    Furniture = entry,
                    MeasuredBounds = bounds,
                };
        }
    }
}
