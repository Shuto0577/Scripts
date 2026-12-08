using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Assertions;

namespace CaringFailures
{
    /// <summary>
    /// 世話対象AIの抽象基底クラス。
    /// すべての世話対象種類はこのクラスを継承する。
    /// 外部システム（餌・薬・世話道具・遊び道具・汚れシステム等）はこの型を通じてアクセスすることで、
    /// 特定の世話対象実装への直接依存を避け、拡張性を確保する。
    ///
    /// 世話対象の種類によらず共通する要素（各コンポーネントの参照解決、プレイヤーとの距離判定、
    /// 与ダメージ計算、遊びによる効果量、お世話部屋の内外判定）はここで解決する。
    /// 種類ごとに異なるのは「どう行動するか（ステート遷移）」と「ステータスによる効果」であり、
    /// それらだけを派生クラスが担当する。
    /// </summary>
    [RequireComponent(typeof(CaringTargetParameters))]
    [RequireComponent(typeof(CaringTargetStatus))]
    [RequireComponent(typeof(CaringTargetStateMachine))]
    [RequireComponent(typeof(CaringTargetPersonality))]
    [RequireComponent(typeof(NavMeshAgent))]
    public abstract class BaseCaringTargetBehaviour : MonoBehaviour
    {
        /// <summary>お世話部屋の床に設定する NavMesh エリア名。部屋の内外判定に使う。</summary>
        private const string CareRoomAreaName = CareRoomArea.AreaName;

        /// <summary>NavMesh エリアを引くときの許容距離。足元から少し離れていても拾えるようにする。</summary>
        private const float CareRoomSampleRadius = 1.0f;

        [Header("Movement & Combat")]
        [Tooltip("歩行速度（仕様上走る処理はないため単一の速度のみ使用）")]
        public float WalkSpeed = 1.5f;

        [Tooltip("攻撃や行動が当たるプレイヤーとの距離")]
        public float AttackRange = 2.0f;

        [Tooltip("壁際・角など、歩ける床の外にある物（遊び道具・壊せる物）を叩きに行くとき、" +
                 "床の端から物まで腕が届くとみなす水平距離（m）。これを超える物は遊び・八つ当たりの相手に選ばない。" +
                 "正面の当たり判定（HitDetector_Front）が前方約1.9mまでなので、止まり際のずれと物の大きさの分だけ短くする")]
        [SerializeField, Min(0.1f)] private float _itemReach = 1.7f;

        [Tooltip("基本攻撃力。実際に与えるダメージは CalculateDamageToPlayer() が算出する")]
        public float AttackDamage = 25f;

        [Tooltip("正面攻撃や掴みの際、プレイヤーへ向き直る速さ（度/秒）")]
        [SerializeField] private float _turnToPlayerSpeed = 360f;

        [Tooltip("見つめたい相手が首の可動域の外にいるとき、立ち止まったまま体ごと向き直る速さ（度/秒）。" +
                 "攻撃時の向き直りより遅くして、気付いて振り向く程度の速さにする")]
        [SerializeField] private float _lookTurnSpeed = 150f;

        [Tooltip("移動目標の手前で止まる距離。0のままだと相手にめり込むまで歩き続けるため、" +
                 "起動時に NavMeshAgent へこの値を設定する")]
        [SerializeField] private float _stoppingDistance = 1.5f;

        [Tooltip("デブ状態のときの与ダメージ倍率")]
        [SerializeField] private float _fatDamageMultiplier = 1.5f;

        [Header("Play Effects")]
        [Tooltip("メランコリー状態のときの遊び効果の倍率（仕様：遊びによる効果が激減する）")]
        [SerializeField] private float _melancholyPlayEffectMultiplier = 0.1f;

        [Header("References")]
        public PlayerStats TargetPlayer;
        public PlayerLocomotion TargetPlayerController;

        /// <summary>パラメータ管理コンポーネント（喜怒哀楽・清潔度・満腹度・不満度）</summary>
        public CaringTargetParameters Parameters { get; private set; }

        /// <summary>ステータス管理コンポーネント</summary>
        public CaringTargetStatus StatusController { get; private set; }

        /// <summary>ステートマシンコンポーネント</summary>
        public CaringTargetStateMachine StateMachine { get; private set; }

        /// <summary>ビジュアル管理コンポーネント（アニメーション）</summary>
        public CaringTargetVisuals Visuals { get; private set; }

