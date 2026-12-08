using UnityEngine;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 死亡ステート。
    /// AI制御と物理演算を停止する終端ステート。
    /// </summary>
    public sealed class HakanageBossDeathState : HakanageBossBaseState
    {
        public HakanageBossDeathState(HakanageBossController controller)
            : base(controller) { }

        public override void Enter()
        {
            DevLog.Log("[HakanageBoss] 死亡ステート開始");

            if (con.Agent != null)
            {
                con.Agent.enabled = false;
            }

            if (con.EnemyCollider != null)
            {
                con.EnemyCollider.enabled = false;
            }

            // TODO: アニメーション導入時はここで Animator.SetTrigger("Die") を追加
        }

        public override void Update() { }
    }
}
