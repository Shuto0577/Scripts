using System.Collections.Generic;
using Unity.Profiling;
using UnityEngine;
using RipVertices.QuickDestruction;

namespace CaringFailures
{
    /// <summary>
    /// Quick Destruction が生成した破片を、ゴミ袋で回収できるゴミとして扱う。
    ///
    /// 破片は Quick Destruction が配列で保持しているため、回収しても Destroy はせず
    /// GameObject を無効化する（アセット側の Recycle と同じ扱い）。
    ///
    /// 部屋の汚れ量は「破片1つあたりの汚れ × 破片数」で足し、回収したぶんだけ引く。
    /// こうしておくと、全部拾い切ったときに増やしたぶんがちょうど戻る。
    /// </summary>
    [RequireComponent(typeof(DestructibleRoot))]
    public class DestructibleDebrisCollector : MonoBehaviour
    {
        [Tooltip("破片1つが部屋の汚れに与える量。破壊時にこの値×破片数だけ汚れが増える")]
        [SerializeField] private float _dirtPerPiece = 2f;

        [Tooltip("1回の回収でまとめて拾う半径。0なら狙った破片だけを1つずつ拾う。" +
                 "破片が多いと1つずつでは手間になるため、実際に遊んで決めること")]
        [SerializeField] private float _collectRadius = 0f;

        [Header("破片の物理")]
        [Tooltip("破片の重さを揃えるか。切ると Quick Destruction がベイク時に「体積×密度」で出した重さのままになり、" +
                 "物ごとの重さの基準（ItemPhysicsSetup の重さ）と合わなくなる")]
        [SerializeField] private bool _overrideDebrisMass = true;

        [Tooltip("破片1つの重さ（kg）。同じオブジェクトに ItemPhysicsSetup があれば使わず、" +
                 "「その物の重さ ÷ 破片の数」にする。ItemPhysicsSetup が無い物だけの値")]
        [SerializeField] private float _debrisMass = 0.05f;

        private readonly List<DebrisPiece> _pieces = new List<DebrisPiece>();

        private DestructibleRoot _root;
        private bool _hasRegistered;

        // 破片の登録（全破片への AddComponent・レイヤー変更）の負荷をビルドの Profiler で見分けるための目印
        private static readonly ProfilerMarker _registerPiecesMarker = new ProfilerMarker("CF.Debris.Register");

        private void Awake()
        {
            _root = GetComponent<DestructibleRoot>();
            WarnIfDebrisWouldVanish();
        }

        /// <summary>
        /// 破片の重さを壊れる前に決めておく。
        /// Quick Destruction は破片が動き出すときに、ベイク時の記録（FragmentRecord.Mass）を Rigidbody へ書き込む。
        /// 動き出すのが壊れた通知より後になる場合でも同じ重さになるよう、記録の側も書き換えておく。
        /// </summary>
        private void Start()
        {
            if (!_overrideDebrisMass) return;

            _pieceMass = ResolvePieceMass();
            foreach (var record in _root.Fragments)
            {
                if (record == null) continue;
                record.Mass = _pieceMass;
                if (record.Body != null) record.Body.mass = _pieceMass;
            }
        }

        /// <summary>破片1つの重さ（kg）。Start で決まる</summary>
        private float _pieceMass;

        /// <summary>
        /// 破片の重さの合計がその物の重さと等しくなるよう、物の重さを破片数で割る。
        /// 化け物が殴って壊した TV の破片が、TV 本体より重いといった食い違いをなくすため。
        /// </summary>
        private float ResolvePieceMass()
        {
            var setup = GetComponent<ItemPhysicsSetup>();
            int pieceCount = _root.Fragments.Count;
            if (setup == null || pieceCount == 0) return _debrisMass;

            return Mathf.Max(0.001f, setup.Mass / pieceCount);
        }

        private void OnEnable() => _root.Broken += OnBroken;

        private void OnDisable() => _root.Broken -= OnBroken;

        private void OnBroken(BreakContext context)
        {
            using (_registerPiecesMarker.Auto()) RegisterPieces();
        }

