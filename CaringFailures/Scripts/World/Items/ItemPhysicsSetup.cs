using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace CaringFailures
{
    /// <summary>
    /// アイテムの物理的な振る舞いを決める単一の窓口。
    /// ItemPhysicsBehavior の選択に応じて Rigidbody / Constraints / HingeJoint を構成する。
    ///
    /// 「アイテムごとにRigidbodyを付けて個別に設定する」のではなく、必要な物理挙動を
    /// 4種の区分から選ぶ形にしている。区分ごとの設定が1か所に集まるため、
    /// 「なぜこのアイテムは転がらないのか」をInspectorの1項目で説明できる。
    ///
    /// 拾って捨てた後の物理復帰（HeldItemMount.DetachToWorld）もここを経由するため、
    /// Drop後に設定が失われて意図せず転がり出すことがない。
    /// </summary>
    // 実行順を Quick Destruction（DestructibleRoot、既定の0）より後にしている。
    // DestructibleRoot は Awake で、動く本体には使えない凹型の当たり判定を切って凸型に切り替える。
    // それより先に本体を動く物にすると、凹型が残ったまま PhysX が重さを計算できずエラーになる
    // （computeMassAndInertia: Dynamic actor with illegal collision shapes）。
    [DefaultExecutionOrder(100)]
    [DisallowMultipleComponent]
    public class ItemPhysicsSetup : MonoBehaviour

    {
        [SerializeField] private ItemPhysicsBehavior _behavior = ItemPhysicsBehavior.Static;

        [Header("材質と重さ（Staticでも適用。ぶつかった物の跳ね返りに効く）")]
        [Tooltip("跳ね返り・摩擦の基準。値は Assets/Resources/PhysicsMaterialTable.asset で材質ごとに決める")]
        [SerializeField] private PhysicalMaterialKind _material = PhysicalMaterialKind.Plastic;

        [Tooltip("現実の重さ（kg）。基準はプレイヤー60kg。重いほど跳ねにくくなる。" +
                 "目安は Docs/物理（重さ・跳ね返り）の基準.md")]
        [SerializeField, Min(0.001f)] private float _mass = 1f;

        [Header("共通設定（Static以外で適用）")]
        [Tooltip("補間。物理更新のタイミングと描画のズレによるカクつきを防ぐ")]
        [SerializeField] private bool _interpolate = true;
        [Tooltip("小さく速く動く物（ボール等）が薄い壁をすり抜けるのを防ぐ")]
        [SerializeField] private bool _continuousCollision = false;
        [Tooltip("移動の減衰。大きいほど滑ったり飛んだりした後すぐ止まる")]
        [SerializeField] private float _linearDamping = 0.5f;
        [Tooltip("回転の減衰（転がりにくさ）。大きいほどすぐ転がり止まる。ボールのように転がってほしい物は小さくする")]
        [SerializeField] private float _angularDamping = 3f;
        [Tooltip("出せる速さの上限（m/s）。薬などの軽い物はプレイヤー（60kg）と壁に挟まると" +
                 "桁違いの速さで弾かれるため抑える")]
        [SerializeField] private float _maxSpeed = 8f;

        [Header("Swinging設定（HingeJoint。サンドバッグ等）")]
        [Tooltip("揺動の軸となる吊り下げ点。未設定ならこのオブジェクトのコライダー上端を自動使用")]
        [SerializeField] private Transform _pivotPoint;
        [SerializeField] private float _swingSpring = 15f;
        [SerializeField] private float _swingDamper = 5f;
        [SerializeField] private float _swingLimitDegrees = 30f;

        /// <summary>この物の重さ（kg）。壊れたときの破片の重さの元にもなる</summary>
        public float Mass => _mass;

        /// <summary>物理で動く物か（Static 以外）。Quick Destruction の本体の扱いを合わせるのに使う</summary>
        public bool MovesWithPhysics => EffectiveBehavior != ItemPhysicsBehavior.Static;

        /// <summary>
        /// 実際に使う区分。NavMeshAgent で動く物（ノレンバ等）は、何が選ばれていても Static として扱う。
        /// 物理で動く Rigidbody と NavMeshAgent を併用すると、毎フレーム「Agent が動かす→物理が押し戻す」の
        /// 位置の奪い合いになり、小刻みに止まったり位置が飛んだりする（ガクガク震える）。
        /// </summary>
        private ItemPhysicsBehavior EffectiveBehavior
        {
            get
            {
                if (_behavior == ItemPhysicsBehavior.Static || GetComponent<NavMeshAgent>() == null)
                    return _behavior;

                if (!_reportedAgentOverride)
                {
                    _reportedAgentOverride = true;

                    Debug.LogWarning($"[ItemPhysicsSetup] {name} は NavMeshAgent で動くため、区分 {_behavior} ではなく Static として扱う" +
                                     "（物理で動かすと Agent と位置を奪い合ってガクガクする）。Inspector の区分を Static にすること。", this);
                }
                return ItemPhysicsBehavior.Static;
            }
        }

        private bool _reportedAgentOverride;

        private void Awake()
        {
            if (GetComponentInChildren<Collider>(true) == null)
            {

                Debug.LogWarning($"[ItemPhysicsSetup] {name} にColliderが無いため物理的に何も起きない。" +
                                 "Rigidbodyだけでは衝突しない点に注意。", this);
            }

            Apply();
        }

        /// <summary>
        /// 設定を適用する。捨てた直後の物理復帰でも呼ばれるため、何度呼んでも同じ結果になる。
        /// </summary>
        public void Apply()
        {
            ApplySurfaceMaterial();

            var rb = GetComponent<Rigidbody>();

            switch (EffectiveBehavior)
            {
                case ItemPhysicsBehavior.Static:
                    if (rb != null)
                    {
                        rb.isKinematic = true;
                        // 動かないので補間は不要。持ち運び後に呼ばれても同じ状態へ戻るよう明示する
                        rb.interpolation = RigidbodyInterpolation.None;
                    }
                    break;

                case ItemPhysicsBehavior.RollFree:
                    rb = ConfigureDynamic(rb);
                    rb.constraints = RigidbodyConstraints.None;
                    break;

                case ItemPhysicsBehavior.KnockbackOnly:
                    rb = ConfigureDynamic(rb);
                    rb.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;
                    break;

                case ItemPhysicsBehavior.Swinging:
                    rb = ConfigureDynamic(rb);
                    rb.constraints = RigidbodyConstraints.None; // 回転はHingeJoint側で制御する
                    SetupSwinging();
                    break;
            }
        }

        /// <summary>
        /// 手に持つ・インベントリへ格納する間、物理を止める。
        ///
        /// 補間（Interpolation）を切ることが重要である。補間が有効なまま
        /// 動く親（手ボーン）の子にすると、物理側が毎フレーム古い姿勢をTransformへ書き戻すため、
        /// 移動するほどアイテムが手から離れていく。
        /// </summary>
        public static void SuspendForCarry(GameObject instance)
        {
            if (instance == null) return;

            // 既に止めている物（持ったままインベントリへしまう等）を二重に止めると、
            // 「止める前の状態」が全部切れた状態で上書きされてしまう
            if (!CarryStates.ContainsKey(instance)) CarryStates[instance] = CarryState.Capture(instance);

            foreach (var col in instance.GetComponentsInChildren<Collider>(true))
                col.enabled = false;

            foreach (var rb in instance.GetComponentsInChildren<Rigidbody>(true))
            {
                rb.interpolation = RigidbodyInterpolation.None;
                rb.isKinematic = true;
                rb.detectCollisions = false;
            }
        }

        /// <summary>
        /// 手放した際に物理を復帰させる。ItemPhysicsSetup があればその設定を適用し、
        /// 無いアイテムは「転がる物」として最低限の設定へ戻す。
        /// 速度は与えないため、その場にそっと置かれる。
        ///
        /// 当たり判定は「持つ前に有効だった物」だけを戻す。全部を有効にすると、Quick Destruction が
        /// 意図して切っている物（動く本体には使えない凹型の当たり判定、まだ動いていない破片の当たり判定）まで
        /// 有効になり、凹型＋動く Rigidbody のエラーで当たり判定ごと無効化されていた。
        /// </summary>
        public static void RestoreAfterCarry(GameObject instance)
        {
            if (instance == null) return;

            var setup = instance.GetComponent<ItemPhysicsSetup>();
            bool hasState = CarryStates.TryGetValue(instance, out var state);
            CarryStates.Remove(instance);

            if (hasState)
            {
                state.RestoreColliders();
            }
            else
            {

                Debug.LogWarning($"[ItemPhysicsSetup] {instance.name} は持つ前の状態が記録されていないため、" +
                                 "当たり判定をすべて有効に戻す。", instance);
                foreach (var col in instance.GetComponentsInChildren<Collider>(true))
                    col.enabled = true;
            }

            if (setup != null) setup.Apply();

            Rigidbody rootBody = instance.GetComponent<Rigidbody>();
            foreach (var rb in instance.GetComponentsInChildren<Rigidbody>(true))
            {
                // 本体の扱いは Apply が決める。子の Rigidbody（破片など）は持つ前の状態へ戻す
                if (rb != rootBody && hasState) rb.isKinematic = state.WasKinematic(rb);
                else if (setup == null)
                {
                    rb.isKinematic = false;
                    rb.interpolation = RigidbodyInterpolation.Interpolate;
                }

                rb.detectCollisions = true;

                if (rb.isKinematic) continue;
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
            }
        }

        /// <summary>持っている間の物の、持つ前の物理の状態。置いたときに戻すために覚えておく</summary>
        private static readonly Dictionary<GameObject, CarryState> CarryStates = new Dictionary<GameObject, CarryState>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetCarryStates() => CarryStates.Clear();

        private sealed class CarryState
        {
            private readonly List<Collider> _enabledColliders = new List<Collider>();
            private readonly Dictionary<Rigidbody, bool> _kinematic = new Dictionary<Rigidbody, bool>();

            public static CarryState Capture(GameObject instance)
            {
                var state = new CarryState();
                foreach (var col in instance.GetComponentsInChildren<Collider>(true))
                {
                    if (col.enabled) state._enabledColliders.Add(col);
                }
                foreach (var rb in instance.GetComponentsInChildren<Rigidbody>(true))
                    state._kinematic[rb] = rb.isKinematic;
                return state;
            }

            public void RestoreColliders()
            {
                foreach (var col in _enabledColliders)
                {
                    if (col != null) col.enabled = true;
                }
            }

            public bool WasKinematic(Rigidbody body) => !_kinematic.TryGetValue(body, out bool kinematic) || kinematic;
        }

        /// <summary>
        /// 材質と重さから作った物理素材を、子を含む全コライダーへ付ける。
        ///
        /// Quick Destruction の破片のコライダーも子に含まれる。破片は素材が付いていればそれを使い続けるため、
        /// 壊れた後の破片も元の物と同じ材質で跳ねる。
        /// </summary>
        private void ApplySurfaceMaterial()
        {
            var table = PhysicsMaterialTable.Instance;
            if (table == null) return;

            var material = table.GetMaterial(_material, _mass);
            foreach (var col in GetComponentsInChildren<Collider>(true))
            {
                if (!col.isTrigger) col.sharedMaterial = material;
            }
        }

        private Rigidbody ConfigureDynamic(Rigidbody rb)
        {
            if (rb == null) rb = gameObject.AddComponent<Rigidbody>();

            rb.isKinematic = false;
            rb.mass = _mass;
            // 減衰が無いと、置いただけ・プレイヤーが触れただけの道具がいつまでも転がり続ける
            rb.linearDamping = _linearDamping;
            rb.angularDamping = _angularDamping;
            rb.maxLinearVelocity = _maxSpeed;
            rb.interpolation = _interpolate ? RigidbodyInterpolation.Interpolate : RigidbodyInterpolation.None;
            rb.collisionDetectionMode = _continuousCollision
                ? CollisionDetectionMode.ContinuousDynamic
                : CollisionDetectionMode.Discrete;
            return rb;
        }

        /// <summary>
        /// HingeJointの揺動軸を、このオブジェクトの「現在の」ワールド位置に合わせて構成する。
        ///
        /// connectedBody が未設定の HingeJoint は、揺動の中心をワールド空間の固定点として保持する。
        /// この固定点（connectedAnchor）は autoConfigureConnectedAnchor に任せると、
        /// 「いつ計算されたか」が不定（初回有効化時のまま更新されないことがある）。
        /// 持ち運んで別の場所に置いた後にこのメソッドを呼んでも、揺動中心が「持つ前に
        /// 置いてあった場所」に残ったままになり、置いた瞬間そこへ引き戻される見た目になる。
        ///
        /// そのため autoConfigureConnectedAnchor を切り、anchor のワールド位置を毎回
        /// 明示的に connectedAnchor へ書き込む。これにより、呼び出した時点の位置が
        /// 常に新しい揺動中心になる。
        /// </summary>
        private void SetupSwinging()
        {
            var hinge = GetComponent<HingeJoint>();
            if (hinge == null) hinge = gameObject.AddComponent<HingeJoint>();

            hinge.axis = Vector3.forward;
            hinge.anchor = _pivotPoint != null
                ? transform.InverseTransformPoint(_pivotPoint.position)
                : Vector3.up * (GetComponent<Collider>()?.bounds.extents.y ?? 1f);

            hinge.connectedBody = null;
            hinge.autoConfigureConnectedAnchor = false;
            hinge.connectedAnchor = transform.TransformPoint(hinge.anchor);

            hinge.useSpring = true;
            var spring = hinge.spring;
            spring.spring = _swingSpring;
            spring.damper = _swingDamper;
            spring.targetPosition = 0f;
            hinge.spring = spring;

            hinge.useLimits = true;
            var limits = hinge.limits;
            limits.min = -_swingLimitDegrees;
            limits.max = _swingLimitDegrees;
            hinge.limits = limits;
        }
    }
}
