using Cysharp.Threading.Tasks;
using System.Threading;
using UnityEngine;
using UnityEngine.AI;

namespace CaringFailures
{
    /// <summary>
    /// 世話対象「StillHuman」の行動を決定するクラス。
    /// 共通部分（各コンポーネントの参照・与ダメージ計算・環境への反応など）は
    /// BaseCaringTargetBehaviour が持ち、ここでは StillHuman 固有の
    /// 「ステータスに応じてどう行動するか」「ステータスによる効果」だけを扱う。
    /// </summary>
    [RequireComponent(typeof(StillHumanVisuals))]
    public class StillHumanBehaviour : BaseCaringTargetBehaviour
    {
        [Header("Items")]
        [Tooltip("排泄時に生成する排泄物プレハブ")]
        public GameObject ExcrementPrefab;

        [Header("Probabilities & Thresholds (0.0 ~ 1.0)")]
        [Tooltip("寝不足時に居眠り状態へ移行する確率")]
        [SerializeField] private float _napProbability = 0.2f;

        [Tooltip("暴走危機時に攻撃または破壊行動を起こす確率")]
        [SerializeField] private float _rampageActionProbability = 0.3f;

        [Tooltip("暴走危機の行動のうち、物への八つ当たりではなくプレイヤーへの行動を選ぶ確率（プレイヤーが近い場合のみ）")]
        [SerializeField] private float _rampagePlayerActionProbability = 0.5f;

        [Tooltip("噴火状態のとき、DetermineNextState で EruptionState へ遷移する確率")]
        [SerializeField] private float _eruptionChaseProbability = 0.7f;

        [Tooltip("ハイテンション時に喜びの舞を起こす確率")]
        [SerializeField] private float _danceProbability = 0.15f;

        [Tooltip("喜びの舞のダメージ区間・全身の当たり判定・移動の広さ")]
        [SerializeField] private StillHumanDanceSettings _dance = new StillHumanDanceSettings();

        [Tooltip("不潔時に体を掻くアニメーションを再生する確率")]
        [SerializeField] private float _scratchProbability = 0.3f;

        [Tooltip("暴走危機のとき、待機の区切りごとに地団太（両腕を交互に床へ叩きつける）を踏む確率。他の仕草より優先する")]
        [SerializeField] private float _stompProbability = 0.5f;

        [Tooltip("寝不足のとき、待機の区切りごとに寝かけの仕草（舟を漕ぐ）をする確率。他の仕草より優先する")]
        [SerializeField] private float _rowingProbability = 0.7f;

        [Tooltip("待機の区切りごとに、顔まわりのランダムな仕草（眼球を動かす・首を鳴らす・顎を揺らす）を行う確率")]
        [SerializeField] private float _idleActionProbability = 0.35f;

        [Header("視線")]
        [Tooltip("待機の区切りごとに、ふとプレイヤーの方を見る確率。" +
                 "常に見つめ続けると不自然なので、時々だけ見るようにする")]
        [SerializeField] private float _glanceAtPlayerProbability = 0.3f;

        [Tooltip("何かを見つめる時間（秒）。撫でられている間のように継続する場合は毎フレーム延長される")]
        [SerializeField] private float _lookDuration = 2.5f;

        [Tooltip("ルンルンの間、何かを見つめるときに首をかしげる角度（度）。逆に傾く場合は負の値にする")]
        [SerializeField] private float _cheerfulHeadTilt = 15f;

        [Tooltip("かまちょ時にランダム行動を起こす確率")]
        [SerializeField] private float _clingyActionProbability = 0.5f;

        [Tooltip("待機中に周囲の遊び道具を攻撃して遊ぶ確率（ToyData側の確率との掛け算）")]
        [SerializeField] private float _toyPlayProbability = 0.05f;

        [Tooltip("道具を探す範囲（広い半径）。AttackRange より大きい値にすることで遠くの道具にも歩いて向かいます")]
        [SerializeField] private float _toySearchRange = 8f;


        [Tooltip("次の行動として徘徊を選ぶ確率（残りは待機）")]
        [SerializeField] private float _wanderProbability = 0.6f;

        [Tooltip("ステージ開始時に寝不足を付与する確率")]
        [SerializeField] private float _initialSleepDeprivedProbability = 0.3f;

        [Header("Intervals (seconds)")]
        [Tooltip("プレイヤーや周囲の道具への近接チェックを行う間隔")]
        [SerializeField] private float _proximityCheckCooldown = 1.0f;

        [Tooltip("かまちょを付与する間隔")]
        [SerializeField] private float _clingyCheckInterval = 60f;

        [Tooltip("世話フェーズ開始から最初のかまちょ判定までの時間。長すぎると1日で一度も起きない")]
        [SerializeField] private float _clingyFirstCheckDelay = 20f;

        [Tooltip("かまちょを付与する確率（判定ごと）")]
        [SerializeField] private float _clingyGrantProbability = 0.25f;

        [Tooltip("かまちょ状態の継続時間")]
        [SerializeField] private float _clingyDuration = 30f;

        [Tooltip("空腹時、食事可能なら食事ステートへ移行する確率（判定ごと）")]
        [SerializeField] private float _eatingTransitionProbability = 0.6f;

