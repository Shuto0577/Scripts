using UnityEngine;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 攻撃を受けて怯むステート。
    /// </summary>
    public sealed class TutorialBossFlinchState : TutorialBossBaseState
    {
        // Flinchステートに入れないまま経過したら、トリガー取りこぼしとみなして復帰する
        private const float FlinchStateTimeout = 3f;

        private float _timer;

        public TutorialBossFlinchState(TutorialBossController controller)
            : base(controller) { }

        public override bool IsCommitted => true;

        public override void Enter()
        {
            DevLog.Log("[TutorialBoss] 怯みステート開始");

            _timer = 0f;

            if (boss.Agent != null && boss.Agent.isOnNavMesh)
            {
                boss.Agent.ResetPath();
                // 経路を消すだけでは、直前のステートが動かす指示を残していると怯みながら滑るため止める
                boss.SetAgentStopped(true);
            }

            if (boss.Animator != null)
            {
                boss.Animator.SetTrigger(TutorialBossAnimatorParams.Flinch);
            }
        }

        public override void Update()
        {
            _timer += Time.deltaTime;

            if (boss.Animator == null)
            {
                ReturnToCombat();
                return;
            }

            AnimatorStateInfo stateInfo = boss.Animator.GetCurrentAnimatorStateInfo(0);

            if (
                stateInfo.shortNameHash == TutorialBossAnimatorParams.Flinch
                && stateInfo.normalizedTime >= 1.0f
            )
            {
                ReturnToCombat();
                return;
            }

            // 何らかの理由でFlinchの再生が終わらない場合に、永久に怯んだままになるのを防ぐ保険
            if (_timer >= FlinchStateTimeout)
            {
                Debug.LogWarning(
                    "[TutorialBoss] Flinchステートが完了しませんでした。タイムアウトで復帰します。"
                );
                ReturnToCombat();
            }
        }

        private void ReturnToCombat()
        {
            if (boss.IsAlerted)
            {
                boss.ChangeState(new TutorialBossChaseState(boss));
            }
            else
            {
                boss.ChangeState(new TutorialBossPatrolState(boss));
            }
        }

        public override void Exit()
        {
            DevLog.Log("[TutorialBoss] 怯みステート終了");
            boss.SetAgentStopped(false);
        }
    }
}
