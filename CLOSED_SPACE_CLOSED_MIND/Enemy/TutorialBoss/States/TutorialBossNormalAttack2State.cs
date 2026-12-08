using UnityEngine;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 腕を鞭のように伸ばす二段攻撃のステート（左から右への払い → 振り下ろして地面に刺し、火花を散らして引きずり戻す）。
    /// 腕の伸びと動きはクリップ側に焼いてあり、進行は Animator に任せる。ここは AnimationEvent を受けて、向きの固定・地面の火花・ヒット時の引き寄せだけを行う。
    ///   OnAttack2ReachExtend: 振りに入る（向きを固定） / OnAttack2ReachRetract: 腕を戻し終えた（向き直りを再開）
    /// 判定・ダメージ・ガードは腕全体を掃く BoneChainHitbox に委譲する。
    /// </summary>
    public sealed class TutorialBossNormalAttack2State : TutorialBossBaseState
    {
        // Attack2ステートに入れないまま経過したら、トリガー取りこぼしとみなして復帰する
        private const float AttackStateTimeout = 3f;

        // 引き寄せた後に、体が触れる距離からさらに空けておく間隔（m）。0だと引き寄せ直後に押し合いになる
        private const float PullContactMargin = 0.5f;

        // イベントで追わせている間の、一撃で倒すためのダメージ(防御で減っても最大HPを超える値)
        private const float OneHitKillDamage = 1000000f;

        private float _attackStateTimer;

        // 振っている間は向きを固定する。振り中も追尾すると回避できなくなるため
        private bool _isAimLocked;

        private bool _isPulling;
        private float _pullTimer;
        private Vector3 _pullStart;
        private Vector3 _pullEnd;
        private bool _movementSuppressed;
        private bool _collisionIgnored;

        private PlayerController _playerController;
        private CharacterController _playerCC;

        private TutorialBossMeleeApproach _approach;
        private bool _isApproaching;

        // 走り込みを終えて振り始めたか。Exit で、登録していないイベントを外さないために持つ
        private bool _isSwinging;

        public TutorialBossNormalAttack2State(TutorialBossController controller)
            : base(controller) { }

        public override bool IsAttack => true;
        public override bool IsCommitted => true;
        public override bool TriggersPostAttackGuard => true;

        public override void Enter()
        {
            DevLog.Log("[TutorialBoss] 通常攻撃2ステート開始");

            _attackStateTimer = 0f;
            _isAimLocked = false;
            _isPulling = false;
            _movementSuppressed = false;
            _collisionIgnored = false;
            _isSwinging = false;

            if (boss.Player != null)
            {
                _playerController = boss.Player.GetComponent<PlayerController>();
                _playerCC = boss.Player.GetComponent<CharacterController>();
            }

            // 様子見の間合いの外から選ばれた場合は、振れる間合いまで走り込んでから振る
            _approach = new TutorialBossMeleeApproach(boss, boss.NormalAttack2.Range);
            if (boss.Player != null && !_approach.CanStrikeNow())
            {
                _isApproaching = true;
                _approach.Begin();
                return;
            }

            StartSwing();
        }

        /// <summary>立ち止まってプレイヤーへ向き、鎌の連撃を始める。</summary>
        private void StartSwing()
        {
            _isApproaching = false;

            if (boss.Agent != null)
            {
                boss.Agent.ResetPath();
                boss.SetAgentStopped(true);
            }

            if (boss.Animator != null)
            {
                boss.Animator.SetTrigger(TutorialBossAnimatorParams.Attack2);
            }

            // プレイヤー方向へ向く
            if (boss.Player != null)
            {
                Vector3 dir = boss.Player.transform.position - boss.transform.position;
                dir.y = 0f;
                if (dir.sqrMagnitude > 0.0001f)
                {
                    boss.transform.rotation = Quaternion.LookRotation(dir.normalized);
                }
            }

            boss.ArmSweepHitbox.OnHitLanded += HandlePlayerHitLanded;
            _isSwinging = true;
        }

        public override void Update()
        {
            if (_isApproaching)
            {
                UpdateApproach();
                return;
            }

            UpdateHoming();

            if (_isPulling)
            {
                UpdatePull();
            }

            if (boss.Animator == null)
            {
                return;
            }

            AnimatorStateInfo stateInfo = boss.Animator.GetCurrentAnimatorStateInfo(0);
            if (stateInfo.shortNameHash != TutorialBossAnimatorParams.Attack2)
            {
                // Attack2トリガーの取りこぼしや遷移の中断で無限待機するのを防ぐ
                _attackStateTimer += Time.deltaTime;
                if (_attackStateTimer >= AttackStateTimeout)
                {
                    Debug.LogWarning(
                        "[TutorialBoss] Attack2ステートに入れませんでした。様子見へ復帰します。"
                    );
                    boss.ChangeState(new TutorialBossWatchState(boss));
                }
                return;
            }

            if (stateInfo.normalizedTime >= 1.0f)
            {
                boss.ChangeState(new TutorialBossWatchState(boss));
            }
        }

        private void UpdateApproach()
        {
            if (boss.Player == null)
            {
                boss.ChangeState(new TutorialBossPatrolState(boss));
                return;
            }

            switch (_approach.Tick(Time.deltaTime))
            {
                case TutorialBossMeleeApproach.Result.Arrived:
                    StartSwing();
                    break;
                case TutorialBossMeleeApproach.Result.Unreachable:
                    // 到達できない位置にいて近づけない場合は、走り続けず様子見で仕切り直す
                    boss.ChangeState(new TutorialBossWatchState(boss));
                    break;
                case TutorialBossMeleeApproach.Result.TimedOut:
                    boss.ChangeState(new TutorialBossChaseState(boss));
                    break;
            }
        }

        public override void Exit()
        {
            if (_isSwinging)
            {
                boss.ArmSweepHitbox.OnHitLanded -= HandlePlayerHitLanded;
            }

            // 怯み・パリィなどで振りの途中に抜けた場合、振り終わりのAnimationEventは来ないため、攻撃判定・軌跡・火花をここで止める
            boss.ArmSweepHitbox.DisableHitbox();
            boss.GroundDragSparks.EndDrag();
            boss.SetScytheTrailVisible(false);
            EndPull();

            if (boss.Agent != null)
            {
                boss.SetAgentStopped(false);
            }
        }

        public override void OnAnimationEvent(TutorialBossAnimationEvent animationEvent)
        {
            switch (animationEvent)
            {
                case TutorialBossAnimationEvent.Attack2ReachExtend:
                    // 腕を伸ばして振りに入るので、向きを固定する（振りの回数だけ来る）
                    _isAimLocked = true;
                    boss.Sounds.PlayAttack2ReachExtend();
                    break;
                case TutorialBossAnimationEvent.Attack2ReachRetract:
                    // 腕を戻し終えたので、次の振りへ向けて向き直りを再開する
                    _isAimLocked = false;
                    boss.Sounds.PlayAttack2ReachRetract();
                    if (boss.IsEventPursuit)
                    {
                        FinishAfterFirstSwing();
                    }
                    break;
                case TutorialBossAnimationEvent.Attack2ArmSweepStart:
                    boss.ArmSweepHitbox.EnableHitbox();
                    break;
                case TutorialBossAnimationEvent.Attack2ArmSweepEnd:
                    boss.ArmSweepHitbox.DisableHitbox();
                    break;
                case TutorialBossAnimationEvent.Attack2GroundImpact:
                    boss.GroundDragSparks.PlayImpact();
                    break;
                case TutorialBossAnimationEvent.Attack2GroundDragStart:
                    boss.GroundDragSparks.BeginDrag();
                    break;
                case TutorialBossAnimationEvent.Attack2GroundDragEnd:
                    boss.GroundDragSparks.EndDrag();
                    break;
                case TutorialBossAnimationEvent.ScytheTrailShow:
                    boss.SetScytheTrailVisible(true);
                    break;
                case TutorialBossAnimationEvent.ScytheTrailHide:
                    boss.SetScytheTrailVisible(false);
                    break;
            }
        }

        /// <summary>
        /// イベントで追わせている間は、1振り目(横なぎ)だけで終える。2振り目の振り下ろしは溜めが長くて避けやすいため。
        /// 1振り目を戻し終えたところで、残りのモーションを打ち切って追跡へ戻る。
        /// </summary>
        private void FinishAfterFirstSwing()
        {
            if (boss.Animator != null)
            {
                boss.Animator.CrossFade(TutorialBossAnimatorParams.Locomotion, 0.1f);
            }
            boss.ChangeState(new TutorialBossChaseState(boss));
        }

        /// <summary>
        /// 振りに入る前だけプレイヤーへ向き直る。2振り目は縦振りで Enter 時の向きだけでは当たらない一方、振り中も追尾すると回避不能になるため、
        /// 腕を伸ばし始めた時点で向きを固定し、戻した後に再び向き直る。
        /// </summary>
        private void UpdateHoming()
        {
            if (boss.Player == null || boss.NormalAttack2.HomingRotateSpeed <= 0f)
            {
                return;
            }

            if (_isAimLocked)
            {
                return;
            }

            FaceTowards(boss.Player.transform.position, boss.NormalAttack2.HomingRotateSpeed);
        }

        /// <summary>
        /// 腕が実際にプレイヤーへ触れた瞬間（BoneChainHitbox.OnHitLanded）に呼ばれる。
        /// ガードされていてもここは発火するため、「防御されても少しだけ引き寄せられる」演出になる。
        /// </summary>
        private void HandlePlayerHitLanded(Vector3 hitPoint)
        {
            // イベントで追わせている間は、一撃でゲームオーバー。ガードされても防げない(この場面のプレイヤーは武器を持たない)。
            // 無敵(回避中など)の間だけは、通常どおり当たらない。
            if (
                boss.IsEventPursuit
                && boss.Player != null
                && boss.Player.TryGetComponent(out PlayerStatus status)
            )
            {
                status.TakeDamage(OneHitKillDamage, false);
                return;
            }

            BeginPull();
        }

        /// <summary>
        /// プレイヤーを少しだけボス方向へ引き寄せる。
        /// プレイヤーはRigidbodyを持たないため、入力を一時的に切ってCharacterControllerを直接動かす。
        /// </summary>
        private void BeginPull()
        {
            if (_playerCC == null || !_playerCC.enabled || boss.Player == null)
            {
                return;
            }

            _isPulling = true;
            _pullTimer = 0f;
            _pullStart = boss.Player.transform.position;

            Vector3 toPlayer = _pullStart - boss.transform.position;
            toPlayer.y = 0f;
            float currentDistance = toPlayer.magnitude;

            // 密着・すり抜けを避けるため、体が触れる距離より内側へは詰めない
            float pullAmount = Mathf.Min(
                boss.NormalAttack2.PullDistance,
                Mathf.Max(0f, currentDistance - (boss.BodyContactDistance + PullContactMargin))
            );
            Vector3 pullDir =
                currentDistance > 0.0001f ? toPlayer.normalized : boss.transform.forward;
            _pullEnd = _pullStart - pullDir * pullAmount;

            if (_playerController != null)
            {
                _playerController.Conditions.Set(this, PlayerLock.Move);
                _movementSuppressed = true;
            }

            // 引き寄せ中にボスと押し合いになるのを防ぐ
            if (boss.EnemyCollider != null && boss.PlayerCollider != null)
            {
                boss.IgnorePlayerCollision();
                _collisionIgnored = true;
            }
        }

        private void UpdatePull()
        {
            if (_playerCC == null || !_playerCC.enabled)
            {
                EndPull();
                return;
            }

            _pullTimer += Time.deltaTime;
            float t = Mathf.SmoothStep(
                0f,
                1f,
                Mathf.Clamp01(_pullTimer / boss.NormalAttack2.PullDuration)
            );

            Vector3 target = Vector3.Lerp(_pullStart, _pullEnd, t);
            _playerCC.Move(target - _playerCC.transform.position);

            if (_pullTimer >= boss.NormalAttack2.PullDuration)
            {
                EndPull();
            }
        }

        private void EndPull()
        {
            _isPulling = false;

            if (_movementSuppressed && _playerController != null)
            {
                _movementSuppressed = false;

                // 自分が掛けた分だけを外す。怯み・掴みが同時に成立していても、そちらの制限は残る
                _playerController.Conditions.Release(this);
            }

            if (_collisionIgnored)
            {
                // 重なったまま衝突を戻すとプレイヤーが押し出されて上へ飛ぶため、離れてから戻す
                boss.RestorePlayerCollisionWhenSeparated();
                _collisionIgnored = false;
            }
        }
    }
}