        [Tooltip("排泄チェックの間隔")]
        [SerializeField] private float _excreteCheckInterval = 90f;

        [Tooltip("世話フェーズ開始から最初の排泄判定までの時間。長すぎると1日で一度も起きない")]
        [SerializeField] private float _excreteFirstCheckDelay = 30f;

        [Tooltip("排泄チェック時に実際に排泄する確率")]
        [SerializeField] private float _excreteProbability = 0.25f;

        [Header("Caring Tool Reaction")]
        [Tooltip("設置型の世話道具（ノレンバ等）へ反応（見つめる・殴る）する範囲")]
        [SerializeField] private float _caringToolReactionRange = 4f;

        [Tooltip("設置型の世話道具へ反応する確率（近接チェックごと）")]
        [SerializeField] private float _caringToolReactionProbability = 0.15f;

        [Header("ゲームオーバー（不満度Max）")]
        [Tooltip("プレイヤーを追いかける速さ（m/s）。歩く速さ（Walk Speed）より速くして逃げ切れないようにする")]
        [SerializeField] private float _gameOverChaseSpeed = 3.5f;

        [Tooltip("この距離（水平, m）まで近づいたらプレイヤーを捕まえる")]
        [SerializeField] private float _gameOverCatchRange = 2f;

        public float GameOverChaseSpeed => _gameOverChaseSpeed;
        public float GameOverCatchRange => _gameOverCatchRange;

        /// <summary>
        /// 歩きアニメーションへ渡す速さを上書きする（null で NavMeshAgent の速さに戻る）。
        /// 捕まえた後など、Agent の速さに関係なく歩く絵を止めておきたいときに 0 を入れる。
        /// </summary>
        public float? WalkAnimationSpeedOverride { get; set; }

        [Header("Passive Effect Rates")]
        [Tooltip("居眠り・ルンルン時の毎秒の不満度減少量")]
        [SerializeField] private float _dissatisfactionDecayBonus = 2f;

        [Tooltip("空腹・不潔・メランコリー時の毎秒の不満度上昇量")]
        [SerializeField] private float _dissatisfactionIncreasePenalty = 1f;

        /// <summary>
        /// 待機中に割り込ませる仕草。AvatarMask で首から上だけに適用されるため、
        /// ステートを変えずにトリガーを引くだけでよい。
        /// </summary>
        private static readonly int[] IdleActionHashes =
        {
            CommonAnimHashes.Action_Voice,
            StillHumanAnimHashes.Action_EyeMove,
            StillHumanAnimHashes.Action_NeckStretches,
            StillHumanAnimHashes.Action_JawShaking,
        };

        // States
        public StillHumanIdleState IdleState { get; private set; }
        public StillHumanWanderState WanderState { get; private set; }
        public StillHumanEruptionState EruptionState { get; private set; }

        public StillHumanAttackState PunchState { get; private set; }
        public StillHumanDanceState DanceState { get; private set; }
        public StillHumanNappingState NappingState { get; private set; }
        public StillHumanAngryWakeUpState AngryWakeUpState { get; private set; }
        public StillHumanSmashState SmashState { get; private set; }
        public StillHumanEatingState EatingState { get; private set; }
        public StillHumanExcreteState ExcreteState { get; private set; }
        public StillHumanToyPlayState ToyPlayState { get; private set; }

        public CaringTargetState NudgeState { get; private set; }
        public CaringTargetState GrabState { get; private set; }
        public StillHumanGameOverChaseState GameOverChaseState { get; private set; }

        /// <summary>捕まえた後の殺害演出。StillHuman のルートに付ける</summary>
        private StillHumanGameOverSequence _gameOverSequence;

        public override CaringTargetState DefaultState => IdleState;
        public override CaringTargetState JumpscareState => _jumpscareState;
        protected override CaringTargetState GameOverPursuitState => GameOverChaseState;

        private CaringTargetState _jumpscareState;

        /// <summary>世話フェーズ開始時の初期化を二重に行わないためのフラグ</summary>
        private bool _hasBegunCaring;

        private float _proximityCheckTimer;

        /// <summary>
        /// 食事中に頭をトレーへ伸ばす Rig（任意。組んでいる場合のみ存在する）。
        /// 有効化・無効化（AnimationEvent の呼び先）や伸ばす先の指定は、このプロパティ経由で
        /// Rig 自身のメソッドを直接呼ぶこと（CaringTargetGrabRig を _behaviour.GrabRig?.HoldGrab(...)
        /// と直接呼ぶのと同じやり方）。Rigging のオン・オフという責務をここへ持ち込まないよう、
        /// 転送用のメソッドは用意していない。
        /// 首が自由に伸びるのは StillHuman だけの設定なので、BaseCaringTargetBehaviour ではなく
        /// ここで解決する（CaringTargetGrabRig / CaringTargetLookAtRig と違い、共通基底には置かない）。
        /// </summary>
        public StillHumanNeckStretchRig NeckStretchRig { get; private set; }

        /// <summary>
        /// 怒り覚醒の叫ぶ区間で首（Neck）をプレイヤーへ向ける Rig（任意。組んでいる場合のみ存在する）。
        /// オン・オフはクリップの AnimationEvent が直接呼ぶ。行動側は中断時の後始末にだけ使う。
        /// </summary>
        public StillHumanNeckAimRig NeckAimRig { get; private set; }

