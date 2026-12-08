using UnityEngine;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 把握していたプレイヤーを見失った際の捜索。最後の把握位置（被弾時は推定位置）へ向かい、数回見回してからパトロールへ戻る。
    /// Chase/Watch で見失った場合と光の外からの被弾（ForceAlert）から遷移し、捜索中も NoiseEventBus で目標地点を更新する。
    /// </summary>
    public sealed class TutorialBossSearchState : TutorialBossBaseState
    {
        private enum Phase
        {
            Move,
            LookAround,
        }

        private Phase _phase;
        private Vector3 _target;
        private float _timer;

        // 目標地点への移動を打ち切るまでの時間（経路が届かない・障害物で詰まった場合の保険）
        private const float MoveTimeout = 8f;

        // 目標地点に着いたとみなす余裕（スケール1換算。BodyScaleを掛けて使う）
        private const float ArriveMargin = 0.5f;

        private TutorialBossStuckDetector _stuckDetector;

        // 到着後に見回す回数と、1方向あたりの向きを維持する時間
        private const int LookAroundCount = 3;
        private const float LookAroundStepDuration = 1.2f;
        private const float LookAroundRotateSpeed = 3f;

        private int _lookAroundStepsDone;
        private float _lookStepTimer;
        private Quaternion _lookTargetRotation;

        // 目標地点へ向かう速度。交戦後の捜索は走り、未発見時に気配を確かめに行く場合は歩く
        private readonly float _moveSpeed;

        /// <param name="cautious">
        /// true なら歩いて向かう。巡回中に「ちらっと見えた」場所を確かめに行く場合に使い、
        /// 確信が無いのに全力で駆けつける不自然さを避ける。
        /// </param>
        public TutorialBossSearchState(
            TutorialBossController controller,
            Vector3 target,
            bool cautious = false
        )
            : base(controller)
        {
            _target = target;
            _moveSpeed = cautious ? controller.Movement.WalkSpeed : controller.Movement.RunSpeed;
        }

        public override bool AllowsLookAround => true;

        public override void Enter()
        {
            DevLog.Log($"[TutorialBoss] 捜索ステート開始 目標:{_target}");

            _phase = Phase.Move;
            _timer = 0f;
            _lookAroundStepsDone = 0;

            if (boss.Agent != null)
            {
                boss.Agent.speed = _moveSpeed;
                boss.SetAgentStopped(false);
                boss.Agent.SetDestination(_target);
                _stuckDetector = new TutorialBossStuckDetector(boss.Agent);
            }

            NoiseEventBus.OnNoiseEmitted += OnSoundHeard;
        }

        public override void Update()
        {
            // 移動中・見回し中を問わず、視界に入ったら即座に追跡へ切り替える
            if (boss.Perception.IsPlayerVisible())
            {
                boss.SetAlerted(true);
                boss.ChangeState(new TutorialBossChaseState(boss));
                return;
            }

            if (_phase == Phase.Move)
            {
                UpdateMove();
            }
            else
            {
                UpdateLookAround();
            }
        }

        public override void Exit()
        {
            DevLog.Log("[TutorialBoss] 捜索ステート終了");

            NoiseEventBus.OnNoiseEmitted -= OnSoundHeard;

            if (boss.Agent != null && boss.Agent.isOnNavMesh)
            {
                boss.SetAgentStopped(false);
            }
        }

        private void UpdateMove()
        {
            _timer += Time.deltaTime;

            // 経路計算前は remainingDistance が 0 を返すため、hasPath を確認しないと
            // SetDestination の直後に「到着した」と誤判定してしまう
            bool arrived =
                boss.Agent != null
                && !boss.Agent.pathPending
                && boss.Agent.hasPath
                && boss.Agent.remainingDistance
                    <= boss.Agent.stoppingDistance + ArriveMargin * boss.BodyScale;

            // 目標がNavMesh外・到達不能だと着かないまま止まるため、詰まったらその場で見回しに切り替える
            bool stuck = _stuckDetector != null && _stuckDetector.Tick(Time.deltaTime);

            if (arrived || stuck || _timer >= MoveTimeout)
            {
                StartLookAround();
            }
        }

        private void StartLookAround()
        {
            _phase = Phase.LookAround;
            _lookAroundStepsDone = 0;

            if (boss.Agent != null)
            {
                boss.SetAgentStopped(true);
            }

            PickNextLookAngle();
        }

        private void PickNextLookAngle()
        {
            // 左右交互に見回すことで「探している」感を出す
            float angleOffset = (_lookAroundStepsDone % 2 == 0) ? 70f : -140f;
            _lookTargetRotation =
                Quaternion.AngleAxis(angleOffset, Vector3.up) * boss.transform.rotation;
            _lookStepTimer = 0f;

            if (boss.Animator != null)
            {
                boss.PlayLookAround();
            }
        }

        private void UpdateLookAround()
        {
            boss.transform.rotation = Quaternion.Slerp(
                boss.transform.rotation,
                _lookTargetRotation,
                Time.deltaTime * LookAroundRotateSpeed
            );

            _lookStepTimer += Time.deltaTime;
            if (_lookStepTimer < LookAroundStepDuration)
            {
                return;
            }

            _lookAroundStepsDone++;
            if (_lookAroundStepsDone >= LookAroundCount)
            {
                GiveUpSearch();
            }
            else
            {
                PickNextLookAngle();
            }
        }

        private void GiveUpSearch()
        {
            DevLog.Log("[TutorialBoss] 捜索を打ち切り、パトロールへ復帰");
            boss.SetAlerted(false);
            boss.ChangeState(new TutorialBossPatrolState(boss));
        }

        private void OnSoundHeard(NoiseEvent data)
        {
            if (!boss.TryHearSound(data, out float confidence))
            {
                return;
            }

            boss.Perception.NotifySoundHeard(confidence);

            // 捜索中に新しい音を聞いたら、そちらへ目標を更新して移動を再開する
            _target = data.Position;
            _phase = Phase.Move;
            _timer = 0f;

            if (boss.Agent != null)
            {
                boss.Agent.speed = _moveSpeed;
                boss.SetAgentStopped(false);
                boss.Agent.SetDestination(_target);
            }
            _stuckDetector?.Reset();
        }
    }
}
