using UnityEngine;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// HakanageBossの全ステートが共有する基底クラス。
    /// コントローラへの参照を保持し、共通ロジックを提供する。
    /// </summary>
    public class HakanageBossBaseState : IEnemyState
    {
        protected HakanageBossController con;

        public HakanageBossBaseState(HakanageBossController controller)
        {
            con = controller;
        }

        public virtual void Enter() { }

        public virtual void Update() { }

        public virtual void LateUpdate() { }

        public virtual void Exit() { }
    }
}
