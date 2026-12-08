using System.Collections.Generic;
using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// スキンメッシュの体に、部位（SkinnedMeshUvProbe が分けたボーンごとの範囲）ごとの当たり判定を付ける。
    ///
    /// 役割の違う2種類を、部位ごとに1つずつ持つ。役割はレイヤーで分ける。
    /// 　・体の当たり判定（FailuresBody）：プレイヤーや物とぶつかる。視線は当てない
    /// 　・視線の当たり判定（FailuresLook）：視線・レーザー等のレイを受けるだけで、何ともぶつからない。
    /// 　　箱の面に当たっても見た目の表面とずれるので、TryResolveRayHit で表面に置き換えて使う
    /// 何とぶつかるかは衝突マトリクス（Project Settings > Physics）だけで決めていて、コードでは絞らない。
    ///
    /// どちらもボーンの子に置くのでアニメーションに付いて動く。箱の大きさだけは、アニメーションの後に
    /// 部位の今の範囲へ合わせ直す（口の開閉のように、1本のボーンの動きだけでは決まらない所があるため）。
    /// 合わせ直すのは箱の数値だけで、メッシュの焼き直しは無い。
    ///
    /// 動くコライダーなので、部位ごとにキネマティックな Rigidbody を持たせている
    /// （静的コライダーのまま動かすと PhysX が毎回ツリーを作り直して重い）。
    /// </summary>
    [RequireComponent(typeof(SkinnedMeshUvProbe))]
    public class SkinnedBodyColliders : MonoBehaviour
    {
        private const string BodyLayerName = "FailuresBody";
        private const string LookLayerName = "FailuresLook";

        [Tooltip("体の当たり判定の箱を、部位の今の範囲の何倍にするか。" +
                 "箱の角は丸い腕や脚より外へ出るので、物が体から浮いて見えるなら小さくする")]
        [SerializeField, Range(0.5f, 1.2f)] private float _bodyColliderScale = 1f;

        [Tooltip("視線の当たり判定の箱に足す余白（m）。物理の更新とアニメーションの間に体が動いた分、" +
                 "箱が見た目より遅れても、先に視線用の箱に当たるようにする")]
        [SerializeField, Min(0f)] private float _lookMargin = 0.05f;

        private SkinnedMeshUvProbe _probe;
        private readonly List<GameObject> _parts = new List<GameObject>();
        private BoxCollider[] _bodyColliders;
        private BoxCollider[] _lookColliders;
        private Bounds[] _regionBounds;

        /// <summary>
        /// 部位は SkinnedMeshUvProbe の Awake で作られる。Awake 同士の順番は決まらないので Start で作る。
        /// </summary>
        private void Start()
        {
            _probe = GetComponent<SkinnedMeshUvProbe>();
            int bodyLayer = LayerMask.NameToLayer(BodyLayerName);
            int lookLayer = LayerMask.NameToLayer(LookLayerName);
            if (bodyLayer < 0 || lookLayer < 0)
            {
                Debug.LogError($"[SkinnedBodyColliders] レイヤー「{BodyLayerName}」「{LookLayerName}」が無いため、" +
                               "体の当たり判定を作れない。プレイヤーも物も体をすり抜け、視線も当たらない。", this);
                enabled = false;
                return;
            }

            int regionCount = _probe.RegionCount;
            if (regionCount == 0)
            {
                Debug.LogError("[SkinnedBodyColliders] 部位が1つも無いため、体の当たり判定を作れない。" +
                               "プレイヤーも物も体をすり抜け、視線も当たらない。SkinnedMeshUvProbe のエラーを確認すること。", this);
                enabled = false;
                return;
            }

            _bodyColliders = new BoxCollider[regionCount];
            _lookColliders = new BoxCollider[regionCount];
            _regionBounds = new Bounds[regionCount];
            for (int region = 0; region < regionCount; region++) CreatePart(region, bodyLayer, lookLayer);

            // 最初のフレームから形が入っているようにする（空の箱のままだと視線も物も当たらない）
            FitToCurrentPose();
        }

        /// <summary>
        /// 部位1つぶんの当たり判定を作る。レイヤーは GameObject 単位なので、体用と視線用で別の GameObject にする。
        /// </summary>
        private void CreatePart(int region, int bodyLayer, int lookLayer)
        {
            Transform bone = _probe.GetRegionBone(region);
            _bodyColliders[region] = CreateBox($"BodyCollider_{bone.name}", bone, bodyLayer);
            _lookColliders[region] = CreateBox($"LookCollider_{bone.name}", bone, lookLayer);
        }

        private BoxCollider CreateBox(string objectName, Transform bone, int layer)
        {
            var part = new GameObject(objectName) { layer = layer };
            part.transform.SetParent(bone, false);

            var body = part.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;

            _parts.Add(part);
            return part.AddComponent<BoxCollider>();
        }

        private void LateUpdate()
        {
            FitToCurrentPose();
        }

        /// <summary>箱を部位の今の範囲に合わせる。範囲はボーン基準なので、ボーンの子の箱にそのまま入れられる</summary>
        private void FitToCurrentPose()
        {
            _probe.CalculateRegionBounds(_regionBounds);

            for (int region = 0; region < _regionBounds.Length; region++)
            {
                Bounds bounds = _regionBounds[region];

                BoxCollider bodyCollider = _bodyColliders[region];
                bodyCollider.center = bounds.center;
                bodyCollider.size = bounds.size * _bodyColliderScale;

                // 余白はメートルで指定させているので、ボーンの縮尺（このリグは100倍）で割ってボーン基準に直す
                BoxCollider lookCollider = _lookColliders[region];
                Vector3 scale = lookCollider.transform.lossyScale;
                float boneScale = Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z));
                lookCollider.center = bounds.center;
                lookCollider.size = bounds.size + Vector3.one * (_lookMargin * 2f / Mathf.Max(boneScale, Mathf.Epsilon));
            }
        }

        private void OnDestroy()
        {
            foreach (var part in _parts)
            {
                if (part != null) Destroy(part);
            }
            _parts.Clear();
        }

        /// <summary>
        /// レイの当たりを、体の当たり判定の役割に合わせて直す。体以外への当たりはそのまま通す。
        /// 　・体用の当たり判定 → 捨てる（視線は当てない）
        /// 　・視線用の当たり判定 → 見た目の表面の位置・向き・距離に置き換える。表面に当たらなければ捨てる
        /// 　　（箱の隅の、体の無い所を通り抜けた場合。奥にある物へ視線を通す）
        /// </summary>
        /// <param name="ray">当たりを得たレイ</param>
        /// <param name="maxDistance">そのレイの長さ</param>
        /// <returns>当たりとして使ってよいか</returns>
        public static bool TryResolveRayHit(Ray ray, float maxDistance, ref RaycastHit hit)
        {
            int layer = hit.collider.gameObject.layer;
            if (layer == LayerMask.NameToLayer(BodyLayerName)) return false;
            if (layer != LayerMask.NameToLayer(LookLayerName)) return true;

            var owner = hit.collider.GetComponentInParent<SkinnedBodyColliders>();
            if (owner == null) return true;
            if (!owner._probe.TryRaycast(ray, maxDistance, out SkinnedMeshUvProbe.SurfaceHit surface)) return false;

            hit.point = surface.Point;
            hit.normal = surface.Normal;
            hit.distance = surface.Distance;
            return true;
        }

        /// <summary>
        /// 当たり判定が体の一部なら、体全体を囲む箱を返す。
        /// 部位ごとの箱だけでは体の大きさが分からない相手（ノレンバのよけ判定など）に使う。
        /// </summary>
        public static bool TryGetWholeBodyBounds(Collider collider, out Bounds bounds)
        {
            bounds = default;
            int layer = collider.gameObject.layer;
            if (layer != LayerMask.NameToLayer(BodyLayerName) && layer != LayerMask.NameToLayer(LookLayerName)) return false;

            var owner = collider.GetComponentInParent<SkinnedBodyColliders>();
            if (owner == null || owner._bodyColliders == null) return false;

            bounds = owner._bodyColliders[0].bounds;
            foreach (var bodyCollider in owner._bodyColliders) bounds.Encapsulate(bodyCollider.bounds);
            return true;
        }
    }
}
