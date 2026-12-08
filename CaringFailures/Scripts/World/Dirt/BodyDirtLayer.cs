using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.Assertions;

namespace CaringFailures
{
    /// <summary>
    /// 世話対象の体に付く汚れ。UV空間のマスクをボディマテリアルへ差し込み、
    /// アニメーションしても汚れが滑らないようにする。
    ///
    /// マスクは URP Lit の Detail Mask として渡す。専用のシェーダーを書かずに済み、
    /// 既存のボディマテリアル（法線マップ等）の見た目を壊さない。
    /// Detail Albedo は 0.5 が「変化なし」の乗算合成なので、暗い模様ほど汚れて見える。
    ///
    /// 清潔度との関係は一方通行にしている。
    /// 　・清潔度が下がったぶんだけ汚れを増やす
    /// 　・擦って落としたぶんだけ清潔度を戻す
    /// 清潔度が上がったときに汚れを勝手に消すと、擦る意味が無くなるため何もしない。
    /// </summary>
    public class BodyDirtLayer : MonoBehaviour
    {
        private const string DetailKeyword = "_DETAIL_SCALED";
        private const string DetailMaskName = "_DetailMask";
        private const string DetailAlbedoName = "_DetailAlbedoMap";
        private const string DetailNormalName = "_DetailNormalMap";
        private const string DetailAlbedoScaleName = "_DetailAlbedoMapScale";
        private const string BaseMapName = "_BaseMap";

        /// <summary>汚れの残量を読み戻す間隔（秒）</summary>
        private const float SampleInterval = 0.2f;

        /// <summary>落としきった汚れの消し残しを一掃するときの、半径の余裕と縁の立ち具合</summary>
        private const float ResidueEraseMargin = 1.25f;
        private const float ResidueEraseHardness = 0.9f;

        [Header("References")]
        [Tooltip("汚れを表示するスキンメッシュ")]
        [SerializeField] private SkinnedMeshRenderer _bodyRenderer;

        [Tooltip("洗浄位置のUVを取得するプローブ")]
        [SerializeField] private SkinnedMeshUvProbe _uvProbe;

        [Tooltip("清潔度を読み書きする対象")]
        [SerializeField] private CaringTargetParameters _parameters;

        [Tooltip("体の汚れの設定")]
        [SerializeField] private BodyDirtProfile _profile;

        [Tooltip("汚れマスクへの書き込みに使うシェーダー（CaringFailures/DirtMaskPaint）")]
        [SerializeField] private Shader _maskPaintShader;

        [Header("Materials")]
        [Tooltip("汚れを乗せるマテリアルの番号。体だけを汚したい場合は目や歯の番号を含めないこと")]
        [SerializeField] private int[] _dirtMaterialIndices = { 0 };

        private readonly List<BodyDirtSpot> _spots = new List<BodyDirtSpot>();

        private DirtMaskPainter _painter;
        private DirtCoverageSampler _sampler;
        private RenderTexture _mask;
        private BaseCaringTargetBehaviour _behaviour;
        private CaringToolData _lastTool;

        /// <summary>ベースマップのタイリング。マスクも同じ変換を受けて samplingされるため合わせる</summary>
        private Vector2 _baseMapScale = Vector2.one;
        private Vector2 _baseMapOffset = Vector2.zero;

        private int _lastOwedSpotCount;
        private int _sampleCursor;
        private int _spotGenerationCounter;
        private float _nextSampleTime;

        /// <summary>体に汚れが出ているか</summary>
        public bool HasDirt => _spots.Count > 0;

        /// <summary>今出ている汚れの数</summary>
        public int SpotCount => _spots.Count;

        /// <summary>汚れマスク。デバッグ表示用</summary>
        public RenderTexture Mask => _mask;

        /// <summary>今出ている汚れの残量を順に返す。デバッグ表示用</summary>
        public float GetSpotRemaining(int index) => _spots[index].Remaining;

