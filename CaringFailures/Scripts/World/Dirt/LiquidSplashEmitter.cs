using UnityEngine;
using UnityEngine.Assertions;
using UnityEngine.Rendering;

namespace CaringFailures
{
    /// <summary>
    /// 液体の粒を飛ばし、当たった面に汚れを作る。食べこぼしと排泄の飛び散りに使う。
    ///
    /// 粒は Rigidbody を使わず、自前の放物線積分と SphereCast で飛ばす。
    /// 小さくて速い球は Rigidbody だと壁をすり抜けやすく、
    /// Continuous 判定を有効にすると数が出せなくなるため。
    ///
    /// 粒は GameObject を作らず、構造体の配列として持って Graphics.RenderMesh で描く。
    /// 生成・破棄が無いのでプールの管理そのものが不要になる。
    /// </summary>
    public class LiquidSplashEmitter : MonoBehaviour
    {
        /// <summary>飛んでいる液体の粒1つ。GameObject を持たないため構造体で足りる</summary>
        private struct Droplet
        {
            public Vector3 Position;
            public Vector3 Velocity;
            public DirtProfile Profile;
            public float Age;
            public bool IsAlive;
        }

        [Header("Visual")]
        [Tooltip("液体の粒のマテリアル")]
        [SerializeField] private Material _dropletMaterial;

        [Tooltip("液体の粒のメッシュ。未設定なら組み込みの球を使う")]
        [SerializeField] private Mesh _dropletMesh;

        [Tooltip("液体の粒の見た目の直径（メートル）")]
        [SerializeField] private float _dropletDiameter = 0.05f;

        [Header("Flight")]
        [Tooltip("飛び出す速さの下限（m/s）")]
        [SerializeField] private float _speedMin = 1.5f;
        [Tooltip("飛び出す速さの上限（m/s）")]
        [SerializeField] private float _speedMax = 3.5f;

        [Tooltip("飛び出す向きのばらつき（度）。基準方向からこの角度までの円錐内へ散る")]
        [SerializeField] private float _spreadAngle = 65f;

        [Tooltip("重力の効き具合。小さくすると遠くまで飛ぶ")]
        [SerializeField] private float _gravityScale = 1f;

        [Tooltip("当たり判定の半径。見た目より小さめにすると面に食い込んで見えない")]
        [SerializeField] private float _collisionRadius = 0.02f;

        [Tooltip("どこにも当たらなかった粒を消すまでの時間（秒）")]
        [SerializeField] private float _maxLifetime = 4f;

        [Header("Pool")]
        [Tooltip("同時に飛べる粒の数。超えたぶんは出さない")]
        [SerializeField] private int _maxDroplets = 64;

        /// <summary>1ステップで同時に拾う当たりの数。粒の1ステップは短いので、これで十分</summary>
        private const int HitBufferSize = 8;

        private Droplet[] _droplets;
        private readonly RaycastHit[] _hitBuffer = new RaycastHit[HitBufferSize];
        private RenderParams _renderParams;
        private bool _warnedNoDirtSystem;

        private void Awake()
        {
            Assert.IsNotNull(_dropletMaterial, "[LiquidSplashEmitter] 液体のマテリアルが未設定のため、飛沫が見えない。");

            if (_dropletMesh == null) _dropletMesh = CreateBuiltinSphereMesh();

            _droplets = new Droplet[Mathf.Max(1, _maxDroplets)];
            _renderParams = new RenderParams(_dropletMaterial)
            {
                layer = gameObject.layer,
                shadowCastingMode = ShadowCastingMode.Off,
                receiveShadows = false
            };
        }

        /// <summary>
        /// 液体を飛ばす。
        /// </summary>
        /// <param name="origin">飛び出す位置</param>
        /// <param name="axis">飛び出す基準方向。真上を渡すと放物線を描いて周囲へ散る</param>
        /// <param name="count">飛ばす数</param>
        /// <param name="profile">着弾点に作る汚れの種別。null なら DirtSystem の既定を使う</param>
        public void Emit(Vector3 origin, Vector3 axis, int count, DirtProfile profile)
        {
            for (int i = 0; i < count; i++)
            {
                int slot = FindFreeSlot();
                if (slot < 0) return; // 上限。飛んでいる粒を潰すより出さない方が自然に見える

                _droplets[slot] = new Droplet
                {
                    Position = origin,
                    Velocity = RandomInCone(axis.normalized, _spreadAngle) * Random.Range(_speedMin, _speedMax),
                    Profile = profile,
                    Age = 0f,
                    IsAlive = true
                };
            }
        }

        private void Update()
        {
            float deltaTime = Time.deltaTime;
            LayerMask surfaceLayers = ResolveSurfaceLayers();

            for (int i = 0; i < _droplets.Length; i++)
            {
                if (!_droplets[i].IsAlive) continue;
                AdvanceDroplet(ref _droplets[i], deltaTime, surfaceLayers);
            }

            RenderDroplets();
        }