        /// <summary>
        /// 喜びの舞の、暴れが大きくなる区間の始まり。喜びの舞クリップの AnimationEvent の受け口。
        /// ここからパンチと同じ威力・音になる。
        /// </summary>
        public void DanceStrongStart() => DanceState.SetStrongSection(true);

        /// <summary>
        /// 喜びの舞の、暴れが大きい区間の終わり。喜びの舞クリップの AnimationEvent の受け口。
        /// ここから小突きと同じ威力・音に戻る。
        /// </summary>
        public void DanceStrongEnd() => DanceState.SetStrongSection(false);

        /// <summary>
        /// 排泄物を生成し、清潔度を低下させ、部屋のゴミの量を増やし、プロテイン効果時なら効果を消す。
        /// 排泄のクリップの、排泄物が出るコマに置くアニメーションイベントの受け口。
        /// 排せつ音の AnimationSoundEvents.ExcrementDrop と同じ名前にして、1つのイベントで両方が出るようにしている。
        /// </summary>
        public void ExcrementDrop()
        {
            // 部屋のゴミの量は、生成された排泄物自身が足す（拾ったときに同じ量を引くため）
            if (ExcrementPrefab != null)
            {
                Object.Instantiate(ExcrementPrefab, transform.position, Quaternion.identity);
            }

            MessEmitter?.SplashExcrement();

            // 仕様「清潔度：排泄で減少」
            var species = Parameters.SpeciesData;
            if (species != null)
                Parameters.AddParameter(ParameterType.Cleanliness, -species.ExcreteCleanlinessLoss, ParameterChangeCause.Excrete);

            // プロテインの「排泄をしたら効果が消える」を反映（攻撃力上昇を解除）
            AttackDamageMultiplier = 1f;
        }

        /// <summary>
        /// 実際に眠っているか。居眠りステータスは眠り込む動き（Sleep_start）より先に付くため、
        /// 体が寝ているステート（Sleeping）に入るまでは、触っても起こしたことにしない。
        /// </summary>
        public bool IsAsleep => StatusController.HasStatus(StatusType.Napping)
                                && Visuals.IsBaseLayerPlaying(StillHumanAnimHashes.State_Sleeping, out _);

        protected override void Awake()
        {
            base.Awake();

            NeckStretchRig = GetComponentInChildren<StillHumanNeckStretchRig>(true);
            NeckAimRig = GetComponentInChildren<StillHumanNeckAimRig>(true);

            IdleState = new StillHumanIdleState(StateMachine, this);
            WanderState = new StillHumanWanderState(StateMachine, this);
            EruptionState = new StillHumanEruptionState(StateMachine, this);

            PunchState = new StillHumanAttackState(StateMachine, this);
            DanceState = new StillHumanDanceState(StateMachine, this, _dance);
            NappingState = new StillHumanNappingState(StateMachine, this);
            AngryWakeUpState = new StillHumanAngryWakeUpState(StateMachine, this);
            SmashState = new StillHumanSmashState(StateMachine, this);
            EatingState = new StillHumanEatingState(StateMachine, this);
            ExcreteState = new StillHumanExcreteState(StateMachine, this);
            ToyPlayState = new StillHumanToyPlayState(StateMachine, this);

            NudgeState = new StillHumanNudgeState(StateMachine, this);
            GrabState = new StillHumanGrabState(StateMachine, this);
            _jumpscareState = new JumpScareState(StateMachine, this);
            GameOverChaseState = new StillHumanGameOverChaseState(StateMachine, this);

            _gameOverSequence = GetComponent<StillHumanGameOverSequence>();

            // シフトで付くステータス（ShiftApplier.Start）を取りこぼさないよう、Start より前に購読する
            StatusController.OnStatusChanged += HandleStatusChanged;
        }

        protected override void Start()
        {
            base.Start();

            if (GameStateMachine.Instance != null)
                GameStateMachine.Instance.OnStateChanged += HandleGameStateChanged;

            RunPassiveEffectsAsync(this.GetCancellationTokenOnDestroy()).Forget();
            RunClingyGrantAsync(this.GetCancellationTokenOnDestroy()).Forget();
            RunExcreteCheckAsync(this.GetCancellationTokenOnDestroy()).Forget();

            // 検証用シーン等、GameStateMachine が無い場合はその場で行動を開始する
            if (GameStateMachine.IsCaringPhaseActive) BeginCaringPhase();
        }

        protected override void OnDestroy()
        {
            base.OnDestroy();

            if (GameStateMachine.Instance != null)
                GameStateMachine.Instance.OnStateChanged -= HandleGameStateChanged;

            StatusController.OnStatusChanged -= HandleStatusChanged;
            CancelClingyExpiry();
        }

        private void HandleGameStateChanged(GameStateMachine.GameState state)
        {
            if (state == GameStateMachine.GameState.CaringPhase) BeginCaringPhase();
        }

        /// <summary>
        /// ステータスの付与元（自然発生・薬・シフト）に関係なく必要な処理をここで行う。
        /// 付与元ごとに書くと、薬で付いたかまちょが解除されない等の抜けが出るため。
        /// </summary>
        private void HandleStatusChanged(StatusType status, bool isAdded)
        {
            if (status == StatusType.Clingy)
            {
                if (isAdded) StartClingyExpiry();
                else CancelClingyExpiry();
            }

            if (status == StatusType.Napping && isAdded) EnterNappingNow();

            if (status == StatusType.Cheerful) LookAtRig?.SetHeadTilt(isAdded ? _cheerfulHeadTilt : 0f);
        }