        /// <summary>NavMeshAgent（移動制御）</summary>
        public NavMeshAgent Agent { get; private set; }

        /// <summary>性格（個体差）管理コンポーネント</summary>
        public CaringTargetPersonality Personality { get; private set; }

        /// <summary>食べこぼし・排泄の飛び散りなど、自分が撒き散らす汚れの発生元（任意）</summary>
        public CaringTargetMessEmitter MessEmitter { get; private set; }

        /// <summary>攻撃の当たり判定を管理するコンポーネント（任意）</summary>
        public AttackHitResolver HitResolver { get; private set; }

        /// <summary>掴んだ相手へ腕を固定する Rig（任意。腕の Rig を組んでいる種類のみ）</summary>
        public CaringTargetGrabRig GrabRig { get; private set; }

        /// <summary>対象を見つめる首の Rig（任意。首の Rig を組んでいる種類のみ）</summary>
        public CaringTargetLookAtRig LookAtRig { get; private set; }

        /// <summary>プロテイン等による攻撃力の一時的な倍率（1.0が基準）。排泄で元に戻る。</summary>
        public float AttackDamageMultiplier { get; set; } = 1f;

        /// <summary>
        /// 単発行動が終わったときに戻る基本ステート（待機など）。
        /// 共通ステート（CaringTargetTimedActionState）から遷移先として参照される。
        /// </summary>
        public abstract CaringTargetState DefaultState { get; }

        /// <summary>
        /// ジャンプスケア演出中に入るステート。演出内容は種類ごとに異なるため派生クラスが用意する。
        /// 演出の開始・終了は JumpscareDirector が決めるので、このステートは自分から抜けないこと。
        /// </summary>
        public abstract CaringTargetState JumpscareState { get; }

        /// <summary>
        /// 不満度Maxで叫び終えた後に追いかけるステート。追い方は種類ごとに違うため派生クラスが用意する。
        /// null（追跡を持たない種類）なら、叫んだ後は基本ステートへ戻るだけになる。
        /// </summary>
        protected virtual CaringTargetState GameOverPursuitState => null;

        /// <summary>お世話部屋を表す NavMesh エリアのマスク。Start で一度だけ解決する。</summary>
        private int _careRoomAreaMask;

        /// <summary>不満度Maxになった瞬間の叫び（全種類共通）</summary>
        private CaringTargetGameOverStartState _gameOverStartState;

        /// <summary>不満度Maxのゲームオーバー（叫び・追跡・殺害演出）が始まっているか</summary>
        private bool _hasBegunGameOver;

        protected virtual void Awake()
        {
            Parameters = GetComponent<CaringTargetParameters>();
            StatusController = GetComponent<CaringTargetStatus>();
            StateMachine = GetComponent<CaringTargetStateMachine>();
            _gameOverStartState = new CaringTargetGameOverStartState(StateMachine, this);
            Agent = GetComponent<NavMeshAgent>();
            Personality = GetComponent<CaringTargetPersonality>();
            Visuals = GetComponent<CaringTargetVisuals>();
            MessEmitter = GetComponent<CaringTargetMessEmitter>();
            HitResolver = GetComponent<AttackHitResolver>();

            // Rig は Rig 用の子オブジェクトへまとめて付けることもあるため、子まで探す
            GrabRig = GetComponentInChildren<CaringTargetGrabRig>(true);
            LookAtRig = GetComponentInChildren<CaringTargetLookAtRig>(true);

            Assert.IsNotNull(Visuals, $"[{name}] CaringTargetVisuals が無いため、アニメーションを再生できない。");

            // Inspector の Stopping Distance が0のままだと相手にめり込むまで歩いてしまう
            Agent.stoppingDistance = _stoppingDistance;

            StateMachine.StateExited += HandleStateExited;
        }

        /// <summary>
        /// どの行動から切り替わっても、攻撃の当たり判定と威力を必ず元に戻す。
        /// 判定はアニメーションイベントで切り替えるため、攻撃の途中でジャンプスケア・居眠り・ゲームオーバーに
        /// 切られると、無効化のイベントが来ないまま判定が残ってしまう。
        /// </summary>
        private void HandleStateExited()
        {
            if (HitResolver != null) HitResolver.EndAttack();
        }

        protected virtual void Start()
        {
            ResolveTargetPlayer();
            _careRoomAreaMask = ResolveCareRoomAreaMask();
            Parameters.OnDissatisfactionMaxed += HandleDissatisfactionMaxed;
        }

