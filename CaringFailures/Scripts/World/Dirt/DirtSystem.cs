using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Assertions;

namespace CaringFailures
{
    /// <summary>
    /// 汚れのシミの発生と掃除を受け持つ唯一の窓口。
    ///
    /// シミのプール管理と、部屋の汚れ量（RoomEnvironment）への反映をここに集約する。
    /// シミ側（DirtStain）はゲーム的な数値を知らないため、両者をつなぐのはこのクラスだけ。
    /// </summary>
    public class DirtSystem : MonoBehaviour
    {
        public static DirtSystem Instance { get; private set; }

        [Header("References")]
        [Tooltip("汚れマスクへの書き込みに使うシェーダー（CaringFailures/DirtMaskPaint）")]
        [SerializeField] private Shader _maskPaintShader;

        [Tooltip("シミの表示に使うデカールマテリアル。実行時にシミごとへ複製される")]
        [SerializeField] private Material _decalMaterialSource;

        [Tooltip("種別を指定せずに汚れを出したときに使う既定の設定")]
        [SerializeField] private DirtProfile _defaultProfile;

        [Header("Spawn Settings")]
        [Tooltip("汚れが貼り付く面のレイヤー。床・壁・家具を含める")]
        [SerializeField] private LayerMask _surfaceLayers = ~0;

        [Tooltip("同時に存在できるシミの数。超えると最も古いシミが再利用される")]
        [SerializeField] private int _maxStains = 64;


        private readonly List<DirtStain> _pool = new List<DirtStain>();
        private readonly List<DirtStain> _active = new List<DirtStain>();

        /// <summary>
        /// シミごとの「最後にそれを擦った道具と位置」。
        /// 残量の更新は読み戻し完了時に遅れて届くため、落としきった瞬間に
        /// どの道具の効果をどこで発動すべきかをここで覚えておく。
        /// </summary>
        private readonly Dictionary<DirtStain, LastClean> _lastCleanByStain =
            new Dictionary<DirtStain, LastClean>();

        private readonly struct LastClean
        {
            public readonly CaringToolData Tool;
            public readonly Vector3 Point;

            public LastClean(CaringToolData tool, Vector3 point)
            {
                Tool = tool;
                Point = point;
            }
        }

        private DirtMaskPainter _painter;
        private BaseCaringTargetBehaviour _monster;
        private int _createdCount;

        /// <summary>
        /// 汚れが貼り付く面。液体の飛沫が当たる面もこれと同じでなければならないため、
        /// 設定を二重に持たせず、飛沫側からもここを参照させる。
        /// </summary>
        public LayerMask SurfaceLayers => _surfaceLayers;

        /// <summary>種別を指定せずに汚れを出したときに使う設定</summary>
        public DirtProfile DefaultProfile => _defaultProfile;

        /// <summary>今出ているシミ。デバッグ表示用</summary>
        public IReadOnlyList<DirtStain> ActiveStains => _active;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            Assert.IsNotNull(_maskPaintShader, "[DirtSystem] マスク書き込み用シェーダーが未設定。汚れが一切表示されない。");
            Assert.IsNotNull(_decalMaterialSource, "[DirtSystem] デカールマテリアルが未設定。汚れが一切表示されない。");

            _painter = new DirtMaskPainter(_maskPaintShader);
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            _painter?.Dispose();
        }

        private void OnValidate()
        {
            // 0以下だと再利用するシミが1つも無くなり、上限処理が成立しない
            _maxStains = Mathf.Max(1, _maxStains);
        }

        /// <summary>
        /// 面の上にシミを1つ出す。
        /// </summary>
        /// <param name="point">面上の位置</param>
        /// <param name="normal">面の法線</param>
        /// <param name="profile">汚れの種別。null なら既定の設定を使う</param>
        public DirtStain SpawnStain(Vector3 point, Vector3 normal, DirtProfile profile = null)
        {
            profile = profile != null ? profile : _defaultProfile;
            if (profile == null)
            {
                Debug.LogError("[DirtSystem] DirtProfile が指定されておらず、既定の設定も未設定のため汚れを出せない。", this);
                return null;
            }

            DirtStain stain = TakeFromPool();
            stain.Activate(profile, point, normal);
            _active.Add(stain);
            _lastCleanByStain.Remove(stain);

            RoomEnvironment.Instance?.AddDirt(profile.DirtValue);
            return stain;
        }

        /// <summary>
        /// ワールド座標のブラシで、範囲内のシミをまとめて削る。
        /// </summary>
        /// <param name="strength">今回の呼び出しで削る濃さ。継続してなぞる場合は Time.deltaTime を掛けて渡す</param>
        /// <param name="tool">使用中の道具。落としきったときの特殊効果の発動に使う</param>
        /// <returns>1つでも削れたか</returns>
        public bool Clean(Vector3 worldPoint, float radius, float strength, CaringToolData tool)
        {
            bool cleaned = false;

            // Erase の途中でシミが落としきられて _active から外れることがあるため、後ろから走査する
            // （前から回すと、除去で詰められたぶん次のシミを飛ばしてしまう）
            for (int i = _active.Count - 1; i >= 0; i--)
            {
                DirtStain stain = _active[i];

                // 1回のなぞりで落としきる場合、Erase の中で「落としきった」処理まで走る。
                // どの道具で落としたかを先に記録しておかないと、道具固有の効果が取りこぼされる。
                _lastCleanByStain[stain] = new LastClean(tool, worldPoint);

                if (!stain.Erase(worldPoint, radius, strength))
                {
                    _lastCleanByStain.Remove(stain);
                    continue;
                }

                cleaned = true;
            }

            return cleaned;
        }