        /// <summary>
        /// 散らばった破片すべてをゴミとして登録する。
        /// 完全破壊しか扱わないため、一度登録したら以降は何もしない。
        /// </summary>
        private void RegisterPieces()
        {
            if (_hasRegistered) return;
            _hasRegistered = true;

            int missingColliderCount = 0;
            int debrisLayer = LayerMask.NameToLayer(DebrisPiece.DebrisLayerName);
            if (debrisLayer < 0)
            {
                Debug.LogError($"[DestructibleDebrisCollector] レイヤー「{DebrisPiece.DebrisLayerName}」が無いため、" +
                               "破片が元の道具と見分けられず、壊れた道具を拾えたり化け物が殴りに行ったりする。", this);
            }

            // まだ動き出していない破片も含めて拾う
            foreach (var fragment in GetComponentsInChildren<FragmentRuntime>(true))
            {
                var piece = fragment.gameObject.AddComponent<DebrisPiece>();
                piece.Initialize(this);
                _pieces.Add(piece);
                if (debrisLayer >= 0) MoveToDebrisLayer(fragment.gameObject, debrisLayer);

                if (!HasEnabledCollider(fragment.gameObject)) missingColliderCount++;
                if (_overrideDebrisMass) ApplyDebrisMass(fragment.gameObject);
            }

            if (_pieces.Count == 0)
            {
                Debug.LogError("[DestructibleDebrisCollector] 破片が1つも見つからない。" +
                               "ベイクが済んでいないか、破片が別の階層に出ている。", this);
                return;
            }

            // 視線判定はコライダーに当てて行うため、無いと狙っても回収できない
            if (missingColliderCount > 0)
            {
                Debug.LogError($"[DestructibleDebrisCollector] 破片 {missingColliderCount}/{_pieces.Count} 個に" +
                               "有効なコライダーが無いため、視線が当たらず回収できない。", this);
            }

            RoomEnvironment.Instance?.AddGarbage(_dirtPerPiece * _pieces.Count);
        }


        /// <summary>
        /// 破片を Debris レイヤーへ移す。破片は元の道具の子として残るため、見分けはレイヤーで行う（DebrisPiece.IsDebris）。
        /// 移さないと、破片を狙ったプレイヤーは親を遡って壊れた道具そのものを拾え、
        /// 化け物は破片を「まだ壊れていない道具」として殴りに行く。
        /// 当たり判定は子に付くことがあるため、破片の下にあるものをすべて移す。
        /// </summary>
        private static void MoveToDebrisLayer(GameObject fragment, int debrisLayer)
        {
            foreach (var transform in fragment.GetComponentsInChildren<Transform>(true))
                transform.gameObject.layer = debrisLayer;
        }

        private static bool HasEnabledCollider(GameObject fragment)
        {
            foreach (var col in fragment.GetComponentsInChildren<Collider>(true))
            {
                if (col.enabled && !col.isTrigger) return true;
            }
            return false;
        }

        /// <summary>
        /// 破片の重さを Start で決めた値に揃える。ベイク時の重さ（体積×密度）のままだと、
        /// 物の重さの基準と無関係な重さになる。
        /// </summary>
        private void ApplyDebrisMass(GameObject fragment)
        {
            foreach (var rb in fragment.GetComponentsInChildren<Rigidbody>(true))
            {
                rb.mass = _pieceMass;
            }
        }

        /// <summary>
        /// 破片を回収する。回収半径が設定されていれば、その範囲の破片もまとめて拾う。
        /// </summary>
        public void Collect(DebrisPiece piece)
        {
            float removedDirt = _collectRadius > 0f
                ? RetireWithinRadius(piece.transform.position)
                : Retire(piece);

            RoomEnvironment.Instance?.CleanGarbage(removedDirt);
        }

        private float RetireWithinRadius(Vector3 center)
        {
            float removedDirt = 0f;
            float sqrRadius = _collectRadius * _collectRadius;

            for (int i = _pieces.Count - 1; i >= 0; i--)
            {
                if ((_pieces[i].transform.position - center).sqrMagnitude > sqrRadius) continue;
                removedDirt += Retire(_pieces[i]);
            }

            return removedDirt;
        }

        private float Retire(DebrisPiece piece)
        {
            _pieces.Remove(piece);

            // Quick Destruction が破片の配列を保持しているため、破棄せず無効化する
            piece.gameObject.SetActive(false);
            return _dirtPerPiece;
        }

        /// <summary>
        /// 破片が勝手に消える設定だと、回収する前にゴミが無くなってしまう。
        /// 気付きにくい噛み合わせなので、起動時に警告しておく。
        /// </summary>
        private void WarnIfDebrisWouldVanish()
        {
            if (_root.Profile == null)
            {
                Debug.LogError("[DestructibleDebrisCollector] DestructibleRoot にプロファイルが無い。" +
                               "ベイクが済んでいない可能性がある。", this);
                return;
            }

            if (_root.Profile.DespawnDebris && !_root.Profile.KeepDebris)
            {
                Debug.LogError($"[DestructibleDebrisCollector] プロファイル {_root.Profile.name} の " +
                               "Despawn Debris が有効なため、破片が自動で消えて回収できなくなる。" +
                               "Despawn Debris を切るか Keep Debris を入れること。", this);
            }
        }

        private void OnValidate()
        {
            _dirtPerPiece = Mathf.Max(0f, _dirtPerPiece);
            _collectRadius = Mathf.Max(0f, _collectRadius);
            _debrisMass = Mathf.Max(0.001f, _debrisMass);
        }
    }
}