        protected virtual void OnDestroy()
        {
            if (Parameters != null) Parameters.OnDissatisfactionMaxed -= HandleDissatisfactionMaxed;
            if (StateMachine != null) StateMachine.StateExited -= HandleStateExited;
        }

        private void HandleDissatisfactionMaxed() => BeginGameOver();

        /// <summary>
        /// プレイヤーが指定範囲内にいるかどうかを判定します。
        /// </summary>
        /// <param name="rangeMultiplier">AttackRange に対する判定倍率</param>
        public bool IsPlayerInRange(float rangeMultiplier = 1f)
        {
            if (TargetPlayer == null) return false;

            float distance = Vector3.Distance(transform.position, TargetPlayer.transform.position);
            return distance <= (AttackRange * rangeMultiplier);
        }

        /// <summary>
        /// 移動を完全に止めます。
        ///
        /// NavMeshAgent は経路を持ったままだと、どのステートにいても歩き続ける。
        /// 「歩くステート以外では位置が動かない」ことを守るため、
        /// 移動しないステートに入ったら必ずこれを呼ぶこと。
        /// 残っている速度も消さないと、経路だけ消しても滑って進んでしまう。
        /// </summary>
        public void StopMovement()
        {
            RestoreStoppingDistance();
            if (!Agent.isOnNavMesh) return;

            Agent.ResetPath();
            Agent.velocity = Vector3.zero;
            Agent.isStopped = true;
        }

        /// <summary>
        /// 指定位置の近く（水平距離で range 以内）に着いたかを返します。
        ///
        /// 距離だけで判定すると、Agent が Stopping Distance ぴったりで止まったときや、
        /// 相手が壁際・物の上など NavMesh の外にあるときに永久に「着かない」まま
        /// タイムアウトし、近寄って見つめるだけで何もせず去る動きになっていた。
        /// そのため、経路の終点まで歩ききった（これ以上近づけない）場合も着いたとみなす。
        /// ただし終点から腕（Item Reach）が届かない相手は着いたとみなさない。歩ける床から遠い相手
        /// （部屋の外・高い棚の上など）は経路が手前で途切れ、そこで殴り始めて空振りし続けていたため。
        /// 終点まで歩ききるのは MoveIntoReach で近づいたときだけ（MoveTo は Stopping Distance の手前で止まる）。
        /// 高さは無視する。床に置かれた物と腰の高さの原点では、真横に立っても距離が縮まらないため。
        /// </summary>
        public bool HasReached(Vector3 position, float range)
        {
            if (IsHorizontallyWithin(transform.position, position, range)) return true;

            return Agent.isOnNavMesh && Agent.hasPath && !Agent.pathPending
                   && Agent.remainingDistance <= Agent.stoppingDistance + ArrivalTolerance
                   && IsHorizontallyWithin(Agent.pathEndPosition, position, _itemReach);
        }

        /// <summary>経路の終点に着いたとみなす、Stopping Distance からの許容量（m）。減速しきれず手前で止まる分</summary>
        private const float ArrivalTolerance = 0.2f;

        /// <summary>
        /// 指定位置の物まで歩いて行き、腕（Item Reach）が届くか。遊び・八つ当たりの相手を選ぶときに使う。
        /// 届かない物を選ぶと、近づけないまま諦めては選び直すことを繰り返す。
        /// 歩ける床（Area Mask の内側）のうち物の真下からいちばん近い点を探し、そこまで経路がつながっているかで判定する。
        /// 高さは HasReached と同じく無視する（真下の点で探すのはそのため）。
        /// </summary>
        public bool CanReach(Vector3 position)
        {
            if (!Agent.isOnNavMesh) return false;
            if (!TryFindReachFloor(position, out Vector3 floor)) return false;

            _reachPath ??= new NavMeshPath();
            return Agent.CalculatePath(floor, _reachPath) && _reachPath.status == NavMeshPathStatus.PathComplete;
        }

        /// <summary>CanReach の経路の入れ物。呼ぶたびに確保し直さないよう使い回す</summary>
        private NavMeshPath _reachPath;