        private void Awake()
        {
            Assert.IsNotNull(_bodyRenderer, "[BodyDirtLayer] スキンメッシュが未設定のため、体の汚れを表示できない。");
            Assert.IsNotNull(_uvProbe, "[BodyDirtLayer] UVプローブが未設定のため、体を洗えない。");
            Assert.IsNotNull(_parameters, "[BodyDirtLayer] パラメータが未設定のため、清潔度に反映できない。");
            Assert.IsNotNull(_profile, "[BodyDirtLayer] BodyDirtProfile が未設定のため、体の汚れを表示できない。");
            Assert.IsNotNull(_maskPaintShader, "[BodyDirtLayer] マスク書き込み用シェーダーが未設定。");

            _behaviour = GetComponentInParent<BaseCaringTargetBehaviour>();
            _painter = new DirtMaskPainter(_maskPaintShader);
            _sampler = new DirtCoverageSampler();

            _mask = _painter.CreateMask(_profile.MaskResolution);
            _painter.Clear(_mask);

            ApplyMaskToMaterials();

            // 部分読み戻しの行順は環境によって変わるため、使う前に実測しておく
            DirtMaskOrientation.Calibrate(_painter);
        }

        private void OnDestroy()
        {
            if (_mask != null)
            {
                _mask.Release();
                Destroy(_mask);
                _mask = null;
            }
            _painter?.Dispose();
        }

        private void Update()
        {
            AddSpotsForLostCleanliness();
            SampleNextSpot();
        }

        /// <summary>
        /// スポンジで擦る。
        /// </summary>
        /// <param name="ray">視線。体のどこに当たったかでUVを決める</param>
        /// <param name="strength">今回の呼び出しで落とす濃さ。継続してなぞる場合は Time.deltaTime を掛けて渡す</param>
        /// <returns>体に当たって実際に擦れたか</returns>
        public bool Scrub(Ray ray, float maxDistance, float strength, CaringToolData tool)
        {
            if (!_uvProbe.TryRaycast(ray, maxDistance, out SkinnedMeshUvProbe.SurfaceHit surface)) return false;

            Vector2 uv = surface.Uv * _baseMapScale + _baseMapOffset;
            float radius = _profile.BrushRadiusUv;

            // 汚れの有無にかかわらず消す。落としきった判定の閾値ぶん残ったアルファも、
            // ここで拭えるようにしておかないと薄い汚れが永久に残る
            _painter.Erase(_mask, uv, new Vector2(radius, radius), strength);
            _lastTool = tool;

            MarkTouchedSpots(uv, radius);
            return true;
        }

        /// <summary>
        /// 清潔度が下がったぶんだけ汚れを増やす。
        /// 上がったときに減らさないのは、擦って清潔度が戻るたびに汚れが自然消滅してしまうため。
        /// </summary>
        private void AddSpotsForLostCleanliness()
        {
            float cleanliness = _parameters.GetParameter(ParameterType.Cleanliness);
            float dirtiness = 1f - cleanliness / CaringTargetParameters.MaxValue;
            int owed = Mathf.Clamp(Mathf.FloorToInt(dirtiness * _profile.MaxSpots), 0, _profile.MaxSpots);

            if (owed > _lastOwedSpotCount)
            {
                int toAdd = owed - _lastOwedSpotCount;
                for (int i = 0; i < toAdd && _spots.Count < _profile.MaxSpots; i++) AddSpot();
            }

            _lastOwedSpotCount = owed;
        }

        /// <summary>
        /// 体の汚れを1つ増やす。
        /// 通常は清潔度の低下に合わせて自動で増えるが、外から直接汚したい場合に使う。
        /// </summary>
        public void AddDirtSpot()
        {
            if (_spots.Count >= _profile.MaxSpots) return;
            AddSpot();
        }

