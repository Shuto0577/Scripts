using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 焦らせる演出の雰囲気（画面の赤み・鼓動）。何かの予兆ではなく、雰囲気で焦らせるためのもの。
    /// BGM の切り替え（戦闘曲 → 緊迫曲）は、戦闘曲を受け持つ PanicVerificationBgm が行う（曲を重ねて鳴らさないため）。
    /// 強さ 0〜1 を数秒かけて上げ下げし、急に変えない（急な変化は「驚く」になるため）。
    /// 画面の赤みは専用の Volume を実行時に作って重ねる（他の人の PostProcessor の Volume には触らない）。
    /// 音はすべて SoundCue なので、Inspector でいつでも差し替えられる。
    /// </summary>
    public sealed class PanicStressorAtmosphere : MonoBehaviour
    {
        // 他の Volume より後に効かせるための優先度（既存の Volume の優先度より十分大きくする）
        private const float VolumePriority = 100f;

        [Header("強さの変化")]
        [Tooltip("演出が始まってから最大の強さになるまで（秒）")]
        [SerializeField]
        [Min(0.1f)]
        private float _rampInSeconds = 6f;

        [Tooltip("演出が終わってから消えるまで（秒）")]
        [SerializeField]
        [Min(0.1f)]
        private float _rampOutSeconds = 4f;

        [Header("画面の赤み（最大の強さの時の値）")]
        [Tooltip(
            "画面全体に掛ける色。白に近いほど弱い。赤くしすぎると見えにくくなり、焦りではなく見えにくさで操作が乱れる"
        )]
        [SerializeField]
        private Color _tintColor = new Color(1f, 0.72f, 0.72f);

        [Tooltip("画面の周りを暗くする色")]
        [SerializeField]
        private Color _vignetteColor = new Color(0.35f, 0f, 0f);

        [Tooltip("画面の周りを暗くする強さ（0〜1）")]
        [SerializeField]
        [Range(0f, 1f)]
        private float _vignetteIntensity = 0.35f;

        [Header("音")]
        [Tooltip("鼓動の音（1回分）。強さが上がるほど間隔を詰めて鳴らす。空にすれば鳴らさない")]
        [SerializeField]
        private SoundCue _heartbeat;

        [Tooltip("強さが弱い時の鼓動の間隔（秒）")]
        [SerializeField]
        [Min(0.1f)]
        private float _heartbeatSlowInterval = 1.1f;

        [Tooltip("最大の強さの時の鼓動の間隔（秒）")]
        [SerializeField]
        [Min(0.1f)]
        private float _heartbeatFastInterval = 0.5f;

        [Tooltip("この強さより弱い間は鼓動を鳴らさない（消えかけで鳴り続けないように）")]
        [SerializeField]
        [Range(0f, 1f)]
        private float _heartbeatMinIntensity = 0.15f;

        private Volume _volume;
        private VolumeProfile _profile;
        private bool _isActive;
        private float _intensity;
        private float _nextHeartbeatTime;

        /// <summary>最大の強さになるまでの時間（秒）。BGM の切り替えも同じ時間でフェードさせる。</summary>
        public float RampInSeconds => _rampInSeconds;

        /// <summary>消えるまでの時間（秒）。BGM を戻すのも同じ時間でフェードさせる。</summary>
        public float RampOutSeconds => _rampOutSeconds;

        private void Awake()
        {
            _profile = ScriptableObject.CreateInstance<VolumeProfile>();
            ColorAdjustments color = _profile.Add<ColorAdjustments>(true);
            color.colorFilter.Override(_tintColor);
            Vignette vignette = _profile.Add<Vignette>(true);
            vignette.color.Override(_vignetteColor);
            vignette.intensity.Override(_vignetteIntensity);

            _volume = gameObject.AddComponent<Volume>();
            _volume.isGlobal = true;
            _volume.priority = VolumePriority;
            _volume.sharedProfile = _profile;
            _volume.weight = 0f;
        }

        private void OnDestroy()
        {
            if (_profile != null)
            {
                Destroy(_profile);
            }
        }

        /// <summary>演出の雰囲気を始める・終える。強さは数秒かけて変わる。</summary>
        public void SetActive(bool isActive)
        {
            if (_isActive == isActive)
                return;

            _isActive = isActive;
            if (isActive)
            {
                _nextHeartbeatTime = Time.time;
            }
        }

        private void Update()
        {
            float target = _isActive ? 1f : 0f;
            float seconds = _isActive ? _rampInSeconds : _rampOutSeconds;
            _intensity = Mathf.MoveTowards(_intensity, target, Time.deltaTime / seconds);
            _volume.weight = _intensity;

            UpdateHeartbeat();
        }

        private void UpdateHeartbeat()
        {
            // 鼓動は入れても入れなくてもよい音なので、空なら未設定の警告も出さずに鳴らさない
            if (_heartbeat == null)
                return;
            if (_intensity < _heartbeatMinIntensity || Time.time < _nextHeartbeatTime)
                return;

            GameAudio.PlaySe(_heartbeat, this);
            _nextHeartbeatTime =
                Time.time + Mathf.Lerp(_heartbeatSlowInterval, _heartbeatFastInterval, _intensity);
        }
    }
}