        /// <summary>
        /// 物の真下からいちばん近い、歩ける床（Area Mask の内側）の点を探す。
        /// その点から腕（Item Reach）が届かない物は false。
        /// </summary>
        private bool TryFindReachFloor(Vector3 position, out Vector3 floor)
        {
            floor = default;
            Vector3 below = new Vector3(position.x, transform.position.y, position.z);
            if (!NavMesh.SamplePosition(below, out NavMeshHit hit, _itemReach, CareRoomQueryFilter(Agent.areaMask))) return false;
            if (!IsHorizontallyWithin(hit.position, position, _itemReach)) return false;

            floor = hit.position;
            return true;
        }

        /// <summary>
        /// 物を叩く・すぐそばで見るために、腕が届く所まで歩く。移動するステートだけが毎フレーム呼ぶこと。
        ///
        /// 物が NavMesh の外（壁際・角・家具の上）にあると、普段の Stopping Distance では経路の終点の手前で止まる。
        /// 角の物では約2.7m離れたまま殴り、正面の当たり判定（約1.9m）が届かず空振りしていた。
        /// そのため、物の真下からいちばん近い歩ける点を目的地にし、Stopping Distance を外してそこまで歩ききる。
        /// 物が開けた床にある場合は、呼び出し側が HasReached で AttackRange に入った時点で止める（めり込まない）。
        /// Stopping Distance は次の MoveTo か StopMovement で元に戻る。
        /// </summary>
        public void MoveIntoReach(Vector3 position)
        {
            if (!Agent.isOnNavMesh) return;

            if (!_isMovingIntoReach)
            {
                _isMovingIntoReach = true;
                _stoppingDistanceBeforeReach = Agent.stoppingDistance;
                Agent.stoppingDistance = 0f;
            }

            StartWalking(TryFindReachFloor(position, out Vector3 floor) ? floor : position, WalkSpeed);
        }

        private bool _isMovingIntoReach;
        private float _stoppingDistanceBeforeReach;

        private void RestoreStoppingDistance()
        {
            if (!_isMovingIntoReach) return;

            _isMovingIntoReach = false;
            Agent.stoppingDistance = _stoppingDistanceBeforeReach;
        }

        private static bool IsHorizontallyWithin(Vector3 from, Vector3 to, float range)
        {
            Vector3 offset = to - from;
            offset.y = 0f;
            return offset.sqrMagnitude <= range * range;
        }

        /// <summary>
        /// 指定位置へ歩き出す。移動するステートだけが呼ぶこと。
        /// </summary>
        public void MoveTo(Vector3 destination) => MoveTo(destination, WalkSpeed);

        /// <summary>指定した速さ（m/s）で指定位置へ歩き出す。追いかけるときのように歩く速さと違う場合に使う。</summary>
        public void MoveTo(Vector3 destination, float speed)
        {
            if (!Agent.isOnNavMesh) return;

            RestoreStoppingDistance();
            StartWalking(destination, speed);
        }

        private void StartWalking(Vector3 destination, float speed)
        {
            Agent.isStopped = false;
            Agent.speed = speed;
            Agent.SetDestination(destination);
        }

        /// <summary>
        /// 指定した対象を一定時間見つめる。首の Rig が無い種類では何も起きない。
        /// いま何を相手にしているかと視線を一致させるため、行動側から呼ぶ。
        /// </summary>
        public void LookAt(Transform target, float duration, bool lockTarget = false) => LookAtRig?.LookAt(target, duration, lockTarget);

        /// <summary>プレイヤーの目を一定時間見つめる。首の Rig が無い種類では何も起きない。</summary>
        public void LookAtPlayer(float duration, bool lockTarget = false) => LookAtRig?.LookAtPlayer(duration, lockTarget);

        /// <summary>
        /// 距離・角度・居眠りといった注視の制限を無視するかを切り替える。
        /// 「何があってもプレイヤーを見つめ続ける」ジャンプスケア演出で使う。
        /// </summary>
        public void SetIgnoreLookRestrictions(bool ignore) => LookAtRig?.SetIgnoreLookRestrictions(ignore);

        /// <summary>
        /// プレイヤーの方へ体を向ける。
        /// 仕様上の「正面パンチ」「正面突き刺し」「正面薙ぎ払い」は正面に当たり判定が出るため、
        /// 攻撃・小突き・掴みの実行中はこれを毎フレーム呼んで向きを合わせる。
        /// NavMeshAgent は停止中に向きを変えないため、ここで直接回す。
        /// </summary>
        public void FacePlayer()
        {
            if (TargetPlayer == null) return;
            FaceTarget(TargetPlayer.transform.position);
        }

