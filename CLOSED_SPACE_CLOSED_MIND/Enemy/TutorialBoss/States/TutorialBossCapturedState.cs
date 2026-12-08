using UnityEngine;

namespace CreativeAI.Gameplay
{
    public sealed class TutorialBossCapturedState : TutorialBossBaseState
    {
        private const float WaitBeforePullDuration = 0.5f;
        private const float WaitBeforeDamageDuration = 0.5f;

        private enum Phase
        {
            WaitBeforePull,
            Pull,
            WaitBeforeDamage,
            Captured,
            Escape,
        }

        private Phase _phase;
        private float _timer;
        private float _damageTimer;
        private readonly MashEscapeGauge _escapeGauge = new MashEscapeGauge();
        private ElectricArcEffect _electricEffect;
        private LoopingSound _electricLoop;

        private PlayerController _playerController;
        private PlayerInputHandler _playerInput;
        private PlayerStatus _playerStatus;
        private Animator _playerAnimator;
        private CharacterController _playerCC;
        private Rigidbody _playerRb;
        private HeadLookController _headLookController;
        private PlayerEscapeHandler _playerEscape;
        private Transform _neckBone;

        private Quaternion _initialLocalRot;
        private Vector3 _escapeStartLocalPos;
        private Quaternion _escapeStartLocalRot;

        public TutorialBossCapturedState(TutorialBossController controller)
            : base(controller) { }

        public override bool IsCommitted => true;
        public override bool IsCapturingPlayer => true;
        public override bool TriggersPostAttackGuard => true;

        public override void Enter()
        {
            DevLog.Log("[TutorialBoss] 捕獲ステート開始: WaitBeforePull フェーズ");

            if (boss.Player == null)
            {
                boss.ChangeState(new TutorialBossWatchState(boss));
                return;
            }

            _playerController = boss.Player.GetComponent<PlayerController>();
            _playerInput = boss.Player.GetComponent<PlayerInputHandler>();
            _playerStatus = boss.Player.GetComponent<PlayerStatus>();
            _playerCC = boss.Player.GetComponent<CharacterController>();
            _playerRb = boss.Player.GetComponent<Rigidbody>();
            _headLookController = boss.Player.GetComponent<HeadLookController>();
            _playerEscape = boss.Player.GetComponent<PlayerEscapeHandler>();
            if (_playerEscape == null)
                Debug.LogError(
                    "[TutorialBoss] プレイヤーに PlayerEscapeHandler がありません。脱出時に後退しません。"
                );

            // Animator と首のボーンはプレイヤーのモデル層から取る(モデル差し替えでボーン名が変わっても辿れる)。
            // モデル層が無いリグでは演出を省く
            PlayerModel playerModel = boss.Player.GetComponentInChildren<PlayerModel>();
            if (playerModel != null)
            {
                _playerAnimator = playerModel.Animator;
                _neckBone = playerModel.GetBone(HumanBodyBones.Neck);
            }

            if (boss.Agent != null)
            {
                boss.Agent.ResetPath();
                boss.SetAgentStopped(true);
            }

            if (_playerController != null)
            {
                _playerController.Conditions.SetGrabbed(this, true);
                // 掴んでいる間の制限はこのステートが owner として持つ(解除は Exit で自分の分だけ)
                _playerController.Conditions.Set(this, PlayerLock.All);
            }
            if (_playerInput != null)
            {
                _playerInput.cursorInputForLook = false;
                _playerInput.LookInput(Vector2.zero);
            }

            if (_playerRb != null)
            {
                _playerRb.linearVelocity = Vector3.zero;
                _playerRb.angularVelocity = Vector3.zero;
            }

            if (_headLookController != null)
                _headLookController.enabled = false;

            if (_playerAnimator != null)
            {
                _playerAnimator.SetTrigger(PlayerAnimatorParams.Grabbed);
            }

            _timer = 0f;
            _damageTimer = 0f;
            _escapeGauge.Reset(boss.Grab.EscapeThreshold, boss.Grab.EscapePerInput);

            _phase = Phase.WaitBeforePull;

            boss.Sounds.PlayGrab();
            GrabEscapeEvents.OnCameraPull?.Invoke();

            if (boss.WireBone != null)
            {
                // 特殊攻撃の射出でWireBoneの回転は既に上書きされているため、
                // 現在値ではなくAwakeで保存した本来の初期姿勢を復元先とする。
                // 現在値を使うとリトラクトのたびに姿勢のずれが蓄積する。
                _initialLocalRot = boss.InitialWireBoneLocalRotation;
            }
        }