        /// <summary>
        /// 出ているシミをすべて消す。部屋の汚れ量も残っていたぶんだけ戻す。
        /// 日をまたぐ際のリセットやデバッグに使う。
        /// </summary>
        public void ClearAllStains()
        {
            for (int i = _active.Count - 1; i >= 0; i--)
            {
                DirtStain stain = _active[i];
                RecycleDirtValue(stain);
                stain.Deactivate();
                _lastCleanByStain.Remove(stain);
                _pool.Add(stain);
            }
            _active.Clear();
        }

        /// <summary>範囲内に削れる汚れがあるか（操作プロンプトの出し分け用）</summary>
        public bool HasDirtNear(Vector3 worldPoint, float radius)
        {
            for (int i = 0; i < _active.Count; i++)
            {
                if (_active[i].Remaining > 0f &&
                    (_active[i].transform.position - worldPoint).sqrMagnitude <= radius * radius)
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// 指定した位置を中心とする半径の範囲が、どれかのシミに掛かっているか。
        /// HasDirtNear と違いシミの中心ではなく広がりで見るため、大きなシミの端を踏んだ場合も拾える。
        /// </summary>
        public bool IsTouchingStain(Vector3 worldPoint, float radius)
        {
            for (int i = 0; i < _active.Count; i++)
            {
                if (_active[i].IsTouchedBy(worldPoint, radius)) return true;
            }
            return false;
        }

        /// <summary>
        /// 指定した位置を中心とする半径の足元が、世話対象の体を汚す状態のシミに掛かっているか。
        /// 拭く側の判定（IsTouchingStain）と違い、汚れて見える範囲だけを見る。
        /// </summary>
        public bool IsSoilingAt(Vector3 worldPoint, float radius)
        {
            for (int i = 0; i < _active.Count; i++)
            {
                if (_active[i].IsSoiling(worldPoint, radius)) return true;
            }
            return false;
        }

        private DirtStain TakeFromPool()
        {
            if (_pool.Count > 0)
            {
                DirtStain pooled = _pool[_pool.Count - 1];
                _pool.RemoveAt(_pool.Count - 1);
                return pooled;
            }

            if (_createdCount < _maxStains) return CreateStain();

            // 上限に達したら最も古いシミを再利用する。残っていた汚れは部屋の汚れ量からも取り除く
            DirtStain oldest = _active[0];
            _active.RemoveAt(0);
            RecycleDirtValue(oldest);
            oldest.Deactivate();
            return oldest;
        }

        private DirtStain CreateStain()
        {
            var stainObject = new GameObject($"DirtStain_{_createdCount:00}");
            stainObject.transform.SetParent(transform, false);

            var stain = stainObject.AddComponent<DirtStain>();
            stain.Setup(_painter, _decalMaterialSource);
            stain.RemainingChanged += OnStainRemainingChanged;

            _createdCount++;
            return stain;
        }

        /// <summary>
        /// 残量が変わったぶんだけ部屋の汚れ量へ反映する。
        /// 補正で残量が増えた場合は removed が負になり、その場合も同じ式で正しく戻る。
        /// </summary>
        private void OnStainRemainingChanged(DirtStain stain, float removed)
        {
            RoomEnvironment.Instance?.CleanDirt(removed * stain.Profile.DirtValue);

            if (!stain.IsClean) return;

            ApplyToolCleanedEffect(stain);
            _active.Remove(stain);
            _lastCleanByStain.Remove(stain);
            stain.Deactivate();
            _pool.Add(stain);
        }

        /// <summary>
        /// 金のモップの小銭やアロマモップの怒減少といった、道具固有の効果を発動する。
        /// これらは「1回の掃除」に対する効果なので、毎フレームではなく
        /// シミを1つ落としきった瞬間にだけ呼ぶ。
        /// </summary>
        private void ApplyToolCleanedEffect(DirtStain stain)
        {
            if (!_lastCleanByStain.TryGetValue(stain, out LastClean last) || last.Tool == null) return;

            last.Tool.OnCleanedAt(ResolveMonster(), stain.Profile.DirtValue, last.Point);
        }

        private void RecycleDirtValue(DirtStain stain)
        {
            if (stain.Profile == null) return;
            RoomEnvironment.Instance?.CleanDirt(stain.Remaining * stain.Profile.DirtValue);
        }

        /// <summary>
        /// 世話対象は世話フェーズ中に1体しかいないため、初回に探して使い回す。
        /// 見つからない場合（世話対象のいない部屋での掃除など）は null のままでよい。
        /// </summary>
        private BaseCaringTargetBehaviour ResolveMonster()
        {
            if (_monster == null) _monster = FindAnyObjectByType<BaseCaringTargetBehaviour>();
            return _monster;
        }
    }
}
