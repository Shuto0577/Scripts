using System.Collections.Generic;
using UnityEngine;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 触手の特殊攻撃（LineRenderer で5本）。狙いはサイン波＋ノイズでうねらせつつターゲットを向き続け、射出で一気に直線伸展して先端付近の複数点を OverlapSphere 判定する。
    /// ヒットで CapturedState へ。外れたら伸ばしきり→引っ込め後、クリップを再生しきってから WatchState へ（その間 Agent は停止）。
    /// </summary>
    public sealed class TutorialBossSpecialAttackState : TutorialBossBaseState
    {
        // 先端の当たり判定用バッファ（NonAlloc）
        private static readonly IComparer<RaycastHit> HitDistanceComparer =
            Comparer<RaycastHit>.Create((a, b) => a.distance.CompareTo(b.distance));
        private readonly RaycastHit[] _sweepBuffer = new RaycastHit[64];
        private readonly Collider[] _overlapBuffer = new Collider[64];

        private float _timer;
        private bool _hasHit;

        // フェーズ管理
        private enum Phase
        {
            Aim,
            Shoot,
            Keep, // 伸びきった状態を維持
            Retract, // 引っ込む
            Finish, // クリップの残りを再生しきるのを待つ（この間も移動しない）
        }

        private Phase _currentPhase;

        // 狙いフェーズ中の最大伸長距離（演出）。
        // 射出フェーズは0からSpecialAttackRangeまで伸ばし直すため、ここを長くすると
        // 射出の瞬間にワイヤーが縮んでから飛ぶ見た目の破綻が起きる。構える程度の短さに留める。
        private const float AimTentacleLength = 0.5f;

        private const float AimNoiseStrength = 90f; // ノイズによるランダム成分（度数）

        // キープと引っ込みフェーズの時間設定
        private const float KeepDuration = 0.5f; // 伸ばしきった状態でキープする時間
        private const float RetractDuration = 0.3f; // 引っ込むのにかかる時間

        // AnimationEvent(OnSpecialAttackPoseReady)の取りこぼしで永久にAimのまま固まるのを防ぐ保険の倍率
        private const float AimTimeoutMultiplier = 2f;

        // クリップの再生完了待ちが何らかの理由で終わらない場合に打ち切る時間
        private const float FinishTimeout = 3f;

        // 初期状態
        private Quaternion _initialLocalRot;

        // 現在のワイヤー伸長量。壁に阻まれた位置からリトラクトさせるために保持する
        private float _currentLength;
        private float _retractStartLength;

        // 前フレームの先端位置。高速伸展時の素抜けを防ぐ掃引判定に使う
        private Vector3 _prevTipPosition;
        private bool _hasPrevTip;

        // 当たり判定に使う先端位置。腕のしなりに影響されないようApplyWireTransformで算出して保持する
        private Vector3 _deterministicTipPosition;

        public TutorialBossSpecialAttackState(TutorialBossController controller)
            : base(controller) { }

        public override bool IsAttack => true;
        public override bool IsCommitted => true;
        public override bool TriggersPostAttackGuard => true;

        public override void Enter()
        {
            _timer = 0f;
            _hasHit = false;
            _currentPhase = Phase.Aim;
            boss.Sounds.PlayWireArmExtend();
            _currentLength = 0f;
            _retractStartLength = 0f;
            _hasPrevTip = false;

            if (boss.Agent != null)
            {
                boss.Agent.ResetPath();
                boss.SetAgentStopped(true);
            }

            if (boss.Animator != null)
            {
                boss.Animator.SetTrigger(TutorialBossAnimatorParams.SpecialAttack);
            }

            if (boss.WireBone != null)
            {
                // 直前の攻撃で上書きされた姿勢ではなく、Awakeで保存した本来の初期姿勢を復元先とする
                _initialLocalRot = boss.InitialWireBoneLocalRotation;
            }
            else
            {
                Debug.LogWarning("[TutorialBoss] WireBone が未設定です。");
            }

            // 前回の攻撃で残ったバネの速度・姿勢を破棄し、開始フレームのガクつきを防ぐ
            boss.WireChainDriver?.ResetState();
        }

        public override void Update()
        {
            _timer += Time.deltaTime;

            // Aimフェーズは通常 AnimationEvent (OnSpecialAttackPoseReady) で終了するが、
            // イベント未設定やトリガー取りこぼしで永久に固まるのを防ぐため保険のタイムアウトを持たせる
            if (_currentPhase == Phase.Aim)
            {
                if (_timer >= boss.SpecialAttack.AimDuration * AimTimeoutMultiplier)
                {
                    Debug.LogWarning(
                        "[TutorialBoss] OnSpecialAttackPoseReady が呼ばれませんでした。"
                            + "SpecialAttackクリップのAnimationEventを確認してください。タイムアウトで射出します。"
                    );
                    StartShootPhase();
                }
                return;
            }

            if (_currentPhase == Phase.Shoot)
            {
                if (_timer >= boss.SpecialAttack.ShootDuration)
                {
                    if (!_hasHit)
                    {
                        StartKeepPhase();
                    }
                }
            }
            else if (_currentPhase == Phase.Keep)
            {
                if (_timer >= KeepDuration)
                {
                    StartRetractPhase();
                }
            }
            else if (_currentPhase == Phase.Retract)
            {
                if (_timer >= RetractDuration)
                {
                    StartFinishPhase();
                }
            }
            else if (_currentPhase == Phase.Finish)
            {
                UpdateFinishPhase();
            }
        }

        public override void LateUpdate()
        {
            // 腕のしなりを先に適用し、その後で各フェーズがワイヤー先端の姿勢を上書きする。
            // この順序により「腕はしなるが、先端は狙った位置に決定的に届く」状態を保てる。
            ApplyWireChainFlex();

            if (_currentPhase == Phase.Aim)
            {
                UpdateAimPhase();
            }
            else if (_currentPhase == Phase.Shoot)
            {
                UpdateShootPhase();
            }
            else if (_currentPhase == Phase.Keep)
            {
                UpdateKeepPhase();
            }
            else if (_currentPhase == Phase.Retract)
            {
                UpdateRetractPhase();
            }
        }

        public override void Exit()
        {
            boss.WireChainDriver?.RestoreExtension();

            if (!_hasHit && boss.WireBone != null)
            {
                // リセット
                boss.WireBone.SetLocalPositionAndRotation(
                    boss.InitialWireBoneLocalPosition,
                    _initialLocalRot
                );
            }

            if (boss.Agent != null)
            {
                boss.SetAgentStopped(false);
            }

            // OnSpecialAttackPoseReady で 0 にしたアニメ速度を必ず戻す（怯み・死亡などで中断された場合の最後の砦）。
            // 空振り時に Locomotion へ強制切替しないのは、Finish でクリップを再生しきってから Watch へ抜けるため。
            if (boss.Animator != null)
            {
                boss.Animator.speed = 1f;
            }
        }

        public override void OnAnimationEvent(TutorialBossAnimationEvent animationEvent)
        {
            if (animationEvent != TutorialBossAnimationEvent.SpecialAttackPoseReady)
            {
                return;
            }

            // 構えで一時停止する。ステートを抜けた後にモーションの残りでこのイベントが来ても、
            // ここには届かないので Animator 全体を止めてボスを棒立ちにすることはない
            if (boss.Animator != null)
            {
                boss.Animator.speed = 0f;
            }

            if (_currentPhase == Phase.Aim)
            {
                StartShootPhase();
            }
        }

        /// <summary>
        /// 腕の連鎖に「しなり」（ラグ・波・ドループ）を適用する。
        /// 伸長はワイヤー先端の既存計算（ApplyWireTransform）が担うため、ここでは0を渡して
        /// 見た目のしなりだけを乗せる。これによりリーチと当たり判定は従来どおり保たれる。
        /// </summary>
        private void ApplyWireChainFlex()
        {
            if (boss.WireChainDriver == null || !boss.WireChainDriver.IsValid)
            {
                return;
            }

            float wavePower =
                boss.SpecialAttack.Range > 0.0001f
                    ? Mathf.Clamp01(_currentLength / boss.SpecialAttack.Range)
                    : 0f;

            boss.WireChainDriver.Apply(0f, wavePower, Time.deltaTime);
        }

        private void ApplyWireTransform(float currentLength, float aimProgress = 0f)
        {
            if (boss.WireBone == null)
                return;

            Vector3 forward = boss.transform.forward;
            Vector3 originPos =
                boss.WireBone.parent != null
                    ? boss.WireBone.parent.TransformPoint(boss.InitialWireBoneLocalPosition)
                    : boss.transform.position;

            // 当たり判定用の先端位置は、ボーンの実際の位置から読み戻さずここで確定させる。
            // 腕をしならせると親ボーンの遅れでWireBone.positionがぶれてしまい、
            // 見た目のしなり具合で判定が変わる（＝理不尽になる）ため、判定は常にこの直線上の点で行う。
            _deterministicTipPosition = originPos + forward * currentLength;

            // ノイズ（Aimフェーズ用）
            float noiseX = 0f;
            float noiseZ = 0f;
            if (aimProgress > 0f)
            {
                float timeOffset = Time.time * 5f;
                noiseX =
                    (Mathf.PerlinNoise(timeOffset, 0f) - 0.5f) * AimNoiseStrength * aimProgress;
                noiseZ =
                    (Mathf.PerlinNoise(0f, timeOffset) - 0.5f) * AimNoiseStrength * aimProgress;
            }

            // ボスの真正面（forward）に向かせる基本回転にノイズを加える
            Quaternion finalRot =
                Quaternion.FromToRotation(Vector3.up, forward)
                * Quaternion.Euler(noiseX, 0f, noiseZ);

            // ワールド座標系で位置と回転を真正面に上書きする
            boss.WireBone.SetPositionAndRotation(originPos + forward * currentLength, finalRot);
        }

        private void UpdateAimPhase()
        {
            if (boss.WireBone == null)
                return;

            Vector3 targetPos = GetTargetPosition();

            FaceTowards(targetPos, 10f, minSqrDistance: 0.001f);

            float aimProgress = Mathf.Clamp01(_timer / boss.SpecialAttack.AimDuration);
            _currentLength = AimTentacleLength * aimProgress;

            // Aimフェーズ（ポーズ完了前）は強制上書き(ApplyWireTransform)を行わず、アニメーションの腕に追従させる
            float timeOffset = Time.time * 5f;
            float noiseX =
                (Mathf.PerlinNoise(timeOffset, 0f) - 0.5f) * AimNoiseStrength * aimProgress;
            float noiseZ =
                (Mathf.PerlinNoise(0f, timeOffset) - 0.5f) * AimNoiseStrength * aimProgress;

            // 回転リセットしつつノイズ追加
            boss.WireBone.localEulerAngles = new Vector3(noiseX, 0f, noiseZ);

            // 親（腕）のローカルY方向に伸ばすことで、腕の動きに追従させる
            boss.WireBone.localPosition =
                boss.InitialWireBoneLocalPosition + Vector3.up * _currentLength;
        }

        private void StartShootPhase()
        {
            _currentPhase = Phase.Shoot;
            _timer = 0f;
            boss.Sounds.PlayWireShoot();

            // 掃引判定の起点を射出開始時の先端位置に合わせる
            _hasPrevTip = false;
        }

        private void UpdateShootPhase()
        {
            if (_hasHit)
                return;

            float shootProgress = Mathf.Clamp01(_timer / boss.SpecialAttack.ShootDuration);
            _currentLength = boss.SpecialAttack.Range * shootProgress;

            ApplyWireTransform(_currentLength);

            CheckHitAtTip();
        }

        private void StartKeepPhase()
        {
            _currentPhase = Phase.Keep;
            _timer = 0f;
            _currentLength = boss.SpecialAttack.Range;
        }

        private void UpdateKeepPhase()
        {
            if (_hasHit)
                return;

            ApplyWireTransform(_currentLength);
        }

        private void StartRetractPhase()
        {
            _currentPhase = Phase.Retract;
            _timer = 0f;

            // 壁に阻まれて途中で止まった場合でも、その位置から自然に縮むようにする
            _retractStartLength = _currentLength;
        }

        private void UpdateRetractPhase()
        {
            if (_hasHit)
                return;

            float retractProgress = Mathf.Clamp01(_timer / RetractDuration);
            _currentLength = _retractStartLength * (1f - retractProgress);

            ApplyWireTransform(_currentLength);
        }

        /// <summary>
        /// ワイヤーを戻し終えた後、クリップの残りを再生しきるのを待つフェーズへ移る。
        /// 以前はここで即座にWatchへ遷移し、Exitでアニメーションを強制的にLocomotionへ
        /// 切り替えていたため、空振り時にモーションが途中で途切れていた。
        /// </summary>
        private void StartFinishPhase()
        {
            _currentPhase = Phase.Finish;
            _timer = 0f;

            // OnSpecialAttackPoseReadyで0にした再生速度をここで戻す。
            // 戻さないとnormalizedTimeが進まず、完了待ちが永久に終わらない。
            if (boss.Animator != null)
            {
                boss.Animator.speed = 1f;
            }
        }

        /// <summary>
        /// クリップが最後まで再生されるのを待つ。この間もAgentは停止したままなので移動しない。
        /// </summary>
        private void UpdateFinishPhase()
        {
            if (boss.Animator == null)
            {
                boss.ChangeState(new TutorialBossWatchState(boss));
                return;
            }

            AnimatorStateInfo stateInfo = boss.Animator.GetCurrentAnimatorStateInfo(0);
            bool clipFinished =
                stateInfo.shortNameHash == TutorialBossAnimatorParams.SpecialAttack
                && stateInfo.normalizedTime >= 1.0f;

            // 別ステートへ差し替わった場合や、何らかの理由で進行しない場合の保険
            if (clipFinished || _timer >= FinishTimeout)
            {
                boss.ChangeState(new TutorialBossWatchState(boss));
            }
        }

        /// <summary>
        /// ワイヤー先端の当たり判定。射出速度が秒速数十 m に達し単発の OverlapSphere では素抜けるため、前フレームの先端位置から現在位置までを掃引して判定する。
        /// </summary>
        private void CheckHitAtTip()
        {
            if (boss.WireBone == null)
                return;

            Vector3 tipPosition = _deterministicTipPosition;

            if (!_hasPrevTip)
            {
                _prevTipPosition = tipPosition;
                _hasPrevTip = true;
            }

            Vector3 delta = tipPosition - _prevTipPosition;
            _prevTipPosition = tipPosition;

            if (delta.sqrMagnitude > 1e-6f)
            {
                int sweepCount = Physics.SphereCastNonAlloc(
                    tipPosition - delta,
                    boss.SpecialAttack.WireHitRadius,
                    delta.normalized,
                    _sweepBuffer,
                    delta.magnitude,
                    ~0,
                    QueryTriggerInteraction.Ignore
                );

                // 掃引結果は距離順ではないため、手前に当たったものを優先して評価する
                System.Array.Sort(_sweepBuffer, 0, sweepCount, HitDistanceComparer);

                for (int i = 0; i < sweepCount; i++)
                {
                    if (EvaluateCollider(_sweepBuffer[i].collider))
                        return;
                }
            }

            // 密着状態は掃引で検出できないため重なり判定で補完する
            int overlapCount = Physics.OverlapSphereNonAlloc(
                tipPosition,
                boss.SpecialAttack.WireHitRadius,
                _overlapBuffer,
                ~0,
                QueryTriggerInteraction.Ignore
            );
            for (int i = 0; i < overlapCount; i++)
            {
                if (EvaluateCollider(_overlapBuffer[i]))
                    return;
            }
        }

        /// <summary>
        /// 先端が触れたコライダーを評価する。
        /// </summary>
        /// <returns>判定を打ち切るべきならtrue</returns>
        private bool EvaluateCollider(Collider col)
        {
            if (col == null)
                return false;

            // 自分自身の体やワイヤーを拾わないよう除外する
            if (col.transform.IsChildOf(boss.transform))
                return false;

            if (col.CompareTag("Player"))
            {
                _hasHit = true;
                DevLog.Log("[TutorialBoss] 特殊攻撃 ヒット！ 捕獲ステートへ遷移");
                boss.ChangeState(new TutorialBossCapturedState(boss));
                return true;
            }

            // 壁越しに掴めてしまうのを防ぐ。障害物に当たった時点で空振り確定とする
            if ((boss.ObstacleLayer.value & (1 << col.gameObject.layer)) != 0)
            {
                DevLog.Log("[TutorialBoss] 特殊攻撃 障害物に阻まれました");
                StartRetractPhase();
                return true;
            }

            return false;
        }

        private Vector3 GetTargetPosition()
        {
            if (boss.Player != null)
            {
                return boss.Player.transform.position + Vector3.up * 1f; // 首〜胸元あたりを狙う
            }
            return boss.LastHeardSoundPosition;
        }
    }
}
