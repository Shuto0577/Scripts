using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// シールドのレンズ（球面の一部）のメッシュを作り、同じ物の MeshFilter に入れる。
    /// 球の中心はこの物の位置で、+Z 方向にレンズが張られる（+Z の頂点が着弾点）。
    ///
    /// 編集中も形が見えるよう ExecuteAlways で作る。メッシュは保存しない（毎回ここで作り直す）。
    /// 着弾点から粒を出す ParticleSystem を登録しておくと、半径を変えたときに出す位置も頂点へ合わせる。
    /// </summary>
    [ExecuteAlways]
    [RequireComponent(typeof(MeshFilter))]
    public class ShieldLensShape : MonoBehaviour
    {
        // 曲面の分割数。大きく映っても縁がカクつかない程度
        private const int Rings = 24;
        private const int Segments = 64;

        [Tooltip("球の中心（当たった瞬間のプレイヤーの目の位置）からレンズまでの距離(m)")]
        [SerializeField, Min(0.05f)] private float _radius = 0.9f;
        [Tooltip("レンズの正面（+Z）から縁までの角度（度）")]
        [SerializeField, Range(10f, 85f)] private float _coverAngle = 55f;
        [Tooltip("着弾点（レンズの頂点）から粒を出す ParticleSystem。Shape の Position の Z を半径に合わせる")]
        [SerializeField] private ParticleSystem[] _apexEmitters = new ParticleSystem[0];

        private MeshFilter _filter;
        private Mesh _mesh;
        private bool _dirty;

        public float Radius => _radius;
        public float CoverAngle => _coverAngle;

        private void OnEnable()
        {
            _filter = GetComponent<MeshFilter>();
            Rebuild();
        }

        private void OnDisable() => DestroyMesh();

        // OnValidate 中にメッシュを差し替えると警告が出るため、次の Update で作り直す
        private void OnValidate() => _dirty = true;

        private void Update()
        {
            if (_dirty) Rebuild();
        }

        private void Rebuild()
        {
            _dirty = false;
            DestroyMesh();

            _mesh = SphericalCapMesh.Build(_radius, _coverAngle, Rings, Segments);
            _mesh.hideFlags = HideFlags.DontSave;
            _filter.sharedMesh = _mesh;

            foreach (var emitter in _apexEmitters)
            {
                if (emitter == null) continue;
                var shape = emitter.shape;
                shape.position = new Vector3(0f, 0f, _radius);
            }
        }

        private void DestroyMesh()
        {
            if (_mesh == null) return;
            if (Application.isPlaying) Destroy(_mesh);
            else DestroyImmediate(_mesh);
            _mesh = null;
        }
    }
}