        /// <summary>
        /// 居眠りが付いたら、その場ですぐ眠らせる。
        /// 睡眠薬で付いた場合に次の行動決定まで待つと、眠っているはずの間も歩いたり攻撃したりしてしまう。
        /// 演出中（ジャンプスケア・ゲームオーバー）は割り込まない。演出の後の行動決定で眠り始める。
        /// </summary>
        private void EnterNappingNow()
        {
            if (!GameStateMachine.IsCaringPhaseActive || IsInJumpscare || IsGameOverInProgress) return;
            if (StateMachine.CurrentState == NappingState) return;

            StateMachine.ChangeState(NappingState);
        }

        private CancellationTokenSource _clingyExpiryCts;

        /// <summary>かまちょが付いてから Clingy Duration 秒（世話時間で数える）後に解除する。付き直したら数え直す。</summary>
        private void StartClingyExpiry()
        {
            CancelClingyExpiry();
            _clingyExpiryCts = CancellationTokenSource.CreateLinkedTokenSource(
                this.GetCancellationTokenOnDestroy());
            ExpireClingyAsync(_clingyExpiryCts.Token).Forget();
        }

        private void CancelClingyExpiry()
        {
            _clingyExpiryCts?.Cancel();
            _clingyExpiryCts?.Dispose();
            _clingyExpiryCts = null;
        }

        /// <summary>
        /// 世話時間が進んでいる間だけ数える。シフトで付いたかまちょは世話開始前に付くため、
        /// 実時間で数えると照明をつける前に切れてしまう。ジャンプスケア中も世話時間に含めない。
        /// </summary>
        private async UniTaskVoid ExpireClingyAsync(CancellationToken ct)
        {
            await WaitCaringSecondsAsync(_clingyDuration, ct);

            StatusController.RemoveStatus(StatusType.Clingy);
        }

        /// <summary>
        /// 世話時間が指定秒数ぶん進むまで待つ。照明をつける前（準備中）とジャンプスケア演出中は数えない。
        /// 実時間で待つと、準備に時間をかけただけで最初の判定が空振りしたり、演出中に時間が消費されたりするため。
        /// </summary>
        private static async UniTask WaitCaringSecondsAsync(float seconds, CancellationToken ct)
        {
            float elapsed = 0f;
            while (elapsed < seconds)
            {
                await UniTask.Yield(PlayerLoopTiming.Update, ct);
                if (GameStateMachine.IsCaringPhaseActive) elapsed += Time.deltaTime;
            }
        }

        /// <summary>
        /// 世話フェーズが始まった瞬間に一度だけ、初期ステータスの付与と行動開始を行う。
        /// 部屋の電気をつける前から動き出さないよう、ここまで行動を始めない。
        /// </summary>
        private void BeginCaringPhase()
        {
            if (_hasBegunCaring) return;
            _hasBegunCaring = true;

            if (Random.value < _initialSleepDeprivedProbability)
            {
                StatusController.AddStatus(StatusType.SleepDeprived);
                Debug.Log("[StillHumanBehaviour] 寝不足状態でステージ開始。");
            }

            StateMachine.ChangeState(IdleState);
        }

        private void Update()
        {
            // アニメーションの歩行速度反映。
            // ゲームオーバー中はアニメーションを演出用にロックしたまま、歩く速さだけを演出側の口から書く
            float walkSpeed = WalkAnimationSpeedOverride ?? Agent.velocity.magnitude;
            if (IsGameOverInProgress) Visuals.SetPerformanceFloat(StillHumanAnimHashes.Speed, walkSpeed);
            else Visuals.SetFloat(StillHumanAnimHashes.Speed, walkSpeed);

            if (!GameStateMachine.IsCaringPhaseActive) return;
            if (StateMachine.CurrentState != IdleState && StateMachine.CurrentState != WanderState) return;

            // 全身の仕草の途中で遊び・八つ当たり等の移動する行動へ移ると、仕草のまま滑って進む
            if (IsPlayingBodyGesture) return;

            // 毎フレームではなく一定間隔でのみ近接チェックを実行する
            _proximityCheckTimer -= Time.deltaTime;
            if (_proximityCheckTimer > 0f) return;

            _proximityCheckTimer = _proximityCheckCooldown;
            CheckProximityActions();
        }

