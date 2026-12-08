using UnityEngine;
using UnityEngine.Assertions;

namespace CaringFailures
{
    /// <summary>
    /// 照明器具のメッシュの発光を、実際の Light の明るさに合わせる。
    ///
    /// Emission はマテリアルの見た目であって光ではないため、これが無いと
    /// スイッチで Light を消しても器具の面だけが光り続ける。
    /// ちらつき（FlickeringLight）やジャンプスケアの色替えにも、ここで追従する。
    ///
    /// 発光色は MaterialPropertyBlock で上書きする。マテリアル本体を書き換えないので、
    /// 同じマテリアルを共有している他の器具まで一緒に消えることがない。
    /// マテリアル側で Emission を有効にしておくこと（無効だとシェーダが発光を計算せず、
    /// ここで色を指定しても何も起きない）。
    /// </summary>
    public class LightFixtureEmission : MonoBehaviour
    {
        [Tooltip("発光色のプロパティ名。URP/Lit なら _EmissionColor。" +
                 "アセット付属の独自シェーダを使う場合は、そのシェーダのプロパティ名に合わせる")]
        [SerializeField] private string _emissionColorProperty = "_EmissionColor";

        [Tooltip("明るさの基準にする Light。この器具から出ている光の本体")]
        [SerializeField] private Light _light;

        [Tooltip("発光させるメッシュ")]
        [SerializeField] private Renderer _renderer;

        [Tooltip("発光させるマテリアルの番号。器具の枠と発光面でマテリアルが分かれている場合に指定する")]
        [SerializeField] private int _materialIndex = 0;

        [Tooltip("点灯時の発光色。Bloom に拾わせるには Intensity を1以上（目安2〜5）にする")]
        [SerializeField, ColorUsage(false, true)] private Color _litEmission = Color.white * 3f;

        [Tooltip("Light の色にも追従する。ジャンプスケアで照明が赤くなる演出に器具も合わせたい場合に使う")]
        [SerializeField] private bool _followLightColor = true;

        private MaterialPropertyBlock _block;
        private int _emissionColorId;

        /// <summary>演出していないときの明るさ。発光量はこれに対する割合で決める。</summary>
        private float _baseIntensity;

        /// <summary>前回書き込んだ割合。値が変わらないフレームでは書き込みを省く。</summary>
        private float _appliedRatio = -1f;

        private void Awake()
        {
            Assert.IsNotNull(_light, $"[{name}] 基準にする Light が未設定のため、発光を同期できない。");
            Assert.IsNotNull(_renderer, $"[{name}] 発光させる Renderer が未設定。");

            _block = new MaterialPropertyBlock();
            _emissionColorId = Shader.PropertyToID(_emissionColorProperty);
            _baseIntensity = _light.intensity;

            WarnIfEmissionDisabled();
        }

        /// <summary>
        /// マテリアルの Emission が無効なままだと、ここで色を指定しても発光しない。
        /// URP/Lit は _EMISSION キーワードで発光を丸ごと切っており、
        /// MaterialPropertyBlock からキーワードは変更できないため、無言の失敗になる。
        /// </summary>
        private void WarnIfEmissionDisabled()
        {
            var materials = _renderer.sharedMaterials;
            if (_materialIndex < 0 || _materialIndex >= materials.Length)
            {
                Debug.LogError($"[{name}] マテリアル番号 {_materialIndex} が範囲外" +
                               $"（このRendererのマテリアル数は {materials.Length}）。", this);
                return;
            }

            var material = materials[_materialIndex];
            if (material == null) return;

            if (!material.HasProperty(_emissionColorId))
            {
                Debug.LogError($"[{name}] マテリアル「{material.name}」に {_emissionColorProperty} が無いため発光を制御できない。" +
                               "シェーダの発光プロパティ名を調べて設定し直すこと。", this);
                return;
            }

            if (material.shader.name.Contains("Universal Render Pipeline") && !material.IsKeywordEnabled("_EMISSION"))
            {
                Debug.LogError($"[{name}] マテリアル「{material.name}」の Emission が無効なため発光しない。" +
                               "マテリアル側で Emission にチェックを入れること" +
                               "（他の物と共有しているマテリアルなら複製してから有効にする）。", this);
            }
        }

        /// <summary>
        /// ちらつきや演出で毎フレーム明るさが変わるため LateUpdate で追従する。
        /// それらが intensity を書き終えた後に読む必要がある。
        /// </summary>
        private void LateUpdate()
        {
            float ratio = _light.enabled && _baseIntensity > 0f
                ? Mathf.Clamp01(_light.intensity / _baseIntensity)
                : 0f;

            if (Mathf.Approximately(ratio, _appliedRatio)) return;
            _appliedRatio = ratio;

            Color emission = _litEmission * ratio;
            if (_followLightColor) emission *= _light.color;

            _renderer.GetPropertyBlock(_block, _materialIndex);
            _block.SetColor(_emissionColorId, emission);
            _renderer.SetPropertyBlock(_block, _materialIndex);
        }
    }
}
