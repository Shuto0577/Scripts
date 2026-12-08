using UnityEngine;
using UnityEngine.Assertions;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace CaringFailures
{
    /// <summary>
    /// シールドのレンズを、同じ物の ParticleSystem の再生時間に合わせてフェードイン→フェードアウトさせ、
    /// 着弾点からの波紋を広げる。
    ///
    /// 時間の基準を ParticleSystem に揃えているので、Scene ビューの Particle Effect パネル
    /// （再生・一時停止・Playback Time のスライダー）で、粒と一緒にレンズも止めたり巻き戻したりして調整できる。
    /// 編集中はエディタの更新ごと、再生中は LateUpdate で反映する。
    /// </summary>
    [ExecuteAlways]
    [RequireComponent(typeof(ParticleSystem))]
    public class ShieldLensFader : MonoBehaviour
    {
        private static readonly int AlphaId = Shader.PropertyToID("_Alpha");
        private static readonly int PulseId = Shader.PropertyToID("_Pulse");

        [Tooltip("レンズ（ProtectorShieldLens マテリアルの MeshRenderer）")]
        [SerializeField] private MeshRenderer _lensRenderer;
        [Tooltip("再生開始からの秒数 → レンズの不透明度(0〜1)")]
        [SerializeField] private AnimationCurve _alpha = new AnimationCurve(
            new Keyframe(0f, 0f), new Keyframe(0.05f, 1f), new Keyframe(0.18f, 0.85f), new Keyframe(0.6f, 0f));
        [Tooltip("再生開始からの秒数 → 着弾点からの波紋の広がり(0=着弾した瞬間〜1=広がり終わり)")]
        [SerializeField] private AnimationCurve _pulse = new AnimationCurve(
            new Keyframe(0f, 0f, 0f, 4f), new Keyframe(0.6f, 1f, 0f, 0f));

        private ParticleSystem _system;
        private MaterialPropertyBlock _block;

        private void OnEnable()
        {
            _system = GetComponent<ParticleSystem>();
            _block = new MaterialPropertyBlock();
            Assert.IsNotNull(_lensRenderer, $"[シールド] {name} のレンズ（MeshRenderer）が未設定。");
#if UNITY_EDITOR
            // 編集中の Update はシーンが変わったときしか呼ばれず、パーティクルのプレビューに付いていけないため
            if (!Application.isPlaying) EditorApplication.update += Refresh;
#endif
            Refresh();
        }

        private void OnDisable()
        {
#if UNITY_EDITOR
            EditorApplication.update -= Refresh;
#endif
            if (_lensRenderer != null) _lensRenderer.enabled = false;
        }

        private void LateUpdate()
        {
            if (Application.isPlaying) Refresh();
        }

        private void Refresh()
        {
            if (_lensRenderer == null) return;

            bool running = _system.IsAlive(true) || _system.isPaused;
            float time = _system.time;
            float alpha = running ? Mathf.Clamp01(_alpha.Evaluate(time)) : 0f;

            _lensRenderer.enabled = alpha > 0f;
            if (!_lensRenderer.enabled) return;

            _lensRenderer.GetPropertyBlock(_block);
            _block.SetFloat(AlphaId, alpha);
            _block.SetFloat(PulseId, Mathf.Clamp01(_pulse.Evaluate(time)));
            _lensRenderer.SetPropertyBlock(_block);
        }
    }
}