        /// <summary>
        /// 現在のステータスフラグと設定確率に基づき、次に行う行動（ステート）を決定して遷移する。
        /// IdleState 内のタイマーから定期的に呼び出される。
        /// どの分岐を通っても必ずステートを切り替えること。
        /// 切り替えないまま抜けると、次に DetermineNextState を呼ぶ機会が失われて行動が止まる。
        /// </summary>
        public void DetermineNextState()
        {
            if (StatusController.HasStatus(StatusType.Napping))
            {
                StateMachine.ChangeState(NappingState);
                return;
            }

            if (StatusController.HasStatus(StatusType.SleepDeprived) && Random.value < _napProbability)
            {
                // 居眠りステートへの切り替えは、付与を受けた HandleStatusChanged が行う
                StatusController.AddStatus(StatusType.Napping);
                return;
            }

            if (StatusController.HasStatus(StatusType.RampageCrisis) && Random.value < _rampageActionProbability)
            {
                // 暴走危機：プレイヤーが近ければプレイヤーへ、そうでなければ物へ八つ当たりする
                if (IsPlayerInRange(1.5f) && Random.value < _rampagePlayerActionProbability)
                    StateMachine.ChangeState(PickPlayerTargetedAction());
                else
                    StateMachine.ChangeState(SmashState);
                return;
            }

            if (StatusController.HasStatus(StatusType.Eruption) && Random.value < _eruptionChaseProbability)
            {
                StateMachine.ChangeState(EruptionState);
                return;
            }

            // ハイテンション：喜びの舞（近づいたプレイヤーは巻き込まれてダメージを受ける）
            // 舞は移動するため、壁際など移動しきれない場所では舞わない（壁に止められると足が床を滑る）
            if (StatusController.HasStatus(StatusType.HighTension) && Random.value < _danceProbability && DanceState.CanDanceHere())
            {
                StateMachine.ChangeState(DanceState);
                return;
            }

            // 空腹時、食事可能な餌が容器にあれば食事ステートへ（居眠り中は既に上でreturnしているため対象外）
            if (StatusController.HasStatus(StatusType.Hungry) && Random.value < _eatingTransitionProbability && FoodContainer.HasAnyFood())
            {
                StateMachine.ChangeState(EatingState);
                return;
            }

            // ふとプレイヤーの方を見る。常時見つめるのではなく、時々視線を送る程度にする。
            // 見た直後に歩き出すと体の向きが変わって首の可動域から外れ、ちらっと見るだけで終わるため、
            // 見るときはその場に留まる（首が届かなければ待機ステートが体ごと振り向く）
            if (Random.value < _glanceAtPlayerProbability)
            {
                GlanceAtPlayer();
                StateMachine.ChangeState(IdleState);
                return;
            }

            if (Random.value < _wanderProbability)
            {
                StateMachine.ChangeState(WanderState);
                return;
            }

            // ここから先は待機を続ける場合のみ。
            // 体を使う仕草（掻く）は全身アニメーションなので、歩きと重ねると
            // 「移動しながら別の動作をする」状態になる。待機のときだけ出す。
            PlayIdleGesture();
            StateMachine.ChangeState(IdleState);
        }

        /// <summary>プレイヤーをしばらく（Look Duration 秒）見つめます。</summary>
        public void GlanceAtPlayer() => LookAtPlayer(_lookDuration);

        /// <summary>
        /// 待機中に割り込ませる仕草を再生する。
        /// 暴走危機なら地団太を、寝不足なら寝かけ（舟を漕ぐ）を、不潔なら体を掻く動作を優先し、そうでなければ顔まわりの仕草を出す。
        /// 地団太を最優先にするのは、暴走危機が化け物の反応で気づける唯一の手掛かりだから。
        /// </summary>
        private void PlayIdleGesture()
        {
            if (StatusController.HasStatus(StatusType.RampageCrisis) && Random.value < _stompProbability)
            {
                PlayStomp();
                return;
            }

            if (StatusController.HasStatus(StatusType.SleepDeprived) && Random.value < _rowingProbability)
            {
                Visuals.SetTrigger(StillHumanAnimHashes.Action_Rowing);
                return;
            }

            if (StatusController.HasStatus(StatusType.Dirty) && Random.value < _scratchProbability)
            {
                Visuals.SetTrigger(StillHumanAnimHashes.Dirty_Scratch);
                return;
            }

            if (Random.value < _idleActionProbability)
            {
                Visuals.SetTrigger(IdleActionHashes[Random.Range(0, IdleActionHashes.Length)]);
            }
        }

        /// <summary>
        /// プレイヤーとの距離や周囲のオブジェクト（遊び道具・設置型の世話道具）を確認し、
        /// 近接時に発動すべき行動があれば割り込み実行する。
        /// </summary>
        private void CheckProximityActions()
        {
            if (TargetPlayer != null && IsPlayerInRange())
            {
                if (StatusController.HasStatus(StatusType.Eruption))
                {
                    StateMachine.ChangeState(PunchState);
                    return;
                }

                if (StatusController.HasStatus(StatusType.Clingy) && Random.value < _clingyActionProbability)
                {
                    ExecuteClingyAction();
                    return;
                }
            }

            // 光の点はプレイヤーが意図して見せているものなので、置いてある道具より先に見る
            if (TryStartLaserPlay()) return;
            if (TryStartToyPlay()) return;

            CheckCaringToolReaction();
        }

