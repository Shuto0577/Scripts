using UnityEngine;
using UnityEngine.Assertions;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// チュートリアルボスのクリップに置いたアニメーションイベントを受け、<see cref="TutorialBossController"/> へ渡す。
    /// アニメーションイベントは Animator と同じ GameObject のスクリプトを関数名で呼ぶので、ボスのルートに置く。
    /// 関数名はクリップ側に書かれているため、名前を変えるときはクリップのイベントも直す。
    /// </summary>
    [RequireComponent(typeof(TutorialBossController))]
    public sealed class TutorialBossAnimationEventRelay : MonoBehaviour
    {
        private TutorialBossController _controller;

        private void Awake()
        {
            _controller = GetComponent<TutorialBossController>();
            Assert.IsNotNull(_controller, $"{name}: TutorialBossController がありません");
        }

        /// <summary>通常攻撃の当たり判定を入れるAnimationEvent。</summary>
        public void TriggerEnableHitbox() =>
            _controller.HandleAnimationEvent(TutorialBossAnimationEvent.MeleeHitStart);

        /// <summary>通常攻撃の当たり判定を切るAnimationEvent。</summary>
        public void TriggerDisableHitbox() =>
            _controller.HandleAnimationEvent(TutorialBossAnimationEvent.MeleeHitEnd);

        /// <summary>鎌の軌跡を出し始めるAnimationEvent。</summary>
        public void ShowScytheTrail() =>
            _controller.HandleAnimationEvent(TutorialBossAnimationEvent.ScytheTrailShow);

        /// <summary>鎌の軌跡を止めるAnimationEvent。</summary>
        public void HideScytheTrail() =>
            _controller.HandleAnimationEvent(TutorialBossAnimationEvent.ScytheTrailHide);

        /// <summary>特殊攻撃のアニメーション中、一番ワイヤーを射出するのに適したポーズで呼ばれるAnimationEvent。</summary>
        public void OnSpecialAttackPoseReady() =>
            _controller.HandleAnimationEvent(TutorialBossAnimationEvent.SpecialAttackPoseReady);

        /// <summary>通常攻撃2で、腕を伸ばして振りに入る箇所で呼ばれるAnimationEvent。1クリップ内で複数回呼んでよい。</summary>
        public void OnAttack2ReachExtend() =>
            _controller.HandleAnimationEvent(TutorialBossAnimationEvent.Attack2ReachExtend);

        /// <summary>通常攻撃2で、腕を戻し終えた箇所で呼ばれるAnimationEvent。1クリップ内で複数回呼んでよい。</summary>
        public void OnAttack2ReachRetract() =>
            _controller.HandleAnimationEvent(TutorialBossAnimationEvent.Attack2ReachRetract);

        /// <summary>通常攻撃2で、伸びた腕全体の攻撃判定を始めるAnimationEvent。振り始めに置く。</summary>
        public void EnableArmSweepHitbox() =>
            _controller.HandleAnimationEvent(TutorialBossAnimationEvent.Attack2ArmSweepStart);

        /// <summary>通常攻撃2で、伸びた腕全体の攻撃判定を止めるAnimationEvent。振り切った直後に置く。</summary>
        public void DisableArmSweepHitbox() =>
            _controller.HandleAnimationEvent(TutorialBossAnimationEvent.Attack2ArmSweepEnd);

        /// <summary>通常攻撃2で、振り下ろした鎌が地面に刺さった瞬間に呼ばれるAnimationEvent。</summary>
        public void OnAttack2GroundImpact() =>
            _controller.HandleAnimationEvent(TutorialBossAnimationEvent.Attack2GroundImpact);

        /// <summary>通常攻撃2で、地面に刺した鎌を引きずり始める箇所で呼ばれるAnimationEvent。</summary>
        public void OnAttack2GroundDragStart() =>
            _controller.HandleAnimationEvent(TutorialBossAnimationEvent.Attack2GroundDragStart);

        /// <summary>通常攻撃2で、鎌が地面から離れる箇所で呼ばれるAnimationEvent。</summary>
        public void OnAttack2GroundDragEnd() =>
            _controller.HandleAnimationEvent(TutorialBossAnimationEvent.Attack2GroundDragEnd);
    }
}