        /// <summary>体の汚れをすべて消す。日をまたぐ際のリセットやデバッグに使う。</summary>
        public void ClearAllDirt()
        {
            for (int i = _spots.Count - 1; i >= 0; i--) RemoveSpot(_spots[i], cleanedByTool: false);

            _painter.Clear(_mask);

            // _lastOwedSpotCount は据え置く。0 に戻すと、清潔度が低いままの場合に
            // 次のフレームで同じ数の汚れが生え直してしまう
        }

        private void AddSpot()
        {
            float radius = _profile.PickRadiusUv();

            var spot = new BodyDirtSpot
            {
                CenterUv = _profile.PickSpotUv(),
                RadiusUv = new Vector2(radius, radius),
                Rotation = Random.Range(0f, 360f),
                Splat = _profile.PickSplat(),
                Generation = ++_spotGenerationCounter
            };

            _spots.Add(spot);
            FadeInSpotAsync(spot, this.GetCancellationTokenOnDestroy()).Forget();
        }

        /// <summary>
        /// 汚れをフェードインさせる。
        /// 毎フレームの増分をマスクへ加算するだけでよく、前フレームぶんを消す必要はない
        /// （加算の総和がそのまま濃さになる）。
        /// </summary>
        private async UniTaskVoid FadeInSpotAsync(BodyDirtSpot spot, CancellationToken ct)
        {
            int generation = spot.Generation;
            float duration = _profile.FadeInSeconds;

            while (spot.FadeProgress < 1f)
            {
                await UniTask.Yield(PlayerLoopTiming.Update, ct);

                // 出現しきる前に落とされた場合は、この汚れはもう存在しない
                if (spot.Generation != generation) return;

                float step = duration <= 0f ? 1f : Time.deltaTime / duration;
                step = Mathf.Min(step, 1f - spot.FadeProgress);
                spot.FadeProgress += step;

                _painter.AddSplat(_mask, spot.Splat, spot.CenterUv, spot.RadiusUv, spot.Rotation, step);
            }

            spot.IsFadingIn = false;
            spot.IsSampleDue = true;
        }

        private void MarkTouchedSpots(Vector2 uv, float brushRadius)
        {
            for (int i = 0; i < _spots.Count; i++)
            {
                BodyDirtSpot spot = _spots[i];
                if (spot.IsFadingIn) continue;

                float reach = Mathf.Max(spot.RadiusUv.x, spot.RadiusUv.y) + brushRadius;
                if (Vector2.SqrMagnitude(spot.CenterUv - uv) > reach * reach) continue;

                spot.IsSampleDue = true;
            }
        }

        private void SampleNextSpot()
        {
            if (!DirtMaskOrientation.IsCalibrated || _sampler.IsRequesting) return;
            if (Time.time < _nextSampleTime) return;

            BodyDirtSpot spot = FindSpotToSample();
            if (spot == null) return;

            _nextSampleTime = Time.time + SampleInterval;
            spot.IsSampleDue = false;

            RectInt rect = DirtMaskOrientation.ToReadbackRect(spot.CenterUv, spot.RadiusUv, _mask.width);
            _sampler.RequestRect(_mask, rect, spot.Generation,
                (generation, coverage) => OnSpotSampled(spot, generation, coverage));
        }

        /// <summary>未計測、または擦られてから計測し直していない汚れを順番に選ぶ。</summary>
        private BodyDirtSpot FindSpotToSample()
        {
            if (_spots.Count == 0) return null;

            for (int i = 0; i < _spots.Count; i++)
            {
                _sampleCursor = (_sampleCursor + 1) % _spots.Count;
                BodyDirtSpot spot = _spots[_sampleCursor];

                if (spot.IsFadingIn) continue;
                if (spot.InitialCoverage < 0f || spot.IsSampleDue) return spot;
            }

            return null;
        }