        /// <summary>
        /// 周囲に遊びたい道具があれば、遊ぶステートへ移る。
        ///
        /// 移動は遊ぶステートが持つ。待機のまま目的地だけ与えると、
        /// 待機アニメーションのまま滑って進み、到着判定もこの近接チェックの間隔（既定1秒）
        /// でしか行われず、道具を押しのけながら歩き続けてしまうため。
        /// </summary>
        /// <returns>遊ぶステートへ移った場合は true</returns>
        private bool TryStartToyPlay()
        {
            Collider[] hits = Physics.OverlapSphere(transform.position, _toySearchRange);
            foreach (var hit in hits)
            {
                var toy = hit.GetComponentInParent<BaseToyBehaviour>();
                if (toy == null || !toy.CanPlay) continue;

                // まず世話対象側の確率を引き、続いて道具固有の確率を引く
                if (Random.value >= _toyPlayProbability) continue;
                if (Random.value >= toy.AutonomousPlayProbability) continue;

                // 経路を引くのは重いので、確率に当たった道具だけ確かめる
                if (!CanReach(toy.PlayFocus.position)) continue;

                ToyPlayState.SetPlayTarget(toy);
                StateMachine.ChangeState(ToyPlayState);
                Debug.Log($"[StillHumanBehaviour] 遊び道具 {toy.name} で遊びに行く。", toy);
                return true;
            }

            return false;
        }

        /// <summary>
        /// プレイヤーがレーザーポインターを照らしていれば、光の点で遊ぶステートへ移る。
        ///
        /// 光の点は床や壁に映るだけでコライダーを持たないため、道具探索の OverlapSphere では
        /// 見つけられない。点いている間だけ存在するものなので、道具側から直接参照させる。
        /// 反応するのはこの遊ぶステートの中だけで、他のステート中は光を無視する。
        /// </summary>
        /// <returns>遊ぶステートへ移った場合は true</returns>
        private bool TryStartLaserPlay()
        {
            var laser = LaserPointerTool.ActiveLaser;
            if (laser == null || !laser.CanPlay || laser.PlayFocus == null) return false;

            // 別の部屋の壁を照らしている場合まで反応させない
            if (Vector3.Distance(transform.position, laser.PlayFocus.position) > _toySearchRange) return false;

            // 置き道具と同じく、世話対象側の確率と道具固有の確率を順に引く
            if (Random.value >= _toyPlayProbability) return false;
            if (Random.value >= laser.AutonomousPlayProbability) return false;

            ToyPlayState.SetPlayTarget(laser);
            StateMachine.ChangeState(ToyPlayState);
            Debug.Log("[StillHumanBehaviour] レーザーポインターの光の点に反応した。", laser);
            return true;
        }

        /// <summary>
        /// 地団太（両腕を交互に床へ叩きつける全身の動き）を再生する。
        /// 床を叩いたコマの破片は、クリップの AnimationEvent（StompImpact）から CaringTargetMessEmitter が落とす。
        /// 全身アニメーションなので、移動中に呼ばないこと（待機中か、移動を止めたステートから呼ぶ）。
        /// </summary>
        public void PlayStomp() => Visuals.SetTrigger(StillHumanAnimHashes.Action_Stomp);

        /// <summary>
        /// 待機中に割り込む全身の仕草（地団太・寝かけ・体を掻く）を再生中か。
        /// 再生中に歩き出すと、その場の動きのまま床を滑って移動して見える。
        /// </summary>
        public bool IsPlayingBodyGesture =>
            Visuals.IsBaseLayerPlaying(StillHumanAnimHashes.State_Stomp, out _)
            || Visuals.IsBaseLayerPlaying(StillHumanAnimHashes.State_LackOfSleep, out _)
            || Visuals.IsBaseLayerPlaying(StillHumanAnimHashes.State_BodyScratch, out _);

        /// <summary>
        /// 待機ステートへ入って移動を止めてから、仕草のトリガーを引く（確率抽選を待たずに出す確認・撮影用）。
        /// 歩いている最中にトリガーだけ引くと、全身の仕草のまま歩き続けて床を滑る。
        /// </summary>
        public void PlayGestureInPlace(int triggerHash)
        {
            StateMachine.ChangeState(IdleState);
            Visuals.SetTrigger(triggerHash);
        }

        /// <summary>
        /// 攻撃アニメーションを1つ選んで再生する。
        ///
        /// 遊ぶときも八つ当たりのときも同じ3種から選ぶ。
        /// 場面ごとに決め打ちにすると、特定のモーション（突き刺し等）が
        /// 実質まったく出なくなる。
        /// </summary>
        /// <returns>再生する攻撃のステート。再生し終えるまで待つときに使う</returns>
        public int PlayAttackAnimation()
        {
            int[] attacks =
            {
                StillHumanAnimHashes.Attack_Punch,
                StillHumanAnimHashes.Attack_Stabbing,
                StillHumanAnimHashes.Attack_Sweep,
            };

            int[] states =
            {
                StillHumanAnimHashes.State_Punch,
                StillHumanAnimHashes.State_Stabbing,
                StillHumanAnimHashes.State_Sweep,
            };

            AttackKind[] kinds = { AttackKind.Punch, AttackKind.Stab, AttackKind.Sweep };

            int index = Random.Range(0, attacks.Length);
            HitResolver.BeginAttack(kinds[index]);

            // ゲームオーバーの追跡中（壁を殴る）はアニメーションが演出用にロックされているため、演出側の口から出す
            if (IsGameOverInProgress) Visuals.SetPerformanceTrigger(attacks[index]);
            else Visuals.SetTrigger(attacks[index]);
            Debug.Log($"[StillHumanBehaviour] 攻撃モーション {index} を再生（0=パンチ 1=突き刺し 2=薙ぎ払い）。");
            return states[index];
        }

