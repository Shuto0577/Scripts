using UnityEngine;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 煙に紛れて消え、別の場所の煙から走り出てくる奇襲（焦り度検証用の演出でだけ使う）。
    /// 煙を出す・音を鳴らす・どこから出るかを決めるのは演出の側（TBossIllusionPhase）で、
    /// このステートは「煙が体を覆ったら透けて消え、言われた場所で透けた状態から現れ、踏み込み斬りへ移る」だけを受け持つ。
    /// 現れた後は通常攻撃のステートが走り込みから振りまで行う（煙から走り出てくる見た目になる）。
    /// </summary>
    public sealed class TBossSmokeAmbushState : TutorialBossBaseState
    {
        private readonly TBossSmokeFade _fade;
        private readonly float _fadeOutDelay;
        private readonly float _fadeOutSeconds;
        private readonly float _maxHiddenSeconds;
        private float _timer;
        private bool _hasStartedFadeOut;
        private bool _hasEmerged;

        /// <param name="fadeOutDelay">ステートに入ってから透け始めるまで（煙が体を覆うまで）の秒数。</param>
        /// <param name="fadeOutSeconds">透け始めてから消えきるまでの秒数。</param>
        /// <param name="maxHiddenSeconds">
        /// 消えている時間の上限。演出の側が呼び戻さなかった時に、消えたままにならないための歯止め。
        /// </param>
        public TBossSmokeAmbushState(
            TutorialBossController controller,
            TBossSmokeFade fade,
            float fadeOutDelay,
            float fadeOutSeconds,
            float maxHiddenSeconds
        )
            : base(controller)
        {
            _fade = fade;
            _fadeOutDelay = fadeOutDelay;
            _fadeOutSeconds = fadeOutSeconds;
            _maxHiddenSeconds = maxHiddenSeconds;
        }

        /// <summary>消えきっているか。</summary>
        public bool IsHidden => _fade.IsHidden;

        public override bool IsCommitted => true;
        public override bool IgnoresFlinch => true;

        public override void Enter()
        {
            _timer = 0f;
            if (boss.Agent != null && boss.Agent.isOnNavMesh)
            {
                boss.Agent.ResetPath();
            }
            boss.SetAgentStopped(true);

            // 煙が上がった時点で殴れないようにする（煙で体が覆われていくのに殴れると不自然で、
            // 被弾で別のステートへ差し替わると、消えかけのまま止まるため）
            _fade.DisableHits();
        }

        public override void Update()
        {
            _timer += Time.deltaTime;
            if (!_hasStartedFadeOut)
            {
                if (_timer >= _fadeOutDelay)
                {
                    _hasStartedFadeOut = true;
                    _fade.FadeOut(_fadeOutSeconds);
                }
                return;
            }

            if (_timer >= _fadeOutDelay + _fadeOutSeconds + _maxHiddenSeconds)
            {
                Debug.LogWarning(
                    "[TutorialBoss] 煙から呼び戻されなかったため、消えた場所に現れます"
                );
                Emerge(boss.transform.position, _fadeOutSeconds);
            }
        }

        /// <summary>指定した位置に透けた状態から現れ、プレイヤーへ走り込んで踏み込み斬りを出す。</summary>
        public void Emerge(Vector3 position, float fadeInSeconds)
        {
            if (boss.Agent != null && boss.Agent.isOnNavMesh)
            {
                boss.Agent.Warp(position);
            }
            else
            {
                boss.transform.position = position;
            }
            FacePlayerImmediately();
            _hasEmerged = true;
            _fade.FadeIn(fadeInSeconds);
            boss.ChangeState(new TutorialBossNormalAttackState(boss));
        }

        public override void Exit()
        {
            // 倒れたプレイヤーを見て巡回へ戻る時など、呼び戻される前に抜けても消えたままにしない
            if (!_hasEmerged)
            {
                _fade.FadeIn(_fadeOutSeconds);
            }
            boss.SetAgentStopped(false);
        }

        private void FacePlayerImmediately()
        {
            if (boss.Player == null)
                return;

            Vector3 toPlayer = boss.Player.transform.position - boss.transform.position;
            toPlayer.y = 0f;
            if (toPlayer.sqrMagnitude > 0.0001f)
            {
                boss.transform.rotation = Quaternion.LookRotation(toPlayer.normalized);
            }
        }
    }
}
