using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Assertions;
using UnityEngine.Pool;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// クラゲボスの行動の司令塔。ステージの周りを浮いて左右に回り(<see cref="KurageBossOrbitMover"/>)、
    /// 触手の突き・地面からの触手・わっか投げを使い分ける。
    ///
    /// 各攻撃の中身はステート(States/)と、攻撃ごとの部品(地面の触手・わっか・拘束)が持つ。
    /// ここは攻撃の選択と、部品どうしのつなぎ(わっかが捕まえたら拘束し、ボスは待機する等)だけを行う。
    /// </summary>
    [RequireComponent(typeof(EnemyStatus))]
    [RequireComponent(typeof(EnemyHpPhaseTracker))]
    [RequireComponent(typeof(KurageBossOrbitMover))]
    [RequireComponent(typeof(KurageBossSounds))]
    [RequireComponent(typeof(KurageBossHaloRing))]
    [RequireComponent(typeof(KurageBossRingRestraint))]
    [RequireComponent(typeof(KurageBossStabReach))]
    [RequireComponent(typeof(KurageBossStabEffects))]
    public sealed class KurageBossController : EnemyBaseController
    {
        [Header("周回")]
        [SerializeField]
        private KurageBossOrbitSettings _orbit = new();

        [Tooltip("正面をステージへ向け直す速さ（度/秒）。突きで向きを変えた後に戻る速さ")]
        [SerializeField]
        private float _turnSpeed = 90f;

        [Header("HPの段階")]
        [Tooltip("HPの段階（EnemyHpPhaseTracker）ごとの行動の値。段階の数と同じだけ並べる")]
        [SerializeField]
        private KurageBossPhaseSettings[] _phaseSettings = new KurageBossPhaseSettings[]
        {
            // 第1段階
            new KurageBossPhaseSettings(
                orbitDurationRange: new Vector2(2f, 4f),
                speedUpProbability: 0f,
                turnProbability: 0f,
                doubleAttackProbability: 0f
            ),
            // 第2段階
            new KurageBossPhaseSettings(
                orbitDurationRange: new Vector2(1.5f, 3f),
                speedUpProbability: 0.35f,
                turnProbability: 0.25f,
                doubleAttackProbability: 0.25f
            ),
            // 第3段階
            new KurageBossPhaseSettings(
                orbitDurationRange: new Vector2(1f, 2.2f),
                speedUpProbability: 0.5f,
                turnProbability: 0.5f,
                doubleAttackProbability: 0.5f
            ),
        };

        [Header("攻撃の選びやすさ（重み）")]
        [SerializeField]
        private float _stabWeight = 3f;

        [SerializeField]
        private float _tentacleWeight = 2f;

        [SerializeField]
        private float _ringWeight = 1.5f;

        [Tooltip(
            "直前と同じ攻撃の重みに掛ける倍率（0〜1）。同じ攻撃が続いて行動が読まれないようにする。2回続いた攻撃は3回目には選ばない"
        )]
        [SerializeField, Range(0f, 1f)]
        private float _repeatWeightScale = 0.4f;

        [Header("触手の突き")]
        [SerializeField]
        private KurageBossStabSettings _stab = new();

        [Tooltip("突きの触手の先端に付けた当たり判定")]
        [SerializeField]
        private EnemyMeleeHitbox _stabHitbox;

        [Header("地面からの触手")]
        [Tooltip("地面から出す触手のプレハブ")]
        [SerializeField]
        private KurageBossGroundTentacle _groundTentaclePrefab;

        [Tooltip("出し方のパターン。使うたびにこの中からランダムに選ぶ")]
        [SerializeField]
        private KurageBossTentaclePattern[] _tentaclePatterns;

        [Tooltip("一度使ってから次に使えるまで（秒）")]
        [SerializeField]
        private float _tentacleCooldown = 8f;

        [Header("わっか投げ")]
        [Tooltip("一度使ってから次に使えるまで（秒）")]
        [SerializeField]
        private float _ringCooldown = 15f;

        // 1回の攻撃で同時に出る触手の数の目安。これを超えて戻ってきた分は破棄する
        private const int TentaclePoolCapacity = 12;
        private const int TentaclePoolMaxSize = 16;

        // 地面の触手は攻撃のたびに作って消さず、ここで使い回す
        private ObjectPool<KurageBossGroundTentacle> _tentaclePool;
        private System.Action<KurageBossGroundTentacle> _releaseTentacle;

        private float _nextTentacleTime;
        private float _nextRingTime;

        // 直前の攻撃と、それが何回続いたか。同じ攻撃の偏りを防ぐのに使う
        private readonly AttackRepeatHistory<KurageBossAttackKind> _attackHistory = new();

        /// <summary>今の攻撃が終わった後に、もう1回攻撃を続けるか。</summary>
        private bool _followUpPending;

        private EnemyHpPhaseTracker _phase;

        private KurageBossPhaseSettings CurrentPhase => _phaseSettings[_phase.CurrentPhaseIndex];

        public KurageBossOrbitMover Mover { get; private set; }
        public KurageBossSounds Sounds { get; private set; }
        public KurageBossHaloRing Halo { get; private set; }
        public KurageBossRingRestraint Restraint { get; private set; }

        /// <summary>周回の速さと向きの設定。</summary>
        public KurageBossOrbitSettings Orbit => _orbit;

        /// <summary>触手の突きの設定。</summary>
        public KurageBossStabSettings Stab => _stab;

        public float SpeedUpProbability => CurrentPhase.SpeedUpProbability;
        public Vector2 OrbitDurationRange => CurrentPhase.OrbitDurationRange;
        public float TurnProbability => CurrentPhase.TurnProbability;
        public float DoubleAttackProbability => CurrentPhase.DoubleAttackProbability;
        public float TurnSpeed => _turnSpeed;
        public EnemyMeleeHitbox StabHitbox => _stabHitbox;
        public KurageBossStabReach StabReach { get; private set; }
        public KurageBossStabEffects StabEffects { get; private set; }

        public override bool IsAttacking =>
            currentState
                is KurageBossStabState
                    or KurageBossTentacleSummonState
                    or KurageBossRingThrowState;

        protected override void Awake()
        {
            base.Awake();
            Assert.IsNotNull(Player, $"{name}: Player タグの付いたプレイヤーが見つかりません");
            Assert.IsNotNull(_stabHitbox, $"{name}: 突きの当たり判定が設定されていません");
            Assert.IsNotNull(
                _groundTentaclePrefab,
                $"{name}: 地面の触手のプレハブが設定されていません"
            );
            Assert.IsTrue(
                _tentaclePatterns != null && _tentaclePatterns.Length > 0,
                $"{name}: 地面の触手のパターンが1つも設定されていません"
            );

            Mover = GetComponent<KurageBossOrbitMover>();
            Sounds = GetComponent<KurageBossSounds>();
            Halo = GetComponent<KurageBossHaloRing>();
            Restraint = GetComponent<KurageBossRingRestraint>();
            StabReach = GetComponent<KurageBossStabReach>();
            StabEffects = GetComponent<KurageBossStabEffects>();
            _phase = GetComponent<EnemyHpPhaseTracker>();
            Assert.AreEqual(
                _phase.PhaseCount,
                _phaseSettings.Length,
                $"{name}: 段階ごとの行動の値（_phaseSettings）の数が、HPの段階の数と合っていません"
            );

            _releaseTentacle = ReleaseTentacle;
            _tentaclePool = new ObjectPool<KurageBossGroundTentacle>(
                createFunc: () => Instantiate(_groundTentaclePrefab),
                actionOnGet: tentacle => tentacle.gameObject.SetActive(true),
                actionOnRelease: tentacle => tentacle.gameObject.SetActive(false),
                actionOnDestroy: tentacle =>
                {
                    if (tentacle != null)
                        Destroy(tentacle.gameObject);
                },
                defaultCapacity: TentaclePoolCapacity,
                maxSize: TentaclePoolMaxSize
            );
        }

        protected override void OnDestroy()
        {
            base.OnDestroy();
            _tentaclePool?.Dispose();
        }

        /// <summary>地面の触手を指定の位置から出す。戻り切った触手はプールへ返って次の攻撃で使い回す。</summary>
        /// <param name="sweep">突き出した後に、プレイヤーの方へ薙ぎ払うか</param>
        public void SpawnGroundTentacle(Vector3 position, bool sweep)
        {
            KurageBossGroundTentacle tentacle = _tentaclePool.Get();
            tentacle.transform.SetPositionAndRotation(position, Quaternion.identity);
            tentacle.Begin(Status, Sounds, Restraint, Player.transform, sweep, _releaseTentacle);
        }

        private void ReleaseTentacle(KurageBossGroundTentacle tentacle)
        {
            // ボスが消えた後に戻ってきた分は、返す先が無いので破棄する
            if (this == null)
                Destroy(tentacle.gameObject);
            else
                _tentaclePool.Release(tentacle);
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            Halo.Caught += OnHaloCaught;
            Restraint.Escaped += OnRestraintEscaped;
            Restraint.Released += OnRestraintReleased;

            // イベントの強制戦闘なので、プレイヤーに気付いていない段階は無く、出てきた時から常に戦闘中
            SetAlerted(true);
            ForcedBattleEnemyRegistry.Register(this);
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            Halo.Caught -= OnHaloCaught;
            Restraint.Escaped -= OnRestraintEscaped;
            Restraint.Released -= OnRestraintReleased;
            ForcedBattleEnemyRegistry.Unregister(this);
        }

        protected override void Start()
        {
            base.Start();
            ChangeState(new KurageBossOrbitState(this));
        }

        /// <summary>周回を終えた時に呼ぶ。2連続にするかを抽選し、使える攻撃の中から重みで選んで始める。</summary>
        public void StartNextAttack()
        {
            bool canTentacle = Time.time >= _nextTentacleTime;
            bool canRing = Time.time >= _nextRingTime && Halo.IsOnHead;

            _followUpPending = Random.value < DoubleAttackProbability;
            StartWeightedAttack(canTentacle, canRing);
        }

        /// <summary>
        /// 攻撃ステートが終わった時に呼ぶ。2連続が決まっていれば2回目を始め、なければ周回に戻る。
        /// 2回目の内容は、1回目の間に変わった状況(わっかの有無)を反映するためここで選ぶ。
        /// </summary>
        public void FinishAttack()
        {
            if (!_followUpPending || !AutoAttacks)
            {
                ChangeState(new KurageBossOrbitState(this));
                return;
            }

            _followUpPending = false;
            // 2回目はクールダウンを無視する。ただし、わっかは1つしかないので頭上にある時だけ投げられる。
            // 触手を2回続けると地面が触手で埋まって避け場所が無くなるため、触手の後に触手は出さない
            StartWeightedAttack(
                canTentacle: _attackHistory.Last != KurageBossAttackKind.Tentacles,
                canRing: Halo.IsOnHead
            );
        }

        /// <summary>使える攻撃の中から重みで1つ選び、クールダウンを入れて始める。直前と同じ攻撃は選ばれにくくする。</summary>
        private void StartWeightedAttack(bool canTentacle, bool canRing)
        {
            float stab = RepeatAdjustedWeight(KurageBossAttackKind.Stab, _stabWeight);
            float tentacle = canTentacle
                ? RepeatAdjustedWeight(KurageBossAttackKind.Tentacles, _tentacleWeight)
                : 0f;
            float ring = canRing
                ? RepeatAdjustedWeight(KurageBossAttackKind.Ring, _ringWeight)
                : 0f;
            // 使える攻撃が続けて出した突きしか無い時は、偏りを防ぐより攻撃が止まらないことを優先する
            if (stab + tentacle + ring <= 0f)
                stab = _stabWeight;
            int picked = WeightedChoice.Pick(
                stackalloc float[] { tentacle, ring, stab },
                Random.value
            );

            if (picked == 0)
            {
                _nextTentacleTime = Time.time + _tentacleCooldown;
                _attackHistory.Record(KurageBossAttackKind.Tentacles);
                ChangeState(new KurageBossTentacleSummonState(this));
                return;
            }
            if (picked == 1)
            {
                _nextRingTime = Time.time + _ringCooldown;
                // わっかは投げた後も飛び続け、捕まえるのが次の攻撃の最中になりうる。
                // その時に出した地面の触手が拘束中のプレイヤーに当たらないよう、わっかの後は続けない
                _followUpPending = false;
                _attackHistory.Record(KurageBossAttackKind.Ring);
                ChangeState(new KurageBossRingThrowState(this));
                return;
            }
            _attackHistory.Record(KurageBossAttackKind.Stab);
            ChangeState(new KurageBossStabState(this));
        }

        /// <summary>直前に続けて出した攻撃ほど重みを下げる。2回続いた攻撃は0にする。</summary>
        private float RepeatAdjustedWeight(KurageBossAttackKind kind, float weight)
        {
            int repeats = _attackHistory.RepeatsOf(kind);
            if (repeats == 0)
                return weight;
            return repeats >= 2 ? 0f : weight * _repeatWeightScale;
        }

        /// <summary>周回の後に自分で攻撃を選ぶか。デバッグで攻撃を1つずつ確かめる時は止める。</summary>
        public bool AutoAttacks { get; set; } = true;

        /// <summary>ボスに並べた地面の触手の出し方。</summary>
        public IReadOnlyList<KurageBossTentaclePattern> TentaclePatterns => _tentaclePatterns;

        /// <summary>今のステートの名前(デバッグ表示用)。</summary>
        public string CurrentStateName => currentState != null ? currentState.GetType().Name : "-";

        /// <summary>
        /// 指定した攻撃をすぐに始める(デバッグ用)。倒れている・わっかで締めている間は始めない。
        /// わっか投げは、わっかが頭上に戻っていなければ始めない。
        /// </summary>
        /// <param name="tentaclePattern">地面の触手を出す時の出し方。null なら並べた中から選ぶ</param>
        /// <returns>始められたか</returns>
        public bool TryStartAttack(
            KurageBossAttackKind attack,
            KurageBossTentaclePattern tentaclePattern = null
        )
        {
            if (currentState is KurageBossDeathState or KurageBossIdleState)
                return false;

            // デバッグで単発の攻撃を確かめる時に、前の抽選結果で2回目が出ないようにする
            _followUpPending = false;

            switch (attack)
            {
                case KurageBossAttackKind.Stab:
                    ChangeState(new KurageBossStabState(this));
                    return true;
                case KurageBossAttackKind.Tentacles:
                    ChangeState(new KurageBossTentacleSummonState(this, tentaclePattern));
                    return true;
                case KurageBossAttackKind.Ring:
                    if (!Halo.IsOnHead)
                        return false;
                    ChangeState(new KurageBossRingThrowState(this));
                    return true;
            }
            return false;
        }

        /// <summary>地面の触手の出し方をパターンの中から1つ選ぶ。</summary>
        public KurageBossTentaclePattern PickTentaclePattern() =>
            _tentaclePatterns[Random.Range(0, _tentaclePatterns.Length)];

        /// <summary><see cref="KurageBossAnimationEventRelay"/> から呼ばれ、今のステートへ渡す。</summary>
        public void HandleAnimationEvent(KurageBossAnimationEvent animationEvent)
        {
            (currentState as KurageBossBaseState)?.OnAnimationEvent(animationEvent);
        }

        public override void ForceFlinch()
        {
            base.ForceFlinch();
            // 拘束中は攻撃を受けないはずだが、念のため待機を崩さない
            if (currentState is KurageBossDeathState or KurageBossIdleState)
                return;
            ChangeState(new KurageBossFlinchState(this));
        }

        public override void ForceDeath()
        {
            base.ForceDeath();
            Restraint.Cancel();
            Halo.ReturnToHead();
            ChangeState(new KurageBossDeathState(this));
        }

        private void OnHaloCaught(Transform player)
        {
            if (currentState is KurageBossDeathState)
            {
                Halo.ReturnToHead();
                return;
            }
            Restraint.Begin(player);
            // 締めている間は追撃せず待つ
            ChangeState(new KurageBossIdleState(this));
        }

        private void OnRestraintEscaped() => Halo.Break();

        private void OnRestraintReleased() => Halo.ReturnToHead();
    }
}
