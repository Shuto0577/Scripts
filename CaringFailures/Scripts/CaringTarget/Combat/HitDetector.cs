using System.Collections.Generic;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Assertions;

namespace CaringFailures
{
    /// <summary>
    /// 世話対象の攻撃の当たり判定。AttackHitResolver から有効/無効を切り替える。
    /// アニメーションイベントから AttackHitResolver 経由で Activate()/Deactivate() を呼ぶ。
    ///
    /// 【判定の形は Collider で作る】
    /// 半径と距離の数値で指定する方式では、ボールやラジカセのような小さい物に当てようとすると
    /// 球を大きくするしかなく、今度は当たってほしくない物まで巻き込む大雑把な判定になる。
    /// そこで、このオブジェクトに付けた Collider の形（Box / Sphere / Capsule）を
    /// そのまま判定の形として使う。Sceneビューで見ながら、
    /// 「正面の広い範囲」「腕に沿って真下まで」といった形を直接作れる。
    ///
    /// Collider は形の定義にしか使わないため、実行時に無効化する。
    /// 有効なままだと、プレイヤーの視線判定や他の重なり判定がこの判定用の形を拾ってしまう。
    ///
    /// 判定は重なり（Overlap）で行う。キャストは開始位置で既に重なっている相手を返さず、
    /// 腕がめり込んだ状態＝まさに当たっている状態を取りこぼすため。
    ///
    /// 形が複数必要な場合は、判定用オブジェクトを分けて HitDetector を複数置き、
    /// AttackHitResolver の Detectors へ並べる（アニメーションイベントで個別に有効化できる）。
    /// </summary>
    public class HitDetector : MonoBehaviour
    {
        [Tooltip("自身のHitDetectorIdをセットする")]
        [SerializeField] private HitDetectorId _id;
        public HitDetectorId Id => _id;

        [Tooltip("判定対象のレイヤー。Nothing のままだと何にも当たらない")]
        [SerializeField] private LayerMask _targetLayer = ~0;

        [Tooltip("このDetectorの識別名（デバッグ用）")]
        [SerializeField] private string _detectorName = "LeftArm";

        [Tooltip("オン：有効な間ずっと判定し、一度離れてから再び触れるたびに当てる（喜びの舞の全身判定など、長く有効にする判定用）。\n" +
                 "オフ：有効にしてから同じ相手には1回だけ当てる（腕の一振りの判定用）")]
        [SerializeField] private bool _rehitOnReenter;

        [Header("Gizmo")]
        [Tooltip("選択していないときも判定の形を表示する")]
        [SerializeField] private bool _alwaysDrawGizmo = true;

        /// <summary>1回の判定で拾うコライダーの入れ物。毎フレーム確保し直さないよう使い回す</summary>
        private static readonly Collider[] _overlapBuffer = new Collider[64];

        // 壁を割ったフレームで重かったため、重なり判定と当たった相手ごとの処理を Profiler で分けて見る目印
        private static readonly ProfilerMarker _overlapMarker = new ProfilerMarker("CF.HitDetector.Overlap");
        private static readonly ProfilerMarker _reportHitsMarker = new ProfilerMarker("CF.HitDetector.ReportHits");

        public bool IsActive { get; private set; }
        private readonly HashSet<Collider> _alreadyHit = new HashSet<Collider>();

        /// <summary>Rehit On Reenter 用。前回の物理更新で触れていたコライダー</summary>
        private readonly HashSet<Collider> _touchingLastStep = new HashSet<Collider>();
        private readonly HashSet<Collider> _touchingThisStep = new HashSet<Collider>();
        public event System.Action<HitInfo> OnHit;

        /// <summary>判定の形を決める Collider。物理には参加させない</summary>
        private Collider _shape;