        /// <summary>
        /// 指定した位置の方へ体を向ける。
        /// </summary>
        /// <param name="position">向きたい位置</param>
        /// <param name="instant">
        /// true なら一度の呼び出しで向き切る。毎フレーム呼べない単発の行動（道具を叩く等）で使う。
        /// </param>
        public void FaceTarget(Vector3 position, bool instant = false)
        {
            RotateTowards(position, instant ? float.MaxValue : _turnToPlayerSpeed);
        }

        /// <summary>
        /// 立ち止まっている間に毎フレーム呼ぶ。見つめたい相手が首の可動域の外にいれば、体ごとそちらへ向き直る。
        /// 首だけで追う方式では、真横や背後の相手を見ようとした瞬間に可動域から外れて視線が切れ、
        /// ちらっと見るだけになってしまう。
        /// </summary>
        public void TurnBodyTowardLookTarget()
        {
            if (LookAtRig == null || !LookAtRig.IsTargetOutsideNeckAngle) return;
            RotateTowards(LookAtRig.CurrentAimPoint, _lookTurnSpeed);
        }

        private void RotateTowards(Vector3 position, float degreesPerSecond)
        {
            Vector3 direction = position - transform.position;
            direction.y = 0f;
            if (direction.sqrMagnitude < 0.0001f) return;

            Quaternion look = Quaternion.LookRotation(direction);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, look, degreesPerSecond * Time.deltaTime);
        }

        /// <summary>
        /// プレイヤーへ与えるダメージを算出します。
        /// デブ補正・プロテイン補正・「人想い」性格補正はすべてここで掛けるため、
        /// 呼び出し側（AttackHitResolver 等）はこれらを個別に考慮しなくてよい。
        /// </summary>
        /// <param name="attackMultiplier">攻撃ごとの威力倍率（小突きのような弱い攻撃で1未満を指定する）</param>
        public float CalculateDamageToPlayer(float attackMultiplier = 1f)
        {
            float damage = AttackDamage * attackMultiplier * AttackDamageMultiplier;

            if (StatusController.HasStatus(StatusType.Fat)) damage *= _fatDamageMultiplier;
            damage *= Personality.EmpatheticDamageMultiplier;

            return damage;
        }

        /// <summary>
        /// 物（遊び道具・壊れる物）へ与えるダメージを算出します。
        /// デブと「人想い」は仕様上「プレイヤーに与えるダメージ」への補正なので掛けない
        /// （掛けると人想いで遊び道具が長持ちし、デブで早く壊れてしまう）。
        /// プロテインは「攻撃力」そのものの補正なので掛ける。
        /// </summary>
        /// <param name="attackMultiplier">攻撃ごとの威力倍率（小突きのような弱い攻撃で1未満を指定する）</param>
        public float CalculateDamageToObject(float attackMultiplier = 1f)
            => AttackDamage * attackMultiplier * AttackDamageMultiplier;

        /// <summary>
        /// 遊び道具による効果を適用します。
        /// 「メランコリー中は遊びの効果が激減する」「遊び好き性格は効果が大きくなる」は
        /// 道具ごとに実装すると必ず抜けが出るため、遊びの効果は必ずこのメソッドを通すこと。
        /// </summary>
        public void ApplyPlayEffect(ParameterType type, float amount)
        {
            float multiplier = Personality.PlayLoverEffectMultiplier;

            if (StatusController.HasStatus(StatusType.Melancholy))
                multiplier *= _melancholyPlayEffectMultiplier;

            Parameters.AddParameter(type, amount * multiplier, ParameterChangeCause.Play);
        }

        /// <summary>
        /// ジャンプスケア演出の行動を開始します。JumpscareDirector から呼ばれます。
        /// 演出位置への移動・部屋の封鎖・照明・カメラは演出側（JumpscareStage 等）が担当するため、
        /// ここでは行動の切り替えだけを行います。
        /// </summary>
        public void BeginJumpscare()
        {
            // 演出の絵と行動を外から書き換えられないよう、アニメーションとステートを両方ロックする。
            // ロックしないと、撫でられて表情が変わる・暴走危機の反撃で殴るステートへ移る、といった
            // 割り込みで演出が壊れる。
            Visuals.LockForPerformance();

            StateMachine.ChangeState(JumpscareState);
            StateMachine.Lock();
        }

