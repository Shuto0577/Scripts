using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CaringFailures
{
    /// <summary>
    /// チュートリアル（タイトルで「行う」を選んだプレイだけ動く）。仕様は CaringFailures仕様書.md の「チュートリアル」。
    /// 準備中の操作の案内は1日目だけ。出来事の説明は、1日目に起きなかった物もあるので、日をまたいでも初めて起きたときに出す。
    ///
    /// 準備中：照明を点けるまでタイマーが動かないので、操作を1つずつ「今やること」の案内で教え、その操作をするまで次へ進まない。
    ///         CaringObjectiveGuide が RunPrepStepsAsync を待ち、終わったら通常の「照明スイッチを押す」案内へつなぐ。
    ///         途中で照明を点けたら残りは飛ばす。
    /// 世話中：出来事（ゴミ・汚れ・空腹などのステータス・被弾）が初めて起きたときに、画面の通知で1回だけ説明する。
    ///         ゲームは止めない。説明が重なったら順番に出す。
    ///         ジャンプスケアが起きたら、終わった直後に隠しメッセージ（「驚いた？」）を他の説明より先に出す。
    ///
    /// 文言の {Move} などは、キーコンフィグで割り当てたキーの名前に置き換える。
    /// 判定に使う物（プレイヤー・資料・救急箱・化け物など）はシーンから自動で探す。
    /// </summary>
    public class CaringTutorialGuide : MonoBehaviour
    {
        [Serializable]
        private class StepMessage
        {
            [Tooltip("大きく出す見出し")]
            public string Title;
            [Tooltip("すること。{Move} {Sheet} {Previous} {Next} {PickUp} {Drop} {Interact} は割り当てたキーの名前になる")]
            [TextArea] public string Objective;
            [Tooltip("この案内を出すときの音。音素材ができたら割り当てる")]
            public SoundCue Se;
        }

        [Serializable]
        private class StatusHint
        {
            public StatusType Status;
            [TextArea] public string Message;
        }

        [Header("準備中の段階（やり終えるまで次へ進まない）")]
        [SerializeField] private StepMessage _moveStep = new StepMessage
        {
            Title = "チュートリアル：移動",
            Objective = "{Move} で移動、マウスで見回す",
        };
        [Tooltip("移動の段階を終えるのに歩く距離（m）")]
        [SerializeField, Min(0.1f)] private float _moveDistance = 3f;

        [SerializeField] private StepMessage _sheetStep = new StepMessage
        {
            Title = "チュートリアル：資料",
            Objective = "{Sheet} で資料を取り出し、{Previous}/{Next} でめくる\n好みと「ステータスごとの行動」を確認したら {Sheet} でしまう",
        };
        [SerializeField] private StepMessage _pickUpStep = new StepMessage
        {
            Title = "チュートリアル：道具",
            Objective = "照準を向けて「拾う」が出る物が道具。矢印は一番近い道具を指す\n{PickUp} で拾い、{Previous}/{Next} で持ち替え、{Drop} で置く",
        };
        [Tooltip("道具の段階で、矢印を一番近い道具へ指し直す間隔（秒）")]
        [SerializeField, Min(0.1f)] private float _nearestItemRefreshInterval = 0.5f;
        [SerializeField] private StepMessage _firstAidStep = new StepMessage
        {
            Title = "チュートリアル：救急箱",
            Objective = "薬とサプリメントは救急箱に入っている\n救急箱に向けて {Interact} で開いてみる",
        };
        [SerializeField] private StepMessage _temperatureStep = new StepMessage
        {
            Title = "チュートリアル：室温",
            Objective = "室温が化け物の好みから外れると、不満度が少しずつ溜まる\n好みは資料の1枚目、室温は部屋のモニターで確認し、壁のエアコン操作パネルで設定する",
        };

        [Header("世話中の説明（初めて起きたときに1回だけ）")]
        [SerializeField, TextArea] private string _caringStartHint =
            "5分耐えれば退勤。不満度がMaxになるか、体力が0になるとゲームオーバー\n化け物の様子がおかしいときは、資料の2枚目と見比べる";
        [Tooltip("勤務開始の説明を出すまでの時間（秒）。「勤務開始」の案内が中央から退いてから出す")]
        [SerializeField, Min(0f)] private float _caringStartHintDelay = 4.5f;
        [SerializeField, TextArea] private string _trashHint = TrashHintText;
        [SerializeField, TextArea] private string _dirtHint = DirtHintText;

        // 放置したらどうなるかまで書く（書かないと放置される）。根拠は仕様書の StillHuman の環境の好みと、清潔度の項目
        private const string TrashHintText = "ゴミが出た（食べこぼし・排泄物・壊れた物の破片）。放置すると化け物の怒りが少しずつ溜まる\nゴミ袋を持ってゴミに向け、回収する";
        private const string DirtHintText = "床が汚れた。化け物が触れると体が汚れる\nモップを持って汚れに向けると拭ける";
        [SerializeField, TextArea] private string _hitHint = "攻撃を受けると体力が減る。体力は翌日に少し回復するだけで、持ち越す";
        [Tooltip("ジャンプスケアの演出が終わった直後に出す（隠しメッセージ）。他の説明より先に出す")]
        [SerializeField, TextArea] private string _jumpscareHint = "驚いた？";
        [Tooltip("ジャンプスケアの演出が終わってから、上のメッセージを出すまでの時間（秒）")]
        [SerializeField, Min(0f)] private float _jumpscareHintDelay = 1f;
        [SerializeField] private StatusHint[] _statusHints =
        {
            new StatusHint { Status = StatusType.Hungry, Message = "化け物が空腹になった。餌袋を持って餌の容器に向け、餌を盛る（長押しで量を調整）" },
            new StatusHint { Status = StatusType.Dirty, Message = "化け物が不潔になった。スポンジを持って化け物に向けると洗える" },
            new StatusHint { Status = StatusType.Melancholy, Message = "化け物がメランコリーになった（哀が高い）。素手で化け物に向けて {Interact} 長押しで撫でる・道具で遊ばせる" },
            new StatusHint { Status = StatusType.Eruption, Message = "化け物が噴火した（怒が高い）。攻撃してくるので距離を取る" },
        };

        [Header("説明の出し方")]
        [Tooltip("1つの説明を出しておく時間（秒）")]
        [SerializeField, Min(1f)] private float _hintDuration = 7f;
        [Tooltip("説明が続くときの間（秒）")]
        [SerializeField, Min(0f)] private float _hintGap = 0.5f;

        private StageSession _stageSession;
        private PlayerInput _playerInput;
        private Transform _player;
        private PlayerStats _playerStats;
        private CaringTargetStatus _targetStatus;
        private RoomEnvironment _environment;

        private readonly LinkedList<(string id, string text)> _hintQueue = new LinkedList<(string id, string text)>();
        private CancellationTokenSource _currentHintCts;
        private bool _wasJumpscarePlaying;
        private bool _isShowingHints;
        private float _lastHealth;

        // 出した説明の記録は TutorialSession が持つ（日をまたいでも、まだ出していない説明だけ出すため）
        private const string CaringStartHintId = "CaringStart";
        private const string TrashHintId = "Trash";
        private const string DirtHintId = "Dirt";
        private const string HitHintId = "Hit";
        private const string JumpscareHintId = "Jumpscare";
        private static string StatusHintId(StatusType status) => "Status." + status;

        /// <summary>準備中の操作の案内を出すか（このプレイの1日目だけ）。</summary>
        public bool IsActive => TutorialSession.IsActive;

        private bool IsCaringStarted => _stageSession != null && _stageSession.IsCaringActive;

        /// <summary>説明を出してよい間（勤務中で、退勤できるようになる前）</summary>
        private bool AcceptsHints => IsCaringStarted && !_stageSession.IsExitReady;

        private void Awake()
        {
            // 出来事の説明は2日目以降も出す（1日目に起きなかった物があるため）。チュートリアルを選んでいなければ止める
            if (!TutorialSession.IsRequested)
            {
                enabled = false;
                return;
            }

            _stageSession = FindAnyObjectByType<StageSession>();
            var locomotion = FindAnyObjectByType<PlayerLocomotion>();
            _playerStats = FindAnyObjectByType<PlayerStats>();
            _targetStatus = FindAnyObjectByType<CaringTargetStatus>();
            // Instance は向こうの Awake で決まるので、順番に左右されないようシーンから直接探す
            _environment = FindAnyObjectByType<RoomEnvironment>();
            if (_environment == null) Debug.LogError("[CaringTutorialGuide] RoomEnvironment がシーンに無いため、ゴミが出たことが分からない。", this);
            if (_stageSession == null) Debug.LogError("[CaringTutorialGuide] StageSession がシーンに無いため、勤務の開始が分からない。", this);
            if (locomotion == null) Debug.LogError("[CaringTutorialGuide] プレイヤー（PlayerLocomotion）がシーンに無いため、移動の段階を判定できない。", this);
            _player = locomotion != null ? locomotion.transform : null;
            _playerInput = locomotion != null ? locomotion.GetComponent<PlayerInput>() : null;
            if (_playerStats != null) _lastHealth = _playerStats.CurrentHealth;
        }

        private void OnEnable()
        {
            if (!TutorialSession.IsRequested) return;
            if (_stageSession != null)
            {
                _stageSession.OnCaringStarted += HandleCaringStarted;
                _stageSession.OnExitReady += HandleExitReady;
            }
            if (_targetStatus != null) _targetStatus.OnStatusChanged += HandleStatusChanged;
            if (_playerStats != null) _playerStats.OnHealthChanged += HandleHealthChanged;
            if (_environment != null) _environment.GarbageAdded += HandleGarbageAdded;
        }

        private void OnDisable()
        {
            if (_stageSession != null)
            {
                _stageSession.OnCaringStarted -= HandleCaringStarted;
                _stageSession.OnExitReady -= HandleExitReady;
            }
            if (_targetStatus != null) _targetStatus.OnStatusChanged -= HandleStatusChanged;
            if (_playerStats != null) _playerStats.OnHealthChanged -= HandleHealthChanged;
            if (_environment != null) _environment.GarbageAdded -= HandleGarbageAdded;
        }

        /// <summary>ジャンプスケアの終わりと床の汚れは出来事の通知が無いので、毎フレーム見る。</summary>
        private void Update()
        {
            CheckJumpscareEnded();

            if (TutorialSession.IsHintShown(DirtHintId) || !AcceptsHints) return;
            var dirt = DirtSystem.Instance;
            if (dirt == null || dirt.ActiveStains.Count == 0) return;

            EnqueueHint(DirtHintId, _dirtHint);
        }

        // ── 準備中 ──

        /// <summary>
        /// 準備中の段階を順に案内し、全部終えるか照明を点けたら戻る。CaringObjectiveGuide が呼ぶ。
        /// 判定に使う物がシーンに無い段階は飛ばす。
        /// </summary>
        public async UniTask RunPrepStepsAsync(ObjectiveGuideView view, ObjectiveMarker marker, float firstDelay, CancellationToken token)
        {
            if (!IsActive || _player == null) return;

            ShowStep(view, marker, _moveStep, null, firstDelay);
            await WaitMovedAsync(token);
            if (IsCaringStarted) return;

            var sheet = FindAnyObjectByType<MonsterSheetView>(FindObjectsInactive.Include);
            if (sheet != null)
            {
                ShowStep(view, marker, _sheetStep, null, 0f);
                await UniTask.WaitUntil(() => sheet.IsOut || IsCaringStarted, cancellationToken: token);
                await UniTask.WaitUntil(() => !sheet.IsOut || IsCaringStarted, cancellationToken: token);
                if (IsCaringStarted) return;
            }
            else Debug.LogError("[CaringTutorialGuide] 資料（MonsterSheetView）がシーンに無いため、資料の段階を飛ばす。", this);

            var inventory = _player.GetComponent<PlayerInventory>();
            if (inventory != null)
            {
                ShowStep(view, marker, _pickUpStep, NearestItem(), 0f);
                while (!HasAnyItem(inventory) && !IsCaringStarted)
                {
                    // 歩き回るうちに一番近い道具が変わるので、少しずつ指し直す
                    await UniTask.Delay(TimeSpan.FromSeconds(_nearestItemRefreshInterval), cancellationToken: token);
                    marker.SetTarget(NearestItem());
                }
                if (IsCaringStarted) return;
            }
            else Debug.LogError("[CaringTutorialGuide] プレイヤーに PlayerInventory が無いため、道具の段階を飛ばす。", this);

            var firstAidBox = FindAnyObjectByType<FirstAidBox>();
            var firstAidUI = FindAnyObjectByType<FirstAidBoxUI>(FindObjectsInactive.Include);
            if (firstAidBox != null && firstAidUI != null)
            {
                ShowStep(view, marker, _firstAidStep, firstAidBox.transform, 0f);
                await UniTask.WaitUntil(() => firstAidUI.IsOpen || IsCaringStarted, cancellationToken: token);
                await UniTask.WaitUntil(() => !firstAidUI.IsOpen || IsCaringStarted, cancellationToken: token);
                if (IsCaringStarted) return;
            }
            else Debug.LogError("[CaringTutorialGuide] 救急箱（FirstAidBox / FirstAidBoxUI）が無いため、救急箱の段階を飛ばす。", this);

            var environment = RoomEnvironment.Instance;
            var acPanel = FindAnyObjectByType<TemperatureSwitch>();
            if (environment != null && acPanel != null)
            {
                // エアコンの電源か設定温度を一度でも変えたら次へ（どのボタンを押してもよい）
                bool wasOn = environment.IsACOn;
                float target = environment.TargetTemperature;
                ShowStep(view, marker, _temperatureStep, acPanel.transform, 0f);
                await UniTask.WaitUntil(() => environment.IsACOn != wasOn || !Mathf.Approximately(environment.TargetTemperature, target) || IsCaringStarted,
                    cancellationToken: token);
            }
            else Debug.LogError("[CaringTutorialGuide] RoomEnvironment かエアコン操作パネル（TemperatureSwitch）が無いため、室温の段階を飛ばす。", this);
        }

        /// <summary>プレイヤーに一番近い、床や棚に置かれている道具。手に持っている物（プレイヤーの子）は除く。</summary>
        private Transform NearestItem()
        {
            Transform nearest = null;
            float nearestSqr = float.MaxValue;
            foreach (var item in FindObjectsByType<WorldItemPickup>())
            {
                if (item.transform.IsChildOf(_player)) continue;
                float sqr = (item.transform.position - _player.position).sqrMagnitude;
                if (sqr >= nearestSqr) continue;
                nearestSqr = sqr;
                nearest = item.transform;
            }
            return nearest;
        }

        private void ShowStep(ObjectiveGuideView view, ObjectiveMarker marker, StepMessage step, Transform target, float delay)
        {
            view.Show(step.Title, FillKeys(step.Objective), step.Se, delay);
            marker.SetTarget(target);
        }

        private async UniTask WaitMovedAsync(CancellationToken token)
        {
            float moved = 0f;
            Vector3 last = _player.position;
            while (moved < _moveDistance && !IsCaringStarted)
            {
                await UniTask.Yield(PlayerLoopTiming.Update, token);
                Vector3 now = _player.position;
                moved += Vector3.ProjectOnPlane(now - last, Vector3.up).magnitude;
                last = now;
            }
        }

        private static bool HasAnyItem(PlayerInventory inventory)
        {
            for (int i = 0; i < PlayerInventory.SlotCount; i++)
            {
                if (inventory.GetItem(i) != null) return true;
            }
            return false;
        }

        // ── 世話中 ──

        private void HandleCaringStarted()
        {
            if (!TutorialSession.IsHintShown(CaringStartHintId))
                EnqueueHintAfterDelayAsync(CaringStartHintId, _caringStartHint, _caringStartHintDelay, this.GetCancellationTokenOnDestroy()).Forget();

            // 準備中に物を壊すなどして、勤務開始の時点で既にゴミがあれば説明する
            if (_environment != null && _environment.RoomGarbageLevel > 0f) EnqueueHint(TrashHintId, _trashHint);

            // 勤務開始の時点で付いているステータスは、付いた通知を受けられないのでここで拾う
            if (_targetStatus == null) return;
            foreach (var hint in _statusHints)
            {
                if (_targetStatus.HasStatus(hint.Status)) ShowStatusHint(hint.Status);
            }
        }

        /// <summary>退勤できるようになったら、残っている説明は出さない（もう役に立たない）。</summary>
        private void HandleExitReady() => _hintQueue.Clear();

        private void HandleStatusChanged(StatusType status, bool added)
        {
            if (added && AcceptsHints) ShowStatusHint(status);
        }

        private void ShowStatusHint(StatusType status)
        {
            foreach (var hint in _statusHints)
            {
                if (hint.Status != status) continue;
                EnqueueHint(StatusHintId(status), hint.Message);
                return;
            }
        }

        private void HandleGarbageAdded()
        {
            if (!AcceptsHints) return;
            EnqueueHint(TrashHintId, _trashHint);
        }

        private void HandleHealthChanged(float current, float max)
        {
            bool damaged = current < _lastHealth;
            _lastHealth = current;
            if (!damaged || !AcceptsHints) return;
            EnqueueHint(HitHintId, _hitHint);
        }

        /// <summary>待っている間に退勤などで出せなくなったら、出したことにしない（次の日にまた出す）。</summary>
        private async UniTaskVoid EnqueueHintAfterDelayAsync(string hintId, string message, float delay, CancellationToken token)
        {
            await UniTask.Delay(TimeSpan.FromSeconds(delay), cancellationToken: token);
            if (AcceptsHints) EnqueueHint(hintId, message);
        }

        /// <param name="showFirst">true なら待っている説明より先に、今出している説明を遮ってすぐ出す（遮った説明は直後に出し直す）</param>
        /// <param name="hintId">説明の識別名。もう出した説明・待っている説明と同じなら何もしない</param>
        private void EnqueueHint(string hintId, string message, bool showFirst = false)
        {
            if (TutorialSession.IsHintShown(hintId)) return;
            foreach (var queued in _hintQueue)
            {
                if (queued.id == hintId) return;
            }

            var entry = (hintId, FillKeys(message));
            if (showFirst)
            {
                _hintQueue.AddFirst(entry);
                _currentHintCts?.Cancel();
            }
            else _hintQueue.AddLast(entry);

            if (!_isShowingHints) ShowHintsAsync(this.GetCancellationTokenOnDestroy()).Forget();
        }

        /// <summary>
        /// 通知は1つずつしか出せない（新しい通知で差し替わる）ので、説明は順番に、読める時間をあけて出す。
        /// 間はゲーム内の時間で数える（ポーズ中に次の説明へ進まないように）。
        /// ジャンプスケアの間は画面が演出に使われているので、終わるまで出さない。
        /// </summary>
        private async UniTaskVoid ShowHintsAsync(CancellationToken token)
        {
            _isShowingHints = true;
            try
            {
                while (_hintQueue.Count > 0)
                {
                    await UniTask.WaitUntil(() => !IsJumpscarePlaying, cancellationToken: token);
                    if (_hintQueue.Count == 0) break;

                    var entry = _hintQueue.First.Value;
                    _hintQueue.RemoveFirst();
                    // 画面に出した時点で「出した」と記録する（退勤で捨てた説明は、次の日に起きたらまた出す）
                    TutorialSession.TryMarkHintShown(entry.id);
                    ScreenToast.Show(entry.text, ScreenToast.Kind.Info, _hintDuration);

                    _currentHintCts = CancellationTokenSource.CreateLinkedTokenSource(token);
                    bool interrupted = await UniTask.Delay(TimeSpan.FromSeconds(_hintDuration + _hintGap), cancellationToken: _currentHintCts.Token)
                        .SuppressCancellationThrow();
                    _currentHintCts.Dispose();
                    _currentHintCts = null;
                    token.ThrowIfCancellationRequested();

                    // 割り込まれた説明は読み切れていないので、割り込んだ説明の次に出し直す
                    if (interrupted && _hintQueue.First != null) _hintQueue.AddAfter(_hintQueue.First, entry);
                }
            }
            finally
            {
                _isShowingHints = false;
            }
        }

        private static bool IsJumpscarePlaying => JumpscareDirector.Instance != null && JumpscareDirector.Instance.IsPlaying;

        /// <summary>
        /// ジャンプスケアが終わったら、一度だけ隠しメッセージを出す。
        /// 終わった直後はゲームオーバー等で状態が変わっている途中のことがあるので、少し待ってから勤務中か確かめる。
        /// </summary>
        private void CheckJumpscareEnded()
        {
            bool playing = IsJumpscarePlaying;
            if (_wasJumpscarePlaying && !playing && !TutorialSession.IsHintShown(JumpscareHintId))
                ShowJumpscareHintAsync(this.GetCancellationTokenOnDestroy()).Forget();
            _wasJumpscarePlaying = playing;
        }

        private async UniTaskVoid ShowJumpscareHintAsync(CancellationToken token)
        {
            await UniTask.Delay(TimeSpan.FromSeconds(_jumpscareHintDelay), cancellationToken: token);
            var stateMachine = GameStateMachine.Instance;
            if (stateMachine != null && stateMachine.CurrentState != GameStateMachine.GameState.CaringPhase) return;
            EnqueueHint(JumpscareHintId, _jumpscareHint, showFirst: true);
        }

        // ── キーの名前 ──

        private string FillKeys(string text)
        {
            if (string.IsNullOrEmpty(text) || _playerInput == null) return text;

            string scheme = _playerInput.currentControlScheme;
            return text
                .Replace("{Move}", InputKeyLabels.OfComposite(_playerInput.actions.FindAction("Move"), scheme))
                .Replace("{Sheet}", KeyOf("MonsterSheet", scheme))
                .Replace("{Previous}", KeyOf("Previous", scheme))
                .Replace("{Next}", KeyOf("Next", scheme))
                .Replace("{PickUp}", KeyOf("PickUp", scheme))
                .Replace("{Drop}", KeyOf("Drop", scheme))
                .Replace("{Interact}", KeyOf("Interact", scheme));
        }

        private string KeyOf(string actionName, string scheme) => InputKeyLabels.Of(_playerInput.actions.FindAction(actionName), scheme);
    }
}
