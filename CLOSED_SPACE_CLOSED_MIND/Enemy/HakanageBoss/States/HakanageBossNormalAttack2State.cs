using UnityEngine;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 通常攻撃2ステート（保留中）。
    /// 現時点では空のスタブ実装。Startステートの選択肢には含めない。
    /// </summary>
    public sealed class HakanageBossNormalAttack2State : HakanageBossBaseState
    {
        public HakanageBossNormalAttack2State(HakanageBossController controller)
            : base(controller) { }

        public override void Enter()
        {
            DevLog.Log("[HakanageBoss] 通常攻撃2ステート開始（未実装）");
            // TODO: 通常攻撃2の実装（保留）
            con.ChangeState(
                new HakanageBossWaitState(
                    con,
                    con.WaitAfterAttackDuration,
                    new HakanageBossStartState(con)
                )
            );
        }
    }
}