        /// <summary>
        /// 設置型の世話道具（ノレンバ等）が近くにあれば、ランダムで見つめたり殴ったりします。
        /// 殴られたときの効果は道具側の OnHitByMonster が担当します。
        /// </summary>
        private void CheckCaringToolReaction()
        {
            if (Random.value >= _caringToolReactionProbability) return;

            Collider[] hits = Physics.OverlapSphere(transform.position, _caringToolReactionRange);
            foreach (var hit in hits)
            {
                var tool = hit.GetComponentInParent<BaseCaringToolBehaviour>();
                // 壊れた道具の破片も親を遡ると元の道具に行き着くため、壊れた物には反応しない。
                // お世話部屋の外の道具には反応しない（外に置けば殴られずに済む、というズルを防ぐ）
                if (tool == null || tool.IsBroken || !tool.CanTargetReact || !tool.IsInCareRoom) continue;

                // 反応の仕方（追う・見つめる・殴る）と時間を道具側が持っていれば、遊ぶステートで続けて反応する。
                // 首だけ向ける下の方式は、待機・歩行の都合ですぐ視線が外れてしまう
                if (tool is IPlayTarget playTarget)
                {
                    if (!playTarget.CanPlay || !CanReach(playTarget.PlayFocus.position)) continue;

                    ToyPlayState.SetPlayTarget(playTarget);
                    StateMachine.ChangeState(ToyPlayState);
                    Debug.Log($"[StillHumanBehaviour] {tool.name} に反応した。", tool);
                    break;
                }

                // 腕の届かない道具は見つめるだけにする。殴りに行くと届かない所で空振りし続ける
                if (Random.value < 0.5f || !CanReach(tool.transform.position))
                {
                    // じっと見つめる（首だけなので移動中でも成立する。ステートは変えない）
                    LookAt(tool.transform, _lookDuration);
                    Debug.Log($"[StillHumanBehaviour] {tool.name} をじっと見つめている。", tool);
                }
                else
                {
                    // 殴る動作は全身アニメーションなので、必ず移動を持つステートへ委ねる。
                    // ここで直接トリガーを引くと、歩きながら殴る状態になる。
                    // 効果は腕が実際に触れたときに AttackHitResolver が適用する。
                    SmashState.SetPreferredTarget(tool.transform);
                    StateMachine.ChangeState(SmashState);
                }
                break;
            }
        }

        /// <summary>
        /// かまちょ状態の際のアクション（小突き・掴み・ジャンプスケア）から一つをランダムに選択して実行します。
        ///
        /// ジャンプスケアだけは7日間での回数に上限があるため、ステートを直接切り替えず
        /// JumpscareScheduler へ要求する。演出の進行（カメラ・テレポート・部屋の封鎖）は
        /// JumpscareDirector が持ち、ここからステートを触ってはいけない。
        /// 上限などで出せなかった場合は、かまちょの行動そのものが無くならないよう小突き・掴みへ回す。
        /// </summary>
        private void ExecuteClingyAction()
        {
            int r = Random.Range(0, 3);
            if (r == 2 && JumpscareScheduler.RequestJumpscare()) return;

            StateMachine.ChangeState(r == 0 ? NudgeState : GrabState);
        }

        /// <summary>
        /// プレイヤーへ向ける行動（殴る・小突く・掴む）から一つをランダムに選びます。
        /// 仕様書の暴走危機の項に、殴打に加えて「左腕で小突く」「掴んで移動不可にする」が
        /// 挙げられているため、暴走危機でもこの3つから抽選します。
        /// </summary>
        private CaringTargetState PickPlayerTargetedAction()
        {
            int r = Random.Range(0, 3);
            if (r == 0) return NudgeState;
            if (r == 1) return GrabState;
            return PunchState;
        }

        /// <summary>
        /// 叫び終えて追跡を始める直前の準備。
        /// 普段は Area Mask を CareRoom だけにして世話部屋に閉じ込めている。追跡中だけ全エリアを歩けるようにする。
        /// 隣の部屋との間は隔てる壁（PartitionWall）の区画の NavMeshObstacle が塞いでいるので、壊した穴からしか入れない。
        /// </summary>
        protected override void OnGameOverPursuitStarting()
        {
            Agent.areaMask = NavMesh.AllAreas;
            ChaseQueryFilter = new NavMeshQueryFilter { agentTypeID = Agent.agentTypeID, areaMask = NavMesh.AllAreas };
        }

        /// <summary>
        /// 追いかけていたプレイヤーを捕まえた。掴んで持ち上げ、突き刺す演出（StillHumanGameOverSequence）へ渡す。
        /// 演出のコンポーネントが無い場合は、その場で殺す（演出無しでゲームオーバーになる）。
        /// </summary>
        public override void OnPlayerCaught()
        {
            if (_gameOverSequence == null || TargetPlayer == null)
            {
                Debug.LogError($"[{name}] StillHumanGameOverSequence が付いていないため、殺害演出を出せない。" +
                               "演出無しでゲームオーバーにする。", this);
                base.OnPlayerCaught();
                return;
            }

            _gameOverSequence.Begin(TargetPlayer);
        }

        /// <summary>追跡中に NavMesh へ問い合わせるときの条件（化け物の Agent Type・全エリア）</summary>
        public NavMeshQueryFilter ChaseQueryFilter { get; private set; }

