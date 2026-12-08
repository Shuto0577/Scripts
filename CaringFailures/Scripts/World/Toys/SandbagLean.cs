using System.Collections.Generic;
using RipVertices.QuickDestruction;
using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// サンドバッグが殴られたとき、袋の部分だけを支点（土台との継ぎ目）を中心にのけぞらせ、ばねで起き上がらせる。
    ///
    /// 【物理ではなく見た目で傾ける理由】
    /// Quick Destruction は土台と袋を1つの本体（1つの Rigidbody・1つのメッシュ）にまとめている。
    /// 本体ごと Joint で傾けると、支点より下の土台まで回って床にめり込み、床との接触が回転を止める
    /// （以前の Swinging 区分はこれで暴れるため KnockbackOnly に変えられ、のけぞりが消えていた）。
    /// そのため本体の物理（KnockbackOnly）と当たり判定はそのままにし、壊れる前の見た目のメッシュのうち
    /// 支点より上の頂点だけを回す。Quick Destruction の壊れ方には一切触れない。
    ///
    /// 当たり判定は傾かず直立のまま。壊れたとき（見た目が破片に切り替わったとき）は何もしない。
    /// </summary>
    [RequireComponent(typeof(DestructibleRoot))]
    public class SandbagLean : MonoBehaviour
    {
        [Tooltip("のけぞる支点。土台と袋の継ぎ目に置いた子（SwingPoint）。これより上の部分だけが傾く")]
        [SerializeField] private Transform _pivot;

        [Header("揺れ方")]
        [Tooltip("殴られた瞬間に傾き始める速さ（度/秒）。大きいほど深くのけぞる")]
        [SerializeField, Min(0f)] private float _kickSpeed = 150f;

        [Tooltip("1秒間に揺れ戻る回数。大きいほど硬いばねで素早く起き上がる")]
        [SerializeField, Min(0.1f)] private float _frequency = 1.5f;

        [Tooltip("揺れの収まりやすさ。0で揺れ続け、1で揺り返さずに起き上がる")]
        [SerializeField, Range(0f, 1f)] private float _dampingRatio = 0.25f;

        [Tooltip("傾きの上限（度）。連打されてもこれ以上は傾かない")]
        [SerializeField, Range(1f, 60f)] private float _maxAngle = 20f;

        // この角度・角速度を下回ったら揺れが収まったとみなし、メッシュの書き換えを止める
        private const float RestAngleDeg = 0.05f;
        private const float RestSpeedDeg = 0.5f;

        // 処理落ちでフレーム時間が長くなると、ばねの計算が発散して跳ね上がるため上限を設ける
        private const float MaxStepSeconds = 1f / 30f;

        private MeshFilter _intactFilter;
        private Mesh _leanMesh;
        private Vector3[] _restVertices;
        private Vector3[] _restNormals;
        private Vector3[] _vertices;
        private Vector3[] _normals;

        /// <summary>支点より上にある（傾ける）頂点の番号</summary>
        private int[] _bagVertexIndices;

        /// <summary>見た目のメッシュの座標系での支点</summary>
        private Vector3 _pivotInMesh;

        /// <summary>今の傾き。ワールドの水平な回転軸 × 角度（ラジアン）</summary>
        private Vector3 _tilt;
        private Vector3 _tiltVelocity;
        private bool _isMoving;

        private void Awake()
        {
            if (_pivot == null)
            {
                Debug.LogError($"[SandbagLean] {name} の Pivot（支点）が未設定のため、のけぞらない。" +
                               "土台と袋の継ぎ目にある子（SwingPoint）を割り当てること。", this);
                enabled = false;
                return;
            }

            var destructible = GetComponent<DestructibleRoot>();
            _intactFilter = destructible.IntactRoot != null ? destructible.IntactRoot.GetComponent<MeshFilter>() : null;
            if (_intactFilter == null || _intactFilter.sharedMesh == null)
            {
                Debug.LogError($"[SandbagLean] {name} の壊れる前の見た目（DestructibleRoot の Intact Root の MeshFilter）が" +
                               "見つからないため、のけぞらない。ベイクし直したか確認すること。", this);
                enabled = false;
                return;
            }

            // 共有のメッシュアセットを書き換えないよう、この物専用の複製を傾ける
            _leanMesh = Instantiate(_intactFilter.sharedMesh);
            _leanMesh.MarkDynamic();
            _intactFilter.sharedMesh = _leanMesh;

            _restVertices = _leanMesh.vertices;
            _restNormals = _leanMesh.normals;
            _vertices = (Vector3[])_restVertices.Clone();
            _normals = (Vector3[])_restNormals.Clone();

            Transform meshSpace = _intactFilter.transform;
            _pivotInMesh = meshSpace.InverseTransformPoint(_pivot.position);
            Vector3 upInMesh = meshSpace.InverseTransformDirection(transform.up);
            _bagVertexIndices = CollectVerticesAbove(_restVertices, _pivotInMesh, upInMesh);
        }

        private void OnDestroy()
        {
            if (_leanMesh != null) Destroy(_leanMesh);
        }

        private void OnDisable()
        {
            // 非表示（未購入）や持ち運びで消えている間に傾いたまま残らないようにする
            if (_leanMesh == null) return;
            _tilt = Vector3.zero;
            _tiltVelocity = Vector3.zero;
            _isMoving = false;
            WriteMesh(Quaternion.identity);
        }

        /// <summary>
        /// 殴られた方向へのけぞらせる。袋の上端が pushDirection（水平に直して使う）へ倒れる。
        /// 揺れている最中に殴られた場合は、今の揺れに勢いを足す。
        /// </summary>
        public void Kick(Vector3 pushDirection)
        {
            if (!enabled) return;

            pushDirection.y = 0f;
            if (pushDirection.sqrMagnitude < 0.0001f) return;

            // 上向きを pushDirection へ倒す回転の軸
            Vector3 axis = Vector3.Cross(Vector3.up, pushDirection.normalized);
            _tiltVelocity += axis * (_kickSpeed * Mathf.Deg2Rad);
            _isMoving = true;
        }

        /// <summary>
        /// 化け物から見て奥へのけぞらせる。AttackHitResolver は当たった向きを遊び道具へ渡さないため、
        /// 殴った化け物の位置から向きを決める。
        /// </summary>
        public void KickAwayFrom(Vector3 attackerPosition) => Kick(transform.position - attackerPosition);

        // 化け物を待たずに揺れ方を調整するための確認用。Inspector の右クリックメニューから実行する
        [ContextMenu("のけぞりを試す（正面から殴る）")]
        private void KickFromFrontForTuning() => Kick(-transform.forward);

        private void Update()
        {
            if (!_isMoving) return;

            // 壊れて破片に切り替わった後は、見た目のメッシュが表示されていない
            if (!_intactFilter.gameObject.activeInHierarchy) return;

            Step(Mathf.Min(Time.deltaTime, MaxStepSeconds));

            float angle = _tilt.magnitude;
            if (angle * Mathf.Rad2Deg < RestAngleDeg && _tiltVelocity.magnitude * Mathf.Rad2Deg < RestSpeedDeg)
            {
                _tilt = Vector3.zero;
                _tiltVelocity = Vector3.zero;
                _isMoving = false;
                WriteMesh(Quaternion.identity);
                return;
            }

            Quaternion world = Quaternion.AngleAxis(angle * Mathf.Rad2Deg, _tilt / angle);
            Transform meshSpace = _intactFilter.transform;
            Quaternion local = Quaternion.Inverse(meshSpace.rotation) * world * meshSpace.rotation;
            WriteMesh(local);
        }

        /// <summary>減衰付きのばね（固有振動数 _frequency・減衰比 _dampingRatio）で傾きを1ステップ進める</summary>
        private void Step(float deltaTime)
        {
            float omega = 2f * Mathf.PI * _frequency;
            Vector3 acceleration = -omega * omega * _tilt - 2f * _dampingRatio * omega * _tiltVelocity;

            _tiltVelocity += acceleration * deltaTime;
            _tilt += _tiltVelocity * deltaTime;

            float maxRadians = _maxAngle * Mathf.Deg2Rad;
            float angle = _tilt.magnitude;
            if (angle <= maxRadians) return;

            // 上限に当たったら、さらに倒れる向きの勢いだけを消す（起き上がる向きの勢いは残す）
            Vector3 direction = _tilt / angle;
            _tilt = direction * maxRadians;
            float outward = Vector3.Dot(_tiltVelocity, direction);
            if (outward > 0f) _tiltVelocity -= direction * outward;
        }

        private void WriteMesh(Quaternion rotation)
        {
            foreach (int i in _bagVertexIndices)
            {
                _vertices[i] = _pivotInMesh + rotation * (_restVertices[i] - _pivotInMesh);
                _normals[i] = rotation * _restNormals[i];
            }

            _leanMesh.vertices = _vertices;
            _leanMesh.normals = _normals;
            _leanMesh.RecalculateBounds();
        }

        private static int[] CollectVerticesAbove(Vector3[] vertices, Vector3 pivot, Vector3 up)
        {
            var indices = new List<int>();
            for (int i = 0; i < vertices.Length; i++)
            {
                if (Vector3.Dot(vertices[i] - pivot, up) > 0f) indices.Add(i);
            }
            return indices.ToArray();
        }
    }
}