        /// <summary>ジャンプスケア演出を終え、通常の行動へ戻します。</summary>
        public void EndJumpscare()
        {
            // 演出中にゲームオーバーの追跡が始まっていたら、そちらを優先する（ロックを外して待機へ戻さない）
            if (IsGameOverInProgress) return;

            StateMachine.Unlock();
            StateMachine.ChangeState(DefaultState);

            Visuals.UnlockFromPerformance();
        }

        /// <summary>
        /// ジャンプスケア演出中かどうか。
        /// 演出中は外からの干渉を一切受け付けないため、インタラクトを弾く判定に使います。
        /// </summary>
        public bool IsInJumpscare => StateMachine.CurrentState == JumpscareState;

        /// <summary>
        /// 今の行動がジャンプスケアの割り込みを許すか（攻撃・掴み・喜びの舞の途中なら false）。
        /// JumpscareDirector が演出を始めてよいかの判断に使う。
        /// </summary>
        public bool AllowsJumpscareInterrupt => StateMachine.CurrentState == null || StateMachine.CurrentState.AllowsJumpscareInterrupt;

        /// <summary>
        /// 不満度Maxのゲームオーバーを始める（不満度Maxになった瞬間に呼ばれる。デバッグパネルからも呼ばれる）。
        /// その場でプレイヤーへ首を向けて叫び（CaringTargetGameOverStartState）、叫び終わってから追いかける。
        ///
        /// もう引き返せない状態なので、不満度をMaxのまま固定し、世話を打ち切る
        /// （GameStateMachine.EndCaring。時間・AI の定期処理・次のジャンプスケアがまとめて止まり、以後再開しない）。
        /// 強制終了でその日からやり直せないよう、セーブもここで消す。
        /// 叫び・追跡のステートはロックし、他の行動へは移らせない。
        /// </summary>
        /// <param name="skipStartAnimation">叫びを飛ばしてすぐ追跡へ移る（デバッグで殺害演出だけを確かめる用）</param>
        public void BeginGameOver(bool skipStartAnimation = false)
        {
            if (_hasBegunGameOver) return;
            _hasBegunGameOver = true;

            Debug.Log($"[{name}] 不満度Max。叫んでから、プレイヤーを捕まえるまで追いかける。");

            Parameters.LockDissatisfactionAtMax();
            GameStateMachine.EndCaring();
            SaveCoordinator.DeleteSave();

            // ジャンプスケアの最中なら打ち切り、プレイヤーと世話対象を演出前の位置へ戻してから始める。
            // 演出の位置のまま始めると、演出の終わりに後始末で瞬間移動させられ、捕まえた後でも引き離される
            if (JumpscareDirector.Instance != null) JumpscareDirector.Instance.AbortForGameOver();

            // ジャンプスケア中はステートがロックされているため、先に外して割り込む
            StateMachine.Unlock();
            SetIgnoreLookRestrictions(false);

            // アニメーションはゲームオーバーの最後（叫び・追跡・殺害演出）まで演出用にロックしたままにする。
            // 外すと状態異常の表情（怒り顔等）や撫でられた反応が掛け直され、演出が台無しになる。
            // ロックの時点で表情のフラグと予約済みの単発の動きも消す
            Visuals.LockForPerformance();

            if (skipStartAnimation)
            {
                StartGameOverPursuit();
                return;
            }

            StateMachine.ChangeState(_gameOverStartState);
            StateMachine.Lock();
        }

        /// <summary>
        /// 叫び終えて、プレイヤーを追い始める。CaringTargetGameOverStartState から呼ばれる。
        /// </summary>
        public void StartGameOverPursuit()
        {
            // ステートだけ切り替えのために一度外す。アニメーションのロックは外さない
            // （追跡中の歩く速さや壁殴りは、演出側の書き込み口から書く）
            StateMachine.Unlock();

            CaringTargetState pursuit = GameOverPursuitState;
            if (pursuit == null)
            {
                Debug.LogError($"[{name}] 不満度Maxで追いかけるステートが無いため、基本ステートへ戻る。", this);
                StopMovement();
                StateMachine.ChangeState(DefaultState);
                return;
            }

            OnGameOverPursuitStarting();
            StateMachine.ChangeState(pursuit);
            StateMachine.Lock();
        }

        /// <summary>追跡のステートへ移る直前の準備（世話部屋の外まで歩けるようにする等）。種類ごとに必要なら上書きする。</summary>
        protected virtual void OnGameOverPursuitStarting() { }

