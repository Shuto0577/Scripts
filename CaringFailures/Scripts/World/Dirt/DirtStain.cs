using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace CaringFailures
{
    /// <summary>
    /// 汚れのシミ1つ。DecalProjector・専用マテリアル・汚れマスクを所有する。
    ///
    /// このクラスが知っているのは 0～1 の残量までで、
    /// 部屋の汚れ量や道具の効果といったゲーム側の数値には一切触らない（DirtSystem の責務）。
    ///
    /// 生成は DirtSystem が行う。シーンやプレハブへ直接置く使い方は想定していない。
    /// </summary>
    [RequireComponent(typeof(DecalProjector))]
    public sealed class DirtStain : MonoBehaviour
    {
        /// <summary>
        /// Shader Graphs/Decal のプロパティ参照名。_BaseMap ではない。
        /// 間違えても警告は出ず、ただ汚れが映らないだけになるので注意。
        /// </summary>
        private static readonly int BaseMapId = Shader.PropertyToID("Base_Map");
        private static readonly int NormalBlendId = Shader.PropertyToID("Normal_Blend");

        /// <summary>残量を読み戻す間隔（秒）</summary>
        private const float SampleInterval = 0.2f;

        /// <summary>
        /// AsyncGPUReadback が使えない環境でのみ使う、消した量の概算係数。
        /// ブラシは縁がぼけているため、円の面積そのものではなくこの割合だけ消えたとみなす。
        /// </summary>
        private const float EstimatedBrushCoverage = 0.6f;

        /// <summary>同上。形状画像がデカール矩形のうちどれくらいを占めるかの概算</summary>
        private const float EstimatedSplatCoverage = 0.4f;

        private DecalProjector _projector;
        private Material _material;
        private RenderTexture _mask;
        private DirtMaskPainter _painter;
        private DirtCoverageSampler _sampler;
        private DirtProfile _profile;

        private float _remaining;
        private float _initialCoverage = -1f;
        private float _nextSampleTime;
        private bool _isSampleDue;

        /// <summary>
        /// 読み戻しの結果が返る頃にはシミが再利用されている可能性があるため、
        /// 有効化のたびに進めて結果の宛先を検証する。
        /// </summary>
        private int _generation;

        /// <summary>残量が変わったときに呼ばれる。第2引数は減った量（補正で増えた場合は負）</summary>
        public event System.Action<DirtStain, float> RemainingChanged;

        public bool IsActive { get; private set; }

        /// <summary>0（綺麗）～1（発生直後）</summary>
        public float Remaining => _remaining;

        public DirtProfile Profile => _profile;

        /// <summary>汚れマスク。デバッグ表示用</summary>
        public RenderTexture Mask => _mask;

        /// <summary>落としきったとみなせる状態か</summary>
        public bool IsClean => _profile != null && _remaining <= _profile.CleanThreshold;

        /// <summary>
        /// プール生成時に一度だけ呼ぶ。マテリアルはシミごとに複製する。
        ///
        /// URP の DecalProjector は uvScale/uvBias がシェーダー側で参照されておらず
        /// （ShaderPassDecal.hlsl の texCoord 計算で使われていない）、
        /// 1枚のアトラスをタイル分割して全シミでマテリアルを共有する構成が取れない。
        /// そのため、シミ1つにつきマテリアルとマスクを1つずつ持たせている。
        /// </summary>
        public void Setup(DirtMaskPainter painter, Material decalMaterialSource)
        {
            _projector = GetComponent<DecalProjector>();
            _painter = painter;

            if (SystemInfo.supportsAsyncGPUReadback)
            {
                _sampler = new DirtCoverageSampler();
            }
            else
            {
                Debug.LogError("[DirtStain] この環境は AsyncGPUReadback に非対応のため、" +
                               "汚れの残量を実測できない。概算で動作するが、擦った場所によっては" +
                               "見た目より早くシミが消える。");
            }

            _material = new Material(decalMaterialSource) { hideFlags = HideFlags.HideAndDontSave };
            _material.SetFloat(NormalBlendId, 0f); // 汚れの法線マップは未対応。中途半端に効かせない
            _projector.material = _material;

            // 面の上に中心を置き、前後へ均等に投影する。
            // pivot はワールド座標→UV の式にも効くため 0 で固定する
            _projector.pivot = Vector3.zero;

            gameObject.SetActive(false);
        }

        /// <summary>
        /// 指定した面にシミを出す。
        /// </summary>
        /// <param name="point">面上の位置</param>
        /// <param name="normal">面の法線</param>
        public void Activate(DirtProfile profile, Vector3 point, Vector3 normal)
        {
            _profile = profile;
            _generation++;
            _remaining = 1f;
            _initialCoverage = -1f;
            _nextSampleTime = 0f;
            _isSampleDue = true;
            IsActive = true;

            EnsureMask(profile.MaskResolution);

            float size = profile.PickSize();
            _projector.size = new Vector3(size, size, profile.ProjectionDepth);

            // 投影方向は面の内側へ。上方向は面に沿ってランダムに回し、同じ形状画像でも向きを散らす
            Vector3 reference = Mathf.Abs(normal.y) > 0.9f ? Vector3.right : Vector3.up;
            Vector3 tangent = Vector3.Cross(normal, reference).normalized;
            tangent = Quaternion.AngleAxis(Random.Range(0f, 360f), normal) * tangent;

            transform.SetPositionAndRotation(point, Quaternion.LookRotation(-normal, tangent));
            transform.localScale = Vector3.one; // ワールド座標→UV の式が崩れるため拡縮しない

            gameObject.SetActive(true);
            _painter.Stamp(_mask, profile.PickSplat(), profile.Tint);
        }

        public void Deactivate()
        {
            IsActive = false;
            _generation++;
            gameObject.SetActive(false);
        }

        /// <summary>
        /// ワールド座標のブラシでマスクを削る。
        ///
        /// ワールド座標からマスクUVへの変換式は、URP の decalToWorld の組み立て
        /// （localToWorld * X軸-90度回転 * Translate(pivot) * Scale(size)）と
        /// ShaderPassDecal.hlsl の texCoord = ds.xz + 0.5 から導出したもの。
        /// U は transform の右方向、V は上方向、投影は前方向（+Z）に対応する。
        /// </summary>
        /// <returns>このシミに効いたかどうか</returns>
        public bool Erase(Vector3 worldPoint, float radiusWorld, float strength)
        {
            if (!IsActive || IsClean) return false;

            // 投影範囲から奥行きで外れている面は、たまたま近くにあるだけの別の面なので触らない
            if (!TryGetMaskUv(worldPoint, radiusWorld, 0f, out Vector2 uv, out Vector2 radiusUv)) return false;

            _painter.Erase(_mask, uv, radiusUv, strength);
            _isSampleDue = true;

            if (_sampler == null) ApplyEstimatedErase(radiusUv, strength);
            return true;
        }

        /// <summary>
        /// 指定した位置を中心とする半径の範囲が、このシミに掛かっているか（世話対象が汚れに触れたかの判定用）。
        /// 奥行きは半径ぶん余裕を持たせる。足元の位置は NavMesh の面に乗っており、床から少し浮いているため。
        /// </summary>
        public bool IsTouchedBy(Vector3 worldPoint, float radiusWorld)
        {
            if (!IsActive || IsClean) return false;
            return TryGetMaskUv(worldPoint, radiusWorld, radiusWorld, out _, out _);
        }

        /// <summary>
        /// 世話対象が踏んで体を汚すか。IsTouchedBy（拭ける範囲＝四角い枠全体）と違い、
        /// 実際に汚れて見える範囲（枠の中心の円）に入っていて、かつ十分に残っているときだけ true。
        /// 枠の角や、ほとんど拭いた後の薄いシミで清潔度が下がると、見た目と数字が食い違うため。
        /// </summary>
        public bool IsSoiling(Vector3 worldPoint, float radiusWorld)
        {
            if (!IsActive || IsClean || _remaining <= _profile.ContactMinRemaining) return false;

            Vector3 size = _projector.size;
            Vector3 local = transform.InverseTransformPoint(worldPoint);

            // 奥行きは IsTouchedBy と同じく半径ぶん余裕を持たせる（足元は床から少し浮いている）
            if (Mathf.Abs(local.z) > size.z * 0.5f + radiusWorld) return false;

            float reach = size.x * _profile.ContactRadiusRatio + radiusWorld;
            return local.x * local.x + local.y * local.y <= reach * reach;
        }

        /// <summary>
        /// ワールド座標の円を、このシミのマスクUVへ変換する。円がシミの矩形に掛かっていなければ false。
        /// </summary>
        /// <param name="depthMarginWorld">投影の奥行きに足す余裕（メートル）</param>
        private bool TryGetMaskUv(Vector3 worldPoint, float radiusWorld, float depthMarginWorld,
            out Vector2 uv, out Vector2 radiusUv)
        {
            Vector3 size = _projector.size;
            Vector3 local = transform.InverseTransformPoint(worldPoint);

            uv = new Vector2(local.x / size.x + 0.5f, local.y / size.y + 0.5f);
            radiusUv = new Vector2(radiusWorld / size.x, radiusWorld / size.y);

            if (Mathf.Abs(local.z) > size.z * 0.5f + depthMarginWorld) return false;

            // 中心が矩形の外でも、半径が届いていれば縁に掛かる
            if (uv.x < -radiusUv.x || uv.x > 1f + radiusUv.x) return false;
            if (uv.y < -radiusUv.y || uv.y > 1f + radiusUv.y) return false;
            return true;
        }

        private void Update()
        {
            if (!IsActive || !_isSampleDue || _sampler == null) return;
            if (Time.time < _nextSampleTime || _sampler.IsRequesting) return;

            _nextSampleTime = Time.time + SampleInterval;
            _isSampleDue = false;
            _sampler.Request(_mask, _generation, OnCoverageSampled);
        }

        /// <summary>
        /// 読み戻した実測値を残量へ反映する。
        ///
        /// 形状画像はデカール矩形の一部しか塗らないため、実測の被覆率をそのまま残量にはできない。
        /// 発生直後の被覆率を 1 とみなして正規化する。
        /// </summary>
        private void OnCoverageSampled(int generation, float coverage)
        {
            if (generation != _generation || !IsActive) return;

            if (_initialCoverage < 0f)
            {
                _initialCoverage = coverage;

                if (_initialCoverage <= 0.0001f)
                {
                    Debug.LogError("[DirtStain] 形状画像のアルファが空のため、汚れが表示されない。" +
                                   "DirtProfile のスプラット画像のアルファチャンネルを確認すること。", this);
                    SetRemaining(0f);
                }
                return;
            }

            SetRemaining(Mathf.Clamp01(coverage / _initialCoverage));
        }

        private void SetRemaining(float value)
        {
            float removed = _remaining - value;
            if (Mathf.Approximately(removed, 0f)) return;

            _remaining = value;
            RemainingChanged?.Invoke(this, removed);
        }

        /// <summary>
        /// AsyncGPUReadback が使えない環境向けの概算。実測ではないため、
        /// すでに綺麗な場所を擦り続けると見た目より早く消える。
        /// </summary>
        private void ApplyEstimatedErase(Vector2 radiusUv, float strength)
        {
            float area = Mathf.PI * radiusUv.x * radiusUv.y * EstimatedBrushCoverage;
            SetRemaining(Mathf.Clamp01(_remaining - area * strength / EstimatedSplatCoverage));
        }

        private void EnsureMask(int resolution)
        {
            if (_mask != null && _mask.width == resolution) return;

            ReleaseMask();
            _mask = _painter.CreateMask(resolution);
            _material.SetTexture(BaseMapId, _mask);
        }

        private void ReleaseMask()
        {
            if (_mask == null) return;

            _mask.Release();
            Destroy(_mask);
            _mask = null;
        }

        private void OnDestroy()
        {
            ReleaseMask();
            if (_material != null) Destroy(_material);
        }
    }
}