        /// <summary>捕まえて殺害演出に入っているか</summary>
        public bool HasCaughtPlayer => _gameOverSequence != null && _gameOverSequence.IsPlaying;

        /// <summary>捕まえた後の殺害演出（付いていなければ null）。デバッグパネルの確認用操作に使う</summary>
        public StillHumanGameOverSequence GameOverSequence => _gameOverSequence;

        /// <summary>
        /// デバッグ用。叫びと追跡を飛ばして、その場で捕まえた扱いにし、殺害演出だけを再生する（カメラの見え方の確認用）。
        /// </summary>
        public void DebugPlayCatchSequence()
        {
            BeginGameOver(skipStartAnimation: true);
            OnPlayerCaught();
        }

        /// <summary>
        /// 1秒ごとに、StillHuman のステータスによる受動的なパラメータ変動を処理します。
        /// 温度や部屋の汚れといった環境への反応は種類によらず共通のため、
        /// CaringTargetParameters 側が担当します。
        /// </summary>
        private async UniTaskVoid RunPassiveEffectsAsync(CancellationToken ct)
        {
            while (!ct.IsCancellationRequested)
            {
                // 1秒待機（各設定値は「毎秒の変動量」として扱う）
                await UniTask.Delay(System.TimeSpan.FromSeconds(1f), cancellationToken: ct);
                if (!GameStateMachine.IsCaringPhaseActive) continue;

                bool isNapping = StatusController.HasStatus(StatusType.Napping);

                // 居眠り・ルンルンは不満度がより速く減少する。
                // 自然減少を速めるものなので、自然減少と同じく上昇の原因がある間は効かせない
                // （効かせると、空腹などの上昇と打ち消し合って不満度が動かなくなる）
                if (isNapping || StatusController.HasStatus(StatusType.Cheerful))
                {
                    Parameters.AddNaturalDrift(ParameterType.Dissatisfaction, -_dissatisfactionDecayBonus,
                        ParameterChangeCause.RestfulStatus);
                }

                // 居眠り中は他の不満度上昇をすべて無視する
                if (isNapping) continue;

                if (StatusController.HasStatus(StatusType.Hungry))
                {
                    // グルメ性格：空腹による不満度上昇が激しい
                    Parameters.AddParameter(ParameterType.Dissatisfaction,
                        _dissatisfactionIncreasePenalty * Personality.GourmetHungryDissatisfactionMultiplier,
                        ParameterChangeCause.Hungry);
                }

                if (StatusController.HasStatus(StatusType.Dirty))
                {
                    // きれい好き性格：不潔による不満度上昇が激しい
                    Parameters.AddParameter(ParameterType.Dissatisfaction,
                        _dissatisfactionIncreasePenalty * Personality.CleanlyDirtyDissatisfactionMultiplier,
                        ParameterChangeCause.Dirty);
                }

                if (StatusController.HasStatus(StatusType.Melancholy))
                {
                    Parameters.AddParameter(ParameterType.Dissatisfaction, _dissatisfactionIncreasePenalty,
                        ParameterChangeCause.Melancholy);
                }
            }
        }

        /// <summary>
        /// 一定時間ごとに確率でかまちょ（Clingy）ステータスを付与します。
        /// 解除は付与元を問わず ExpireClingyAsync が行う。ここでは解除されるまで次の判定を待つだけ。
        /// </summary>
        private async UniTaskVoid RunClingyGrantAsync(CancellationToken ct)
        {
            float waitSeconds = _clingyFirstCheckDelay;

            while (!ct.IsCancellationRequested)
            {
                await WaitCaringSecondsAsync(waitSeconds, ct);

                waitSeconds = _clingyCheckInterval;

                // すでにかまちょ付与中は再付与しない
                if (StatusController.HasStatus(StatusType.Clingy)) continue;

                // 甘えん坊性格：かまちょになりやすい
                float clingyProbability = _clingyGrantProbability * Personality.SpoiledClingyProbabilityMultiplier;
                if (Random.value >= clingyProbability) continue;

                StatusController.AddStatus(StatusType.Clingy);
                Debug.Log("[StillHumanBehaviour] かまちょ付与。");

                await UniTask.WaitUntil(() => !StatusController.HasStatus(StatusType.Clingy), cancellationToken: ct);
            }
        }

        /// <summary>
        /// 一定間隔ごとに確率で排泄ステートへ移行します（部屋の汚染要因の一つ）。
        /// 噴火・居眠り・かまちょ行動等の重要なステートを中断しないよう、
        /// Idle/Wander中のみ割り込みます。
        /// </summary>
        private async UniTaskVoid RunExcreteCheckAsync(CancellationToken ct)
        {
            float waitSeconds = _excreteFirstCheckDelay;

            while (!ct.IsCancellationRequested)
            {
                await WaitCaringSecondsAsync(waitSeconds, ct);

                waitSeconds = _excreteCheckInterval;

                bool isIdleOrWander = StateMachine.CurrentState == IdleState || StateMachine.CurrentState == WanderState;
                if (isIdleOrWander && Random.value < _excreteProbability)
                {
                    StateMachine.ChangeState(ExcreteState);
                }
            }
        }
    }
}
