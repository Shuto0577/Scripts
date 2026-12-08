using UnityEngine;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 演出の途中で鳴らす音（Timeline のシグナルから呼ぶ）。音は SoundCue なので、Inspector でいつでも差し替えられる。
    /// 1回だけ鳴らす音（爆発音など）と、鳴らし続けてフェードで大きくする音（地鳴りなど）の両方に使う。
    /// 鳴らす位置を持たない画面全体の音として鳴らすため、SoundCue は立体音をオフにしておく。
    /// </summary>
    public sealed class GameOverSoundTrigger : MonoBehaviour
    {
        [Tooltip("鳴らす音")]
        [SerializeField]
        private SoundCue _sound;

        [Tooltip(
            "鳴らし続ける音（ループ）として使う時に、鳴り始めてから最大の大きさになるまで（秒）。だんだん大きくなる音にする"
        )]
        [SerializeField]
        [Min(0f)]
        private float _loopFadeInSeconds = 4f;

        [Tooltip("鳴らし続ける音を止める時に、消えるまで（秒）")]
        [SerializeField]
        [Min(0f)]
        private float _loopFadeOutSeconds = 0.1f;

        private LoopingSound _loop;

        private void Awake()
        {
            _loop = new LoopingSound(gameObject);
        }

        /// <summary>1回だけ鳴らす。</summary>
        public void PlayOnce() => GameAudio.PlaySe(_sound, this);

        /// <summary>鳴らし続ける（だんだん大きくなる）。</summary>
        public void StartLoop() => _loop.Play(_sound, this, _loopFadeInSeconds);

        /// <summary>鳴らし続けている音を止める。</summary>
        public void StopLoop() => _loop.Stop(_loopFadeOutSeconds);
    }
}