        private void AdvanceDroplet(ref Droplet droplet, float deltaTime, LayerMask surfaceLayers)
        {
            droplet.Age += deltaTime;
            if (droplet.Age > _maxLifetime)
            {
                droplet.IsAlive = false;
                return;
            }

            droplet.Velocity += Physics.gravity * (_gravityScale * deltaTime);

            Vector3 step = droplet.Velocity * deltaTime;
            float distance = step.magnitude;
            if (distance <= 0f) return;

            if (TryFindHit(droplet.Position, step / distance, distance, surfaceLayers, out RaycastHit hit))
            {
                // 拭ける面（RoomDirtSurface 配下）以外に当たった液滴は、シミを残さず消える。
                // 拭けない物や動く物にシミを作ると、その物が動いた後に空中へ残って永久に拭けなくなる
                if (hit.collider.GetComponentInParent<RoomDirtSurface>() != null)
                {
                    DirtSystem.Instance.SpawnStain(hit.point, hit.normal, droplet.Profile);
                }

                droplet.IsAlive = false;
                return;
            }

            droplet.Position += step;
        }

        /// <summary>
        /// 進行方向で最初に当たる物を探す。発生源の世話対象自身は無視して、体の向こうにある床まで届かせる
        /// （口や尻は体のすぐそばなので、無視しないと自分の体にシミが付く）。
        /// </summary>
        private bool TryFindHit(Vector3 origin, Vector3 direction, float distance, LayerMask surfaceLayers,
            out RaycastHit nearest)
        {
            int count = Physics.SphereCastNonAlloc(origin, _collisionRadius, direction, _hitBuffer, distance,
                surfaceLayers, QueryTriggerInteraction.Ignore);

            nearest = default;
            bool found = false;
            for (int i = 0; i < count; i++)
            {
                RaycastHit candidate = _hitBuffer[i];
                if (candidate.collider.transform.IsChildOf(transform)) continue;
                if (found && candidate.distance >= nearest.distance) continue;

                nearest = candidate;
                found = true;
            }
            return found;
        }

        private void RenderDroplets()
        {
            Vector3 scale = Vector3.one * _dropletDiameter;

            for (int i = 0; i < _droplets.Length; i++)
            {
                if (!_droplets[i].IsAlive) continue;

                Graphics.RenderMesh(_renderParams, _dropletMesh, 0,
                    Matrix4x4.TRS(_droplets[i].Position, Quaternion.identity, scale));
            }
        }

        /// <summary>
        /// 液体が当たる面は、汚れが貼り付ける面と同じでなければならない。
        /// 二重に設定できるようにすると片方だけ直し忘れて無言で噛み合わなくなるため、
        /// DirtSystem の設定をそのまま使う。
        /// </summary>
        private LayerMask ResolveSurfaceLayers()
        {
            if (DirtSystem.Instance != null) return DirtSystem.Instance.SurfaceLayers;

            if (!_warnedNoDirtSystem)
            {
                _warnedNoDirtSystem = true;
                Debug.LogError("[LiquidSplashEmitter] シーンに DirtSystem が無いため、飛沫が汚れにならない。", this);
            }
            return 0;
        }

        private int FindFreeSlot()
        {
            for (int i = 0; i < _droplets.Length; i++)
            {
                if (!_droplets[i].IsAlive) return i;
            }
            return -1;
        }

        /// <summary>基準方向を中心とした円錐の内側へ、ランダムな向きを1つ返す。</summary>
        private static Vector3 RandomInCone(Vector3 axis, float halfAngleDegrees)
        {
            Vector3 reference = Mathf.Abs(axis.y) > 0.9f ? Vector3.right : Vector3.up;
            Vector3 perpendicular = Vector3.Cross(axis, reference).normalized;

            Vector3 tilted = Quaternion.AngleAxis(Random.Range(0f, halfAngleDegrees), perpendicular) * axis;
            return Quaternion.AngleAxis(Random.Range(0f, 360f), axis) * tilted;
        }

        /// <summary>
        /// 組み込みの球メッシュを取り出す。プリミティブが参照しているのは共有アセットなので、
        /// 一時的に作った GameObject を消してもメッシュは残る。
        /// </summary>
        private static Mesh CreateBuiltinSphereMesh()
        {
            var temporary = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Mesh mesh = temporary.GetComponent<MeshFilter>().sharedMesh;
            Destroy(temporary);
            return mesh;
        }

        private void OnValidate()
        {
            _speedMin = Mathf.Max(0f, _speedMin);
            _speedMax = Mathf.Max(_speedMin, _speedMax);
            _spreadAngle = Mathf.Clamp(_spreadAngle, 0f, 180f);
            _collisionRadius = Mathf.Max(0.001f, _collisionRadius);
            _maxLifetime = Mathf.Max(0.1f, _maxLifetime);
            _maxDroplets = Mathf.Max(1, _maxDroplets);
        }
    }
}
