using UnityEngine;
using UnityEngine.AI;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 未発見時の徘徊。NoiseEventBus で音を検知したら SoundInvestigateState へ。光に入っても即発見せず、発見度（Awareness）が上限に達して ChaseState へ遷移する。
    /// ちらっと見えた程度（Suspicious）の間は立ち止まってプレイヤー方向を向くだけに留める。
    /// </summary>
    public sealed class TutorialBossPatrolState : TutorialBossBaseState
    {
        // 次のランダム徘徊目標までの待機タイマー
        private float _wanderTimer;
        private const float WanderInterval = 4f;
        private const float WanderRadius = 8f;

        // 怪しんで立ち止まり、見えた場所を見つめているか（怪しみ始めの1回だけ立ち止まる処理をするため）
        private bool _isStaringAtGlimpse;

        // プレイヤーへ向き直る補間速度
        private const float NoticeRotateSpeed = 3f;

        // 怪しんでいる間にプレイヤーが光から消えて、この時間（秒）見えなければ、見えた場所を確かめに行く
        private const float GlimpseCheckDelay = 1f;

        // 今回の「怪しい」の間に実際にプレイヤーを光で捉えたか。
        // 音の調査から戻った直後など、見てもいないのに古い既知位置へ確かめに行かないための区別
        private bool _sawPlayerWhileSuspicious;
        private float _glimpseLostTimer;

        public TutorialBossPatrolState(TutorialBossController controller)
            : base(controller) { }

        public override bool AllowsLookAround => true;

        // 巡回中は、怪しんで見つめている間だけ顔を向ける
        public override bool AimsHeadAtPlayer => boss.Perception.IsSuspicious;

        public override void Enter()
        {
            DevLog.Log("[TutorialBoss] パトロールステート開始");

            // 交戦が終わったので、次に見つけた時は攻撃までの待ち時間を新しく決める
            boss.EndCombatTempo();

            if (boss.Agent != null)
            {
                boss.Agent.speed = boss.Movement.WalkSpeed;
                boss.SetAgentStopped(false);
            }

            _wanderTimer = WanderInterval; // 即座に最初の目標を設定させる
            _isStaringAtGlimpse = false;

            // 音イベント購読
            NoiseEventBus.OnNoiseEmitted += OnSoundHeard;
        }

        public override void Update()
        {
            // 発見度が上限に達したら完全発見
            if (boss.Perception.IsFullyAware)
            {
                boss.SetAlerted(true);
                boss.ChangeState(new TutorialBossChaseState(boss));
                return;
            }

            // ちらっと見えた等で怪しんでいる間は、立ち止まって見えた場所を向く
            if (boss.Perception.IsSuspicious)
            {
                if (!_isStaringAtGlimpse)
                {
                    _isStaringAtGlimpse = true;
                    _sawPlayerWhileSuspicious = false;
                    _glimpseLostTimer = 0f;
                    // 立ち止まって、見えた場所を見つめる（顔と光はコントローラの顔向けで向ける）。
                    // ここで見渡しモーションを出すと、頭に付いた光が見えた相手から外れて発見度が下がり、目の前でも見つけられなくなる
                    if (boss.Agent != null)
                    {
                        boss.SetAgentStopped(true);
                    }
                }

                if (UpdateGlimpse())
                {
                    return;
                }

                FaceTowardLastKnown();
                return;
            }

            if (_isStaringAtGlimpse)
            {
                // 疑いが晴れたので徘徊を再開する
                _isStaringAtGlimpse = false;
                if (boss.Agent != null)
                {
                    boss.SetAgentStopped(false);
                }
            }

            // ランダム徘徊
            _wanderTimer += Time.deltaTime;
            if (_wanderTimer >= WanderInterval)
            {
                _wanderTimer = 0f;
                SetRandomWanderTarget();
            }
        }

        public override void Exit()
        {
            DevLog.Log("[TutorialBoss] パトロールステート終了");

            // 音イベント解除
            NoiseEventBus.OnNoiseEmitted -= OnSoundHeard;
        }

        private void SetRandomWanderTarget()
        {
            if (boss.Agent == null)
            {
                return;
            }

            // 現在地の周辺のランダムな地点をNavMesh上で探す
            Vector3 randomDir = Random.insideUnitSphere * WanderRadius;
            randomDir += boss.transform.position;
            randomDir.y = boss.transform.position.y;

            if (
                NavMesh.SamplePosition(
                    randomDir,
                    out NavMeshHit hit,
                    WanderRadius,
                    NavMesh.AllAreas
                )
            )
            {
                boss.Agent.SetDestination(hit.position);
            }
        }

        /// <summary>
        /// 怪しんでいる間にプレイヤーが光から消えたら、少し待ってから見えた場所を歩いて確かめに行く。
        /// 遷移した場合は true を返す。
        /// </summary>
        private bool UpdateGlimpse()
        {
            if (boss.Perception.IsPlayerVisible())
            {
                _sawPlayerWhileSuspicious = true;
                _glimpseLostTimer = 0f;
                return false;
            }

            if (!_sawPlayerWhileSuspicious || !boss.Perception.HasKnownPlayerPosition)
            {
                return false;
            }

            _glimpseLostTimer += Time.deltaTime;
            if (_glimpseLostTimer < GlimpseCheckDelay)
            {
                return false;
            }

            DevLog.Log("[TutorialBoss] 見えた気がした場所を確かめに行く");
            boss.ChangeState(
                new TutorialBossSearchState(
                    boss,
                    boss.Perception.LastKnownPlayerPosition,
                    cautious: true
                )
            );
            return true;
        }

        /// <summary>
        /// 怪しんでいる間、その場で最後に見えた場所へ向き直る（懐中電灯は体の向きに追従する）。
        /// 実際のプレイヤー位置を向くと、見えていないのに物陰の移動を目で追う透視になってしまう。
        /// </summary>
        private void FaceTowardLastKnown()
        {
            if (!boss.Perception.HasKnownPlayerPosition)
            {
                return;
            }

            FaceTowards(
                boss.Perception.LastKnownPlayerPosition,
                NoticeRotateSpeed,
                minSqrDistance: 0.001f
            );
        }

        private void OnSoundHeard(NoiseEvent data)
        {
            // 音よりもスポットライトでの視認を最優先する（完全発見のみ即座に切り替える）
            if (boss.Perception.IsFullyAware)
            {
                boss.SetAlerted(true);
                boss.ChangeState(new TutorialBossChaseState(boss));
                return;
            }

            // 音の届く範囲内か。音源に近いほど確信度が高い（遠ければ振り返るだけ、中くらいなら歩いて、近ければ走って向かう）
            if (!boss.TryHearSound(data, out float confidence))
            {
                return;
            }

            boss.LastHeardSoundPosition = data.Position;
            boss.Perception.NotifySoundHeard(confidence);
            boss.ChangeState(new TutorialBossSoundInvestigateState(boss, confidence));
        }
    }
}