        private void Awake()
        {
            _shape = GetComponent<Collider>();
            Assert.IsNotNull(_shape, $"[HitDetector] {name} に Collider が無いため、当たり判定の形が決まらない。" +
                                     "Box / Sphere / Capsule のいずれかを付けて形を作ること。");

            // 形の定義としてだけ使う。有効なままだと他の判定がこの形を拾ってしまう
            if (_shape != null) _shape.enabled = false;

            // 「レイヤーを何も選んでいない」は気付きにくく、攻撃が永久に当たらなくなる
            if (_targetLayer.value == 0)
            {
                Debug.LogError($"[HitDetector] {name} の Target Layer が Nothing のため、何にも当たらない。", this);
            }
        }

        public void Activate()
        {
            IsActive = true;
            ClearTouches();
        }

        public void Deactivate()
        {
            IsActive = false;
            ClearTouches();
        }

        private void ClearTouches()
        {
            _alreadyHit.Clear();
            _touchingLastStep.Clear();
            _touchingThisStep.Clear();
        }

        private void FixedUpdate()
        {
            if (!IsActive || _shape == null) return;

            int count;
            using (_overlapMarker.Auto()) count = Overlap(_overlapBuffer);
            _touchingThisStep.Clear();

            using var reportHitsScope = _reportHitsMarker.Auto();
            for (int i = 0; i < count; i++)
            {
                var hit = _overlapBuffer[i];
                if (hit == null) continue;

                // 自分自身の体は殴らない
                if (hit.transform.IsChildOf(transform.root)) continue;

                // Rehit On Reenter では触れている相手を毎回報告する。
                // 同じ相手が複数のコライダーを持つ場合に、1つが離れて戻っただけで二重に当てないよう、
                // 「離れたか」の判断はコライダー単位ではなく相手単位で AttackHitResolver が行う
                bool isFirstTouch;
                if (_rehitOnReenter)
                {
                    _touchingThisStep.Add(hit);
                    isFirstTouch = !_touchingLastStep.Contains(hit);
                }
                else
                {
                    if (!_alreadyHit.Add(hit)) continue;
                    isFirstTouch = true;
                }

                Vector3 origin = _shape.bounds.center;
                Vector3 contactPoint = ClosestPointOn(hit, origin);
                Vector3 knockbackDir = contactPoint - origin;
                knockbackDir = knockbackDir.sqrMagnitude > 0.0001f ? knockbackDir.normalized : transform.forward;

                OnHit?.Invoke(new HitInfo
                {
                    HitCollider = hit,
                    HitPoint = contactPoint,
                    KnockbackDirection = knockbackDir,
                    DetectorName = _detectorName,
                    RehitOnReenter = _rehitOnReenter,
                    IsFirstTouch = isFirstTouch,
                });
            }

            if (_rehitOnReenter)
            {
                _touchingLastStep.Clear();
                _touchingLastStep.UnionWith(_touchingThisStep);
            }
        }

        /// <summary>
        /// 当たった相手の表面で、判定の中心にいちばん近い点。
        /// Collider.ClosestPoint は凹型の MeshCollider（Quick Destruction の壊れる前の本体・部屋の家具など）
        /// に使えずエラーになるため、そのときは当たり判定を囲む箱の上の点で代用する（向きの計算には十分）。
        /// </summary>
        private static Vector3 ClosestPointOn(Collider target, Vector3 point)
        {
            if (target is MeshCollider mesh && !mesh.convex) return target.bounds.ClosestPoint(point);
            return target.ClosestPoint(point);
        }