        /// <summary>
        /// 読み戻した実測値を残量へ反映する。
        /// 形状画像は矩形の一部しか塗らないため、出現直後の被覆率を 1 とみなして正規化する。
        /// </summary>
        private void OnSpotSampled(BodyDirtSpot spot, int generation, float coverage)
        {
            if (spot.Generation != generation || !_spots.Contains(spot)) return;

            if (spot.InitialCoverage < 0f)
            {
                spot.InitialCoverage = coverage;

                if (coverage <= 0.0001f)
                {
                    Debug.LogError("[BodyDirtLayer] 形状画像のアルファが空のため、体の汚れが表示されない。" +
                                   "BodyDirtProfile のスプラット画像のアルファチャンネルを確認すること。", this);
                    RemoveSpot(spot, cleanedByTool: false);
                }
                return;
            }

            float remaining = Mathf.Clamp01(coverage / spot.InitialCoverage);
            float removed = spot.Remaining - remaining;
            spot.Remaining = remaining;

            if (!Mathf.Approximately(removed, 0f))
            {
                _parameters.AddParameter(ParameterType.Cleanliness, removed * _profile.CleanlinessPerSpot, ParameterChangeCause.Wash);
            }

            if (remaining <= _profile.CleanThreshold) RemoveSpot(spot, cleanedByTool: true);
        }

        /// <summary>
        /// 汚れを消す。閾値ぶん残ったアルファはうっすら見えてしまうため、まとめて拭き取る。
        /// </summary>
        private void RemoveSpot(BodyDirtSpot spot, bool cleanedByTool)
        {
            _spots.Remove(spot);
            spot.Generation = ++_spotGenerationCounter;

            _painter.Erase(_mask, spot.CenterUv, spot.RadiusUv * ResidueEraseMargin, 1f, ResidueEraseHardness);

            // 金のモップ・手袋スポンジ等の道具固有の効果は「1回の掃除」に対する効果なので、
            // 毎フレームではなく汚れを1つ落としきった瞬間にだけ発動させる
            if (cleanedByTool) _lastTool?.OnCleaned(_behaviour, _profile.CleanlinessPerSpot);
        }

        /// <summary>
        /// 汚れマスクと汚れ模様をボディマテリアルへ差し込む。
        ///
        /// Detail 系の入力は shader_feature で切り替わるため、キーワードを実行時に有効化するだけでは
        /// ビルド時にそのバリアントが落とされることがある。マテリアルアセット側でも
        /// Detail Inputs を有効にしておくこと（Body.mat には _DETAIL_SCALED を入れてある）。
        /// </summary>
        private void ApplyMaskToMaterials()
        {
            Material[] materials = _bodyRenderer.materials;
            bool appliedAny = false;

            foreach (int index in _dirtMaterialIndices)
            {
                if (index < 0 || index >= materials.Length)
                {
                    Debug.LogError($"[BodyDirtLayer] マテリアル番号 {index} は存在しない" +
                                   $"（{_bodyRenderer.name} のマテリアル数は {materials.Length}）。", this);
                    continue;
                }

                Material material = materials[index];
                material.EnableKeyword(DetailKeyword);
                material.SetTexture(DetailMaskName, _mask);
                material.SetTexture(DetailAlbedoName, _profile.GetDetailAlbedo());
                material.SetTextureScale(DetailAlbedoName, _profile.DetailTiling);
                material.SetFloat(DetailAlbedoScaleName, _profile.DetailScale);

                if (_profile.DetailNormal != null) material.SetTexture(DetailNormalName, _profile.DetailNormal);

                if (!appliedAny)
                {
                    // Detail Mask はベースマップと同じUV変換で読まれるため、塗る側も合わせる
                    _baseMapScale = material.GetTextureScale(BaseMapName);
                    _baseMapOffset = material.GetTextureOffset(BaseMapName);
                    appliedAny = true;
                }
            }

            if (!appliedAny)
            {
                Debug.LogError("[BodyDirtLayer] 汚れを乗せられるマテリアルが1つも無い。体の汚れは表示されない。", this);
            }
        }
    }
}
