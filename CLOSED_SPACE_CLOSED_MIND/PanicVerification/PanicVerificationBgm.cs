using DG.Tweening;
using UnityEngine;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 焦り度検証シーンの TBoss 戦の BGM。ボスの発見状態で通常の曲と戦闘曲を切り替え、焦らせる演出の間は戦闘曲の代わりに緊迫曲を鳴らす。
    /// 切り替えはクロスフェードで行い、曲を重ねて鳴らさない。TutorialBossController と同じ GameObject に置く。
    ///
    /// 本番の <see cref="GameBgm"/> は検証専用の演出（緊迫曲・ゲームオーバーで止める）を持たず、検証のために本番の処理は変えない。
    /// そのため、この部品が動いている間は GameBgm を止めてこちらで鳴らし、シーンを出て消えたら GameBgm に戻す。
    /// </summary>
    [RequireComponent(typeof(TutorialBossController))]
    public sealed class PanicVerificationBgm : MonoBehaviour
    {
        [Header("曲")]
        [Tooltip("見つかっていない間の曲")]
        [SerializeField]
        private SoundCue _ambientBgm;

        [Tooltip("見つかった後の戦闘曲")]
        [SerializeField]
        private SoundCue _battleBgm;

        [Header("フェード（秒）")]
        [Tooltip("見つかった時に戦闘曲へ切り替える時間")]
        [SerializeField]
        [Min(0f)]
        private float _toBattleFadeDuration = 1f;

        [Tooltip("見失った時に通常の曲へ戻す時間")]
        [SerializeField]
        [Min(0f)]
        private float _toAmbientFadeDuration = 3f;

        /// <summary>今のシーンで鳴らしている検証用の BGM。無ければ null。</summary>
        public static PanicVerificationBgm Current { get; private set; }

        // 切り替えで前の曲と次の曲を少し重ねる（クロスフェード）ため、2つを交互に使う
        private readonly AudioSource[] _sources = new AudioSource[2];
        private GameObject _sourceHolder;
        private int _activeIndex;
        private SoundCue _currentCue;

        private TutorialBossController _boss;
        private GameBgm _suppressedGameBgm;

        // 焦らせる演出の間だけ、戦闘曲の代わりに鳴らす曲。null なら普段どおり
        private SoundCue _tenseBgm;

        // ゲームオーバーで止めた後は、見つかった・見失ったで鳴らし直さない
        private bool _stopped;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState() => Current = null;

        private void Awake()
        {
            _boss = GetComponent<TutorialBossController>();
            Current = this;

            // 偽物（ボスの複製）に持ち越さないよう、ボスの子ではなくシーン直下に置く
            _sourceHolder = new GameObject("PanicVerificationBgm");
            for (int i = 0; i < _sources.Length; i++)
            {
                var source = _sourceHolder.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.loop = true;
                _sources[i] = source;
            }
        }

        private void Start()
        {
            SuppressGameBgm();
            PlayTrack(
                _boss.IsAlerted ? CurrentBattleBgm : _ambientBgm,
                GameBgm.DefaultFadeDuration
            );
            // 開始時の曲を決めてから変化を受け取る(それまでの変化は開始時の曲に含まれる)
            _boss.AlertedChanged += OnAlertedChanged;
        }

        private void OnDestroy()
        {
            _boss.AlertedChanged -= OnAlertedChanged;
            if (Current == this)
                Current = null;
            if (_sourceHolder != null)
                Destroy(_sourceHolder);
            if (_suppressedGameBgm != null)
                _suppressedGameBgm.enabled = true;
        }

        /// <summary>
        /// 焦らせる演出を始めた時に呼ぶ。戦闘中なら、戦闘曲から緊迫曲へクロスフェードで切り替える。
        /// 曲を重ねて鳴らさず切り替える(重ねると曲同士がぶつかるため)。
        /// </summary>
        public void BeginTenseBgm(SoundCue tenseBgm, float fadeDuration)
        {
            _tenseBgm = tenseBgm;
            if (_boss.IsAlerted)
                PlayTrack(CurrentBattleBgm, fadeDuration);
        }

        /// <summary>焦らせる演出が終わった時に呼ぶ。戦闘中なら、緊迫曲から戦闘曲へクロスフェードで戻す。</summary>
        public void EndTenseBgm(float fadeDuration)
        {
            _tenseBgm = null;
            if (_boss.IsAlerted)
                PlayTrack(CurrentBattleBgm, fadeDuration);
        }

        /// <summary>BGM をフェードで止め、以後は鳴らさない（ゲームオーバーの演出用）。</summary>
        public void StopAll(float fadeDuration)
        {
            _stopped = true;
            _currentCue = null;
            foreach (var source in _sources)
                FadeOutAndStop(source, fadeDuration);
        }

        // 緊迫曲が未設定なら、演出中も戦闘曲のまま
        private SoundCue CurrentBattleBgm => _tenseBgm != null ? _tenseBgm : _battleBgm;

        private void OnAlertedChanged(bool isAlerted)
        {
            if (isAlerted)
                PlayTrack(CurrentBattleBgm, _toBattleFadeDuration);
            else
                PlayTrack(_ambientBgm, _toAmbientFadeDuration);
        }

        // GameBgm は状況から曲を選び直し続けるため、曲を止めてから動きを止める。
        // 止める口（Stop）で止めておくと、動きを戻した時に GameBgm が状況から曲を選び直す
        private void SuppressGameBgm()
        {
            _suppressedGameBgm = GameBgm.Instance;
            if (_suppressedGameBgm == null)
                return;
            GameBgm.Stop(GameBgm.DefaultFadeDuration);
            _suppressedGameBgm.enabled = false;
        }

        // 今の曲をフェードアウトしながら、もう1つの AudioSource で次の曲をフェードインする。
        // 同じ曲が鳴っていれば何もしない（頭から戻さない）。フェードは時間の停止の影響を受けない
        private void PlayTrack(SoundCue cue, float fadeDuration)
        {
            if (_stopped)
                return;
            if (cue == null || !cue.HasClip)
            {
                UnassignedSoundWarning.WarnOnce(
                    this,
                    cue == null ? "BGM" : $"BGM「{cue.name}」の素材"
                );
                return;
            }
            if (cue == _currentCue && _sources[_activeIndex].isPlaying)
                return;

            FadeOutAndStop(_sources[_activeIndex], fadeDuration);
            _activeIndex = 1 - _activeIndex;
            _currentCue = cue;

            var next = _sources[_activeIndex];
            next.DOKill();
            cue.ApplyTo(next);
            // 聞く位置に関係なく同じ大きさで聞かせる
            next.spatialBlend = 0f;
            next.clip = cue.PickClip();
            next.volume = 0f;
            next.Play();
            next.DOFade(cue.Volume, fadeDuration).SetUpdate(true).SetLink(_sourceHolder);
        }

        private void FadeOutAndStop(AudioSource source, float fadeDuration)
        {
            source.DOKill();
            if (!source.isPlaying)
                return;
            source
                .DOFade(0f, fadeDuration)
                .SetUpdate(true)
                .SetLink(_sourceHolder)
                .OnComplete(source.Stop);
        }
    }
}