        public override void Update()
        {
            switch (_phase)
            {
                case Phase.WaitBeforePull:
                    _timer += Time.deltaTime;
                    if (_timer >= WaitBeforePullDuration)
                    {
                        _phase = Phase.Pull;
                        _timer = 0f;
                        DevLog.Log("[TutorialBoss] Pull フェーズへ");
                    }
                    break;
                case Phase.Pull:
                    UpdatePull();
                    break;
                case Phase.WaitBeforeDamage:
                    _timer += Time.deltaTime;
                    if (_timer >= WaitBeforeDamageDuration)
                    {
                        _phase = Phase.Captured;
                        _timer = 0f;

                        SpawnElectricEffect();
                        GrabEscapeEvents.OnShowGauge?.Invoke(0f, boss.Grab.EscapeThreshold);

                        // 電撃フェーズのカメラへ切り替える。
                        // 毎フレーム呼ぶと引き寄せカメラ(vcamPull)を即座に上書きしてしまうため、
                        // フェーズ遷移のこの一度だけ発火させる。
                        // 掴んだ本人の注視点を渡す（偽物に掴まれたときに本物を映さないため）
                        GrabEscapeEvents.OnCameraDamage?.Invoke(boss.GrabCameraTarget);

                        DevLog.Log("[TutorialBoss] Captured フェーズへ (電撃開始)");
                    }
                    break;
                case Phase.Captured:
                    UpdateCaptured();
                    break;
                case Phase.Escape:
                    UpdateEscape();
                    break;
            }
        }

        public override void LateUpdate()
        {
            if (_phase != Phase.Escape)
            {
                UpdateTentacleIkTarget();
                UpdateElectricEffectEndpoints();
                ForcePlayerLookAtBoss();
            }
            else
            {
                // Escape中のボーンリトラクト処理
                float t = Mathf.Clamp01(_timer / boss.Grab.RetractDuration);
                if (boss.WireBone != null)
                {
                    boss.WireBone.SetLocalPositionAndRotation(
                        Vector3.Lerp(_escapeStartLocalPos, boss.InitialWireBoneLocalPosition, t),
                        Quaternion.Slerp(_escapeStartLocalRot, _initialLocalRot, t)
                    );
                }
            }
        }

        public override void Exit()
        {
            StopElectricEffect();

            GrabEscapeEvents.OnHideGauge?.Invoke();
            GrabEscapeEvents.OnCameraEnd?.Invoke();

            if (_playerCC != null)
            {
                _playerCC.enabled = true;
            }

            if (_playerController != null)
            {
                _playerController.Conditions.SetGrabbed(this, false);
                _playerController.Conditions.Release(this);
            }
            if (_playerInput != null)
            {
                _playerInput.cursorInputForLook = true;
            }
            if (_headLookController != null)
                _headLookController.enabled = true;

            if (boss.Agent != null)
            {
                boss.SetAgentStopped(false);
            }

            if (boss.WireBone != null)
            {
                boss.WireBone.SetLocalPositionAndRotation(
                    boss.InitialWireBoneLocalPosition,
                    _initialLocalRot
                );
            }
        }

        private void UpdatePull()
        {
            _timer += Time.deltaTime;

            if (boss.Player != null)
            {
                Vector3 targetPos =
                    boss.transform.position
                    + boss.transform.forward * boss.Grab.PullDistance
                    + boss.transform.right * boss.Grab.PullLateralOffset;
                targetPos.y = boss.Player.transform.position.y;

                float dist = Vector3.Distance(boss.Player.transform.position, targetPos);

                if (dist < 0.1f || _timer >= boss.Grab.PullDuration)
                {
                    _phase = Phase.WaitBeforeDamage;
                    _timer = 0f;
                    DevLog.Log("[TutorialBoss] WaitBeforeDamage フェーズへ");
                    return;
                }

                if (_playerRb != null)
                {
                    float speed = dist / Mathf.Max(0.01f, boss.Grab.PullDuration - _timer);
                    Vector3 moveDir = (targetPos - boss.Player.transform.position).normalized;
                    _playerRb.MovePosition(_playerRb.position + moveDir * (speed * Time.deltaTime));
                }
                else if (_playerCC != null && _playerCC.enabled)
                {
                    Vector3 moveDir = (targetPos - boss.Player.transform.position).normalized;
                    float speed = dist / Mathf.Max(0.01f, boss.Grab.PullDuration - _timer);
                    _playerCC.Move(moveDir * (speed * Time.deltaTime));
                }
            }
            else
            {
                _phase = Phase.WaitBeforeDamage;
                _timer = 0f;
            }
        }

        private void UpdateCaptured()
        {
            // プレイヤーが電撃で力尽きた場合、掴んだまま停止し続けないよう拘束を解除する
            if (_playerStatus != null && _playerStatus.CurrentHp <= 0f)
            {
                DevLog.Log("[TutorialBoss] プレイヤーが力尽きたため拘束を解除します");
                boss.ChangeState(new TutorialBossWatchState(boss));
                return;
            }

            _damageTimer += Time.deltaTime;
            if (_damageTimer >= boss.Grab.DamageInterval)
            {
                _damageTimer -= boss.Grab.DamageInterval;
                ApplyElectricDamage();
            }

            if (_playerInput != null && _escapeGauge.Feed(_playerInput.move))
            {
                GrabEscapeEvents.OnUpdateGauge?.Invoke(_escapeGauge.Value, _escapeGauge.Threshold);

                if (_escapeGauge.IsFull)
                {
                    StartEscapeSequence();
                }
            }
        }