        /// <summary>
        /// Collider の形をそのまま使って、重なっている相手を集めます。
        /// スケールの掛かった状態でも見た目どおりの形になるよう、lossyScale を反映します。
        /// </summary>
        private int Overlap(Collider[] buffer)
        {
            switch (_shape)
            {
                case BoxCollider box:
                {
                    Vector3 center = box.transform.TransformPoint(box.center);
                    Vector3 halfExtents = Vector3.Scale(box.size * 0.5f, AbsScale(box.transform.lossyScale));
                    return Physics.OverlapBoxNonAlloc(center, halfExtents, buffer, box.transform.rotation, _targetLayer);
                }
                case SphereCollider sphere:
                {
                    Vector3 center = sphere.transform.TransformPoint(sphere.center);
                    Vector3 scale = AbsScale(sphere.transform.lossyScale);
                    float radius = sphere.radius * Mathf.Max(scale.x, Mathf.Max(scale.y, scale.z));
                    return Physics.OverlapSphereNonAlloc(center, radius, buffer, _targetLayer);
                }
                case CapsuleCollider capsule:
                {
                    GetCapsuleEnds(capsule, out Vector3 point0, out Vector3 point1, out float radius);
                    return Physics.OverlapCapsuleNonAlloc(point0, point1, radius, buffer, _targetLayer);
                }
                default:
                    // MeshCollider 等は重なり判定に使えない。形は3種から選ぶ
                    Debug.LogError($"[HitDetector] {name} の Collider（{_shape.GetType().Name}）は判定に使えない。" +
                                   "Box / Sphere / Capsule のいずれかにすること。", this);
                    enabled = false;
                    return 0;
            }
        }

        private static void GetCapsuleEnds(CapsuleCollider capsule, out Vector3 point0, out Vector3 point1, out float radius)
        {
            Transform t = capsule.transform;
            Vector3 scale = AbsScale(t.lossyScale);

            Vector3 axis;
            float radiusScale;
            float heightScale;

            switch (capsule.direction)
            {
                case 0: // X
                    axis = t.right;
                    radiusScale = Mathf.Max(scale.y, scale.z);
                    heightScale = scale.x;
                    break;
                case 2: // Z
                    axis = t.forward;
                    radiusScale = Mathf.Max(scale.x, scale.y);
                    heightScale = scale.z;
                    break;
                default: // Y
                    axis = t.up;
                    radiusScale = Mathf.Max(scale.x, scale.z);
                    heightScale = scale.y;
                    break;
            }

            radius = capsule.radius * radiusScale;

            // 高さが直径より小さいときは球になる
            float halfSegment = Mathf.Max(capsule.height * heightScale * 0.5f - radius, 0f);

            Vector3 center = t.TransformPoint(capsule.center);
            point0 = center + axis * halfSegment;
            point1 = center - axis * halfSegment;
        }

        private static Vector3 AbsScale(Vector3 scale)
            => new Vector3(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z));

        private void OnDrawGizmos()
        {
            if (_alwaysDrawGizmo) DrawShapeGizmo();
        }

        private void OnDrawGizmosSelected()
        {
            if (!_alwaysDrawGizmo) DrawShapeGizmo();
        }

        /// <summary>
        /// 判定の形を描く。Collider を無効化しているとUnity標準の枠線が出ないため、自前で描く。
        /// </summary>
        private void DrawShapeGizmo()
        {
            var shape = _shape != null ? _shape : GetComponent<Collider>();
            if (shape == null) return;

            Gizmos.color = IsActive ? new Color(1f, 0.2f, 0.2f, 0.9f) : new Color(1f, 0.9f, 0.2f, 0.4f);

            switch (shape)
            {
                case BoxCollider box:
                    Gizmos.matrix = Matrix4x4.TRS(box.transform.position, box.transform.rotation, box.transform.lossyScale);
                    Gizmos.DrawWireCube(box.center, box.size);
                    Gizmos.matrix = Matrix4x4.identity;
                    break;

                case SphereCollider sphere:
                {
                    Vector3 scale = AbsScale(sphere.transform.lossyScale);
                    float radius = sphere.radius * Mathf.Max(scale.x, Mathf.Max(scale.y, scale.z));
                    Gizmos.DrawWireSphere(sphere.transform.TransformPoint(sphere.center), radius);
                    break;
                }

                case CapsuleCollider capsule:
                {
                    GetCapsuleEnds(capsule, out Vector3 p0, out Vector3 p1, out float radius);
                    Gizmos.DrawWireSphere(p0, radius);
                    Gizmos.DrawWireSphere(p1, radius);
                    Gizmos.DrawLine(p0, p1);
                    break;
                }
            }
        }
    }
}
