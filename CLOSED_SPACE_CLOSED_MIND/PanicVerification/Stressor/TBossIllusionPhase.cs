using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Assertions;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 焦り度検証用の、突っ込んでくる幻影の演出（検証用シーン PanicVerify_TBoss にだけ置く）。実際のゲームには入れない。
    /// 本物の HP の段階が変わった時（EnemyHpPhaseTracker の段階が進んだ時）に1回出す。
    ///
    /// 1回の流れ:
    ///   1. 戦闘曲を緊迫曲へ切り替え（この演出の間だけ）、本物は必ず煙に消える（演出の間に本物が普段どおり襲ってくると、幻影が意味を成さないため）
    ///   2. 決めた時間のあいだ、数秒おきに数体ずつ、マップ内のどこか（プレイヤーから離れた、歩いて来られる場所）の煙の柱から
    ///      幻影が透けた状態で現れ、全力でプレイヤーへ走り込む（波）
    ///   3. 幻影はダメージを与えず、プレイヤーに触れたら、そのまま突き抜けながら透けて消え、画面に薬を使ったような効果を出す
    ///   4. 本物は決めた回数（最低3回）、波に混じって煙から走り込んで斬りかかり、振り終えたらまた煙に消え、次の波で別の場所から出てくる
    ///      （本物が出てこないと、ただの脅しになって意味を成さないため）。最後の1回の後は、消えずにそのまま戦う
    ///   5. 決めた時間が過ぎ、本物が決めた回数出てきて、幻影がすべて消えたら終わり、戦闘曲へ戻す
    /// 幻影は殴っても消えない（当たった所が霧のように崩れて穴が開き、黒い霧が広がって、本物と違う音を出す。<see cref="IllusionHitFeedback"/>）。
    /// 各段階の時刻は焦り度ログに残し（<see cref="PanicStressorLog"/>）、演出の最中の場面を1つ振り返りに入れる。
    /// </summary>
    public sealed class TBossIllusionPhase : MonoBehaviour
    {
        private const string NoteKey = "焦らせる演出";

        // 振り返りに入れる場面を、最初に現れてから何秒の間で選ぶか
        private const float ReviewMomentDelayMin = 1f;
        private const float ReviewMomentDelayMax = 3f;

        [Header("参照")]
        [SerializeField]
        private TutorialBossController _boss;

        [SerializeField]
        private TBossIllusionEmergence _emergence;

        [SerializeField]
        private IllusionHitFeedback _hitFeedback;

        [Tooltip("幻影がプレイヤーに触れた時の、薬を使ったような画面の効果")]
        [SerializeField]
        private DrugScreenPulse _drugPulse;

        [Tooltip("突っ込んでくる幻影の Prefab")]
        [SerializeField]
        private TBossPhantomController _phantomPrefab;

        [Header("幻影")]
        [Tooltip("演出を続ける時間（秒）。この間、幻影が波になって出てくる")]
        [SerializeField]
        [Min(1f)]
        private float _eventSeconds = 20f;

        [Tooltip("次の波を出すまでの最小（秒）")]
        [SerializeField]
        [Min(0.5f)]
        private float _waveIntervalMin = 3f;

        [Tooltip("次の波を出すまでの最大（秒）")]
        [SerializeField]
        [Min(0.5f)]
        private float _waveIntervalMax = 4f;

        [Tooltip("1つの波で出す幻影の数の最小")]
        [SerializeField]
        [Range(1, 6)]
        private int _phantomsPerWaveMin = 2;

        [Tooltip("1つの波で出す幻影の数の最大")]
        [SerializeField]
        [Range(1, 6)]
        private int _phantomsPerWaveMax = 3;

        [Tooltip("幻影の走る速さ（本物の走る速さに掛ける倍率）")]
        [SerializeField]
        [Min(0.1f)]
        private float _dashSpeedScale = 1.3f;

        [Tooltip("同じ波の中で、1体ずつ現れる間隔（秒）")]
        [SerializeField]
        [Min(0f)]
        private float _emergeStagger = 0.4f;

        [Tooltip(
            "1回の演出の間に、本物が波に混じって出てきて斬りかかる回数。決めた時間が過ぎても、この回数出てくるまで演出を続ける"
        )]
        [SerializeField]
        [Range(1, 10)]
        private int _realAppearances = 3;

        [Tooltip(
            "本物が出てきてから、振り終えないまま煙に消え直すまでの上限（秒）。追いつけず振れなかった時に、出たままにならないように"
        )]
        [SerializeField]
        [Min(1f)]
        private float _realAttackTimeout = 7f;

        [Header("音")]
        [Tooltip("この演出の間だけ、戦闘曲の代わりに流す緊迫曲")]
        [SerializeField]
        private SoundCue _tenseBgm;

        [Tooltip("緊迫曲へ切り替える・戦闘曲へ戻すクロスフェードの時間（秒）")]
        [SerializeField]
        [Min(0f)]
        private float _bgmFadeSeconds = 1.5f;

        [Header("確認用")]
        [Tooltip(
            "検証の流れ（起動用シーンから順に遊ぶ）を通さず、このシーンを直接再生した時も演出を出す"
        )]
        [SerializeField]
        private bool _playOutsideFlow = true;

        private readonly List<TBossPhantomController> _phantoms =
            new List<TBossPhantomController>();
        private readonly System.Random _random = new System.Random();
        private EnemyStatus _bossStatus;
        private EnemyHpPhaseTracker _bossPhase;
        private PanicVerificationBgm _bossBgm;
        private int _lastPhaseIndex;
        private int _pendingEvents;

        /// <summary>演出の最中か（本物の目の点滅・見失わない設定に使う）。</summary>
        public bool IsRunning { get; private set; }

        private void Awake()
        {
            Assert.IsNotNull(_boss, $"{name}: ボス（_boss）が未設定です");
            Assert.IsNotNull(_emergence, $"{name}: 煙からの出入り（_emergence）が未設定です");
            Assert.IsNotNull(
                _hitFeedback,
                $"{name}: 殴った時の見た目と音（_hitFeedback）が未設定です"
            );
            Assert.IsNotNull(_drugPulse, $"{name}: 画面の効果（_drugPulse）が未設定です");
            Assert.IsNotNull(_phantomPrefab, $"{name}: 幻影の Prefab が未設定です");

            if (!PanicVerificationFlow.IsRunning && !_playOutsideFlow)
                enabled = false;
        }

        // ボスは戦闘エリアに入るまで非アクティブで、ボス自身の Awake で用意される物はそれまで空のまま。
        // そのため、同じ GameObject の部品を直接取る
        private void Start()
        {
            _bossStatus = _boss.GetComponent<EnemyStatus>();
            _bossPhase = _boss.GetComponent<EnemyHpPhaseTracker>();
            _bossBgm = _boss.GetComponent<PanicVerificationBgm>();
            Assert.IsNotNull(_bossStatus, $"{_boss.name}: EnemyStatus がありません");
            Assert.IsNotNull(_bossPhase, $"{_boss.name}: EnemyHpPhaseTracker がありません");
            Assert.IsNotNull(
                _bossBgm,
                $"{_boss.name}: PanicVerificationBgm が無く、BGM を切り替えられません"
            );
            PanicSessionNotes.Set(NoteKey, "幻影（TBoss）");
        }

        private void OnDestroy()
        {
            PanicSessionNotes.Remove(NoteKey);
        }

        private void Update()
        {
            // HP の段階が進んだ回数だけ演出を出す（大ダメージで2段階進んだ時は、続けて2回）
            int phaseIndex = _bossPhase.CurrentPhaseIndex;
            if (phaseIndex > _lastPhaseIndex)
            {
                _pendingEvents += phaseIndex - _lastPhaseIndex;
                _lastPhaseIndex = phaseIndex;
            }

            if (_pendingEvents > 0 && !IsRunning && CanContinue)
            {
                _pendingEvents--;
                StartCoroutine(RunEvent());
            }
        }

        /// <summary>
        /// 待たずに、今すぐ突っ込んでくる幻影を出す（確認用）。再生中で、ボスと交戦している時だけ出る。
        /// HP を削って段階を進めなくても、見た目や流れを確かめられるようにするためのもの。
        /// </summary>
        [ContextMenu("今すぐ突っ込んでくる幻影を出す（確認用・再生中のみ）")]
        private void StartNowForCheck()
        {
            if (!Application.isPlaying || _bossStatus == null || !_boss.isActiveAndEnabled)
            {
                Debug.LogWarning($"{name}: 再生中で、ボスが戦闘エリアで動いている時だけ出せます");
                return;
            }
            _pendingEvents++;
        }

        private bool CanContinue => !_bossStatus.IsDead && !_boss.IsPlayerDead;

        private IEnumerator RunEvent()
        {
            IsRunning = true;
            _realAppeared = 0;
            _isRealHidden = false;
            PanicStressorLog.Mark("突っ込む幻影:開始");
            _bossBgm.BeginTenseBgm(_tenseBgm, _bgmFadeSeconds);

            yield return VanishRealForEvent();

            float endTime = Time.time + _eventSeconds;
            bool hasRequestedReviewMoment = false;
            while ((Time.time < endTime || _realAppeared < _realAppearances) && CanContinue)
            {
                // 本物は煙に消えている時だけ、決めた回数まで波に混ぜる（出ている間は混ぜない）
                bool includeReal = _isRealHidden && _realAppeared < _realAppearances;
                yield return RunWave(includeReal);

                if (!hasRequestedReviewMoment)
                {
                    hasRequestedReviewMoment = true;
                    StartCoroutine(RequestReviewMomentLater());
                }

                float interval = Mathf.Lerp(
                    _waveIntervalMin,
                    _waveIntervalMax,
                    (float)_random.NextDouble()
                );
                yield return new WaitForSeconds(interval);
            }

            while (_phantoms.Count > 0 && CanContinue)
                yield return null;

            Finish();
        }

        // 本物が消えていられる上限（秒）。次に波へ混ぜるまで消えたままでいられるよう、演出の長さに余裕を足す
        private float MaxHiddenSeconds => _eventSeconds + MaxHiddenMargin;

        // 本物が消えていられる上限に、演出の時間に足す余裕（秒）
        private const float MaxHiddenMargin = 10f;

        private int _realAppeared;
        private bool _isRealHidden;

        private IEnumerator VanishRealForEvent()
        {
            yield return _emergence.VanishReal(() => CanContinue, MaxHiddenSeconds);
            _isRealHidden = _boss.IsHiddenInSmoke;
        }

        /// <summary>
        /// 本物を地点から出し、斬りかかって振り終えたら（または上限の時間が過ぎたら）、また煙に消す。
        /// 決めた回数目なら消さずに、そのまま戦わせる。
        /// </summary>
        private IEnumerator RunRealAppearance(Vector3 point)
        {
            _isRealHidden = false;
            _realAppeared++;
            PanicStressorLog.Mark($"突っ込む幻影:本物が出る（{_realAppeared}/{_realAppearances}）");
            yield return _emergence.EmergeReal(point);
            if (_realAppeared >= _realAppearances)
                yield break;

            // 出てきた本物は走り込んで斬りかかる（通常攻撃のステート）。それが終わるのを待ってから消す
            float giveUpTime = Time.time + _realAttackTimeout;
            while (_boss.IsAttacking && Time.time < giveUpTime && CanContinue)
                yield return null;
            if (!CanContinue || !IsRunning)
                yield break;

            yield return VanishRealForEvent();
        }

        /// <summary>1つの波を出す。数体の幻影（includeReal なら本物も1体）を、少しずつずらして煙から出す。</summary>
        private IEnumerator RunWave(bool includeReal)
        {
            int phantomCount = _random.Next(_phantomsPerWaveMin, _phantomsPerWaveMax + 1);
            List<Vector3> points = _emergence.PickPoints(phantomCount + (includeReal ? 1 : 0));
            int realIndex = includeReal && points.Count > 0 ? _random.Next(points.Count) : -1;
            PanicStressorLog.Mark(
                includeReal ? "突っ込む幻影:波（本物が混じる）" : "突っ込む幻影:波"
            );

            for (int i = 0; i < points.Count && CanContinue; i++)
            {
                Vector3 point = points[i];
                if (i == realIndex)
                {
                    StartCoroutine(RunRealAppearance(point));
                }
                else
                {
                    TBossPhantomController phantom = SpawnPhantom();
                    yield return _emergence.EmergeAt(
                        point,
                        () => phantom.Appear(point, _emergence.AppearFadeSeconds)
                    );
                }
                yield return new WaitForSeconds(_emergeStagger);
            }

            // 本物を出すはずの地点が無かったら、消えた場所から出す（消えたままにしない）
            if (includeReal && realIndex < 0)
                StartCoroutine(RunRealAppearance(_boss.transform.position));
        }

        private IEnumerator RequestReviewMomentLater()
        {
            float delay = Mathf.Lerp(
                ReviewMomentDelayMin,
                ReviewMomentDelayMax,
                (float)_random.NextDouble()
            );
            yield return new WaitForSeconds(delay);
            if (IsRunning)
                PanicStressorLog.RequestReviewMoment();
        }

        private TBossPhantomController SpawnPhantom()
        {
            TBossPhantomController phantom = Instantiate(
                _phantomPrefab,
                _boss.transform.position,
                Quaternion.identity
            );
            phantom.Initialize(_boss, _emergence.FadeMaterials, _dashSpeedScale);
            phantom.Contacted += OnPhantomContacted;
            phantom.GaveUp += OnPhantomGaveUp;
            phantom.Hit += OnPhantomHit;
            _phantoms.Add(phantom);
            return phantom;
        }

        private void OnPhantomContacted(TBossPhantomController phantom)
        {
            _drugPulse.Play();
            PanicStressorLog.Mark("突っ込む幻影:プレイヤーに触れて消えた");
            Forget(phantom);
        }

        private void OnPhantomGaveUp(TBossPhantomController phantom)
        {
            _emergence.PlayVanishSmoke(phantom.transform.position);
            PanicStressorLog.Mark("突っ込む幻影:追いつけず消えた");
            Forget(phantom);
        }

        private void OnPhantomHit(TBossPhantomController phantom, Vector3 hitPoint)
        {
            _hitFeedback.Play(phantom.GetComponent<TBossSmokeFade>(), hitPoint);
            PanicStressorLog.Mark("突っ込む幻影:殴られた");
        }

        private void Forget(TBossPhantomController phantom)
        {
            phantom.Contacted -= OnPhantomContacted;
            phantom.GaveUp -= OnPhantomGaveUp;
            phantom.Hit -= OnPhantomHit;
            _phantoms.Remove(phantom);
        }

        private void Finish()
        {
            // 倒れた・倒したなどで途中で終わった時も、幻影を残さない
            foreach (TBossPhantomController phantom in _phantoms.ToArray())
            {
                if (phantom == null)
                    continue;
                if (!phantom.IsWaitingToAppear)
                    _emergence.PlayVanishSmoke(phantom.transform.position);
                Forget(phantom);
                phantom.Dismiss(_emergence.VanishFadeSeconds);
            }
            _phantoms.Clear();

            // 倒れたなどで途中で終わった時も、本物を消えたままにしない
            if (_boss.IsInSmokeAmbush)
                _boss.EmergeFromSmoke(_boss.transform.position, _emergence.AppearFadeSeconds);

            _bossBgm.EndTenseBgm(_bgmFadeSeconds);
            PanicStressorLog.Mark("突っ込む幻影:終了");
            IsRunning = false;
        }
    }
}