        private void StartEscapeSequence()
        {
            DevLog.Log("[TutorialBoss] 脱出シーケンス開始");
            _phase = Phase.Escape;
            _timer = 0f;

            // 脱出後は崩れ(Parried)を経由して交戦に戻る。警戒を落とすと目の前のプレイヤーを見失って徘徊に戻ってしまう
            boss.SetAlerted(true);

            GrabEscapeEvents.OnCameraEscape?.Invoke();
            StopElectricEffect();
            boss.Sounds.PlayEscape();

            if (boss.Player != null)
            {
                // 後退は PlayerEscapeHandler が CharacterController で行うので、先に有効へ戻しておく
                if (_playerCC != null)
                    _playerCC.enabled = true;

                // 脱出モーションと後退はプレイヤー側の担当。距離・時間は脱出クリップに合わせてプレイヤー側が持つ
                if (_playerEscape != null)
                    _playerEscape.TriggerEscape(
                        boss.Player.transform.position - boss.transform.position
                    );
            }

            if (boss.WireBone != null)
            {
                _escapeStartLocalPos = boss.WireBone.localPosition;
                _escapeStartLocalRot = boss.WireBone.localRotation;
            }
        }

        private void UpdateEscape()
        {
            _timer += Time.deltaTime;

            float t = Mathf.Clamp01(_timer / boss.Grab.RetractDuration);
            if (t >= 1f)
            {
                // レバガチャで振りほどかれたら、パリィされた時と同じく大きく崩れる
                boss.ChangeState(new TutorialBossParriedState(boss));
            }
        }

        private void UpdateTentacleIkTarget()
        {
            if (_neckBone != null && boss.WireBone != null)
            {
                // ワイヤーをプレイヤーの首元に直接移動し、向きをボスの正面（プレイヤーのいる方向）へ向ける
                boss.WireBone.SetPositionAndRotation(
                    _neckBone.position,
                    Quaternion.FromToRotation(Vector3.up, boss.transform.forward)
                );
            }
        }

        private void ApplyElectricDamage()
        {
            if (_playerStatus == null)
                return;
            float damage = boss.Status.CurrentAttackPower * boss.Grab.DamageMultiplier;
            _playerStatus.TakeDamage(damage, false, isDamageOverTime: true);
            DevLog.Log($"[TutorialBoss] 電撃ダメージ {damage} を付与");
        }

        private void SpawnElectricEffect()
        {
            if (boss.ElectricEffectPrefab == null || boss.Player == null)
                return;
            _electricEffect = Object.Instantiate(boss.ElectricEffectPrefab);
            UpdateElectricEffectEndpoints();

            // 電撃の音はエフェクトと同じ位置(プレイヤーの首元)から鳴らす。エフェクトごとに作り、エフェクトと一緒に破棄される
            _electricLoop = new LoopingSound(_electricEffect.gameObject);
            _electricLoop.Play(boss.Sounds.ElectricLoopSound, boss.Sounds);
        }

        private void StopElectricEffect()
        {
            if (_electricEffect == null)
                return;
            // エフェクトは粒子が消えるまで2秒残すので、その間にフェードして止まる
            _electricLoop.Stop();
            _electricLoop = null;
            _electricEffect.StopFlow();
            Object.Destroy(_electricEffect.gameObject, 2f);
            _electricEffect = null;
        }

        /// <summary>電流の両端(ワイヤーの付け根 → プレイヤーの首元)を、動いた後の位置で電撃エフェクトへ渡す。</summary>
        private void UpdateElectricEffectEndpoints()
        {
            if (_electricEffect == null || boss.WireBone == null)
                return;

            // 付け根の求め方は TutorialBossAttackFeasibility.GetWireOrigin と同じ(引き伸ばす前の手首の位置)
            Vector3 wireOrigin = boss.WireBone.parent.TransformPoint(
                boss.InitialWireBoneLocalPosition
            );
            Vector3 neck = _neckBone != null ? _neckBone.position : boss.WireBone.position;
            _electricEffect.SetEndpoints(wireOrigin, neck);
        }

        private void ForcePlayerLookAtBoss()
        {
            if (boss.Player == null)
                return;

            Vector3 dirToBoss = boss.transform.position - boss.Player.transform.position;
            dirToBoss.y = 0f;
            if (dirToBoss.sqrMagnitude > 0.001f)
            {
                Quaternion targetRot = Quaternion.LookRotation(dirToBoss.normalized);
                boss.Player.transform.rotation = Quaternion.Slerp(
                    boss.Player.transform.rotation,
                    targetRot,
                    Time.deltaTime * 10f
                );
            }
        }
    }
}
