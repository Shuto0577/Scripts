using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// 体力0で気を失う演出の、音がこもって遠のいていく効果。視界のぼやけと同じ「ぼやけ具合」で動かす。
    ///
    /// AudioListener と同じオブジェクトにローパスフィルタ（AudioLowPassFilter）を付け、聞こえる音すべての高音を削る。
    /// あわせて AudioListener.volume（聞こえる音全体の音量）を下げる。
    /// ミキサーのアセットに手を入れずに済むよう、演出の開始時にフィルタを付け、終わったら外す。
    /// 効果は「ぼやけ具合（0〜1）」だけから決まる（Apply）。
    /// </summary>
    public class FaintAudioMuffle : MonoBehaviour
    {
        /// <summary>フィルタを掛けていない状態のカットオフ周波数（Hz）。人の耳に聞こえる上限付近</summary>
        private const float OpenCutoffFrequency = 22000f;

        [Tooltip("ぼやけきったときのカットオフ周波数（Hz）。これより高い音が削られる。低いほど水の中のようにこもる")]
        [SerializeField, Range(10f, OpenCutoffFrequency)] private float _cutoffAtFull = 500f;

        [Tooltip("ぼやけきったときの音量（元の音量に対する割合）。0なら無音まで遠のく")]
        [SerializeField, Range(0f, 1f)] private float _volumeAtFull = 0.3f;

        private AudioLowPassFilter _filter;
        private float _originalListenerVolume = 1f;
        private bool _isActive;

        private void OnDestroy() => End();

        /// <summary>フィルタを付ける（ぼやけ具合0の状態）。</summary>
        public void Begin()
        {
            End();

            _originalListenerVolume = AudioListener.volume;
            _isActive = true;

            var listener = FindAnyObjectByType<AudioListener>();
            if (listener == null)
                Debug.LogError($"[{name}] AudioListener がシーンに無いため、気を失う演出で音をこもらせられない。音量だけ下げる。", this);
            else
                _filter = listener.gameObject.AddComponent<AudioLowPassFilter>();

            Apply(0f);
        }

        /// <summary>ぼやけ具合（0＝素の音、1＝こもりきった）から、その時の効果を決める。</summary>
        public void Apply(float muffle)
        {
            if (!_isActive) return;

            muffle = Mathf.Clamp01(muffle);

            // 周波数は比で下げた方が、耳には一定の速さでこもっていくように聞こえる
            if (_filter != null)
                _filter.cutoffFrequency = Mathf.Exp(Mathf.Lerp(Mathf.Log(OpenCutoffFrequency), Mathf.Log(_cutoffAtFull), muffle));

            AudioListener.volume = _originalListenerVolume * Mathf.Lerp(1f, _volumeAtFull, muffle);
        }

        /// <summary>フィルタを外し、音量を元へ戻す。</summary>
        public void End()
        {
            if (!_isActive) return;

            if (_filter != null) Destroy(_filter);
            _filter = null;
            AudioListener.volume = _originalListenerVolume;
            _isActive = false;
        }
    }
}