        /// <summary>
        /// 不満度Maxで追いかけていたプレイヤーを捕まえたときに呼ぶ。殺害演出を始め、プレイヤーを殺す。
        /// ゲームオーバーの確定（暗転・停止・画面）は、体力0を受けた GameOverHandler が行う。
        ///
        /// 専用の殺害演出を持たない種類では、その場で体力を0にする。
        /// 演出を持つ種類は上書きし、演出の終わり（突き刺さって暗転した後など）で Kill を呼ぶこと。
        /// </summary>
        public virtual void OnPlayerCaught()
        {
            if (TargetPlayer == null)
            {
                Debug.LogError($"[{name}] 追っているプレイヤーが不明なため、捕まえても殺せない。", this);
                return;
            }

            TargetPlayer.Kill();
        }

        /// <summary>
        /// 不満度Maxのゲームオーバー（叫び・追跡・殺害演出）が始まっているか。
        /// 始まった後は撫でる・洗う等の干渉を受け付けない（StillHumanInteractable 等が見る）
        /// </summary>
        public bool IsGameOverInProgress => _hasBegunGameOver;

        /// <summary>お世話部屋の NavMesh エリアのマスク。徘徊先をお世話部屋の中に限るのに使う</summary>
        public int CareRoomAreaMask => _careRoomAreaMask;

        /// <summary>
        /// この化け物の Agent Type の NavMesh だけを対象にした問い合わせ条件。
        /// シーンには普段用と追跡用（別の Agent Type）の NavMesh があるため、
        /// Agent Type を指定せずに問い合わせると、もう一方の NavMesh の点が返ることがある。
        /// </summary>
        public NavMeshQueryFilter CareRoomQueryFilter(int areaMask)
            => new NavMeshQueryFilter { agentTypeID = Agent.agentTypeID, areaMask = areaMask };

        /// <summary>
        /// プレイヤーがお世話部屋の NavMesh エリア（"CareRoom"）上にいるかどうかを判定する。
        /// 噴火時の追跡や徘徊中の追従を、部屋の外まで続けないための判定に使用する。
        /// </summary>
        public bool IsPlayerOnCareRoomNavMesh()
        {
            if (TargetPlayer == null) return false;

            return NavMesh.SamplePosition(TargetPlayer.transform.position, out _, CareRoomSampleRadius, CareRoomQueryFilter(_careRoomAreaMask));
        }

        private void ResolveTargetPlayer()
        {
            if (TargetPlayer == null) TargetPlayer = FindAnyObjectByType<PlayerStats>();

            if (TargetPlayer == null)
            {
                Debug.LogError($"[{name}] PlayerStats が見つからないため、プレイヤーに関わる行動が一切行えない。");
                return;
            }

            if (TargetPlayerController == null) TargetPlayerController = TargetPlayer.GetComponent<PlayerLocomotion>();
        }

        /// <summary>
        /// お世話部屋を表す NavMesh エリアのマスクを解決する。
        /// エリア名が未定義の場合、GetAreaFromName は -1 を返し、そのままシフトすると
        /// 全く別のエリアのマスクになってしまう（判定が常に false になる）ため、ここで検出する。
        /// また、世話対象自身は必ずお世話部屋の中にいるはずなので、自分の足元でエリアを引けない場合は
        /// 床にエリアが設定されていない（またはベイクされていない）と判断する。
        /// どちらの場合も部屋の内外を判定できないため、全エリアをお世話部屋として扱い動作は継続させる。
        /// </summary>
        private int ResolveCareRoomAreaMask()
        {
            int area = NavMesh.GetAreaFromName(CareRoomAreaName);
            if (area < 0)
            {
                Debug.LogError($"[{name}] NavMesh エリア \"{CareRoomAreaName}\" が未定義のため、お世話部屋の内外を判定できない。" +
                               "Navigation の Areas に追加すること。暫定的に全エリアをお世話部屋として扱う。");
                return NavMesh.AllAreas;
            }

            int mask = 1 << area;
            if (!NavMesh.SamplePosition(transform.position, out _, CareRoomSampleRadius, CareRoomQueryFilter(mask)))
            {
                Debug.LogError($"[{name}] お世話部屋の床に \"{CareRoomAreaName}\" エリアが設定されていない（未ベイクの可能性）ため、" +
                               "お世話部屋の内外を判定できない。暫定的に全エリアをお世話部屋として扱う。");
                return NavMesh.AllAreas;
            }

            return mask;
        }
    }
}
