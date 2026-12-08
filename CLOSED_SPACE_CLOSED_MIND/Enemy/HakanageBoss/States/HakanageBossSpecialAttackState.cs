using UnityEngine;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 手下（HakanageBossMinionProjectile）を生成してプレイヤーへ向かわせる特殊攻撃。上昇は魚のような揺らぎにする。
    /// 予備動作アニメ導入時は TODO 箇所に Animator.SetTrigger("Roar") を追加する。
    /// </summary>
    public sealed class HakanageBossSpecialAttackState : HakanageBossBaseState
    {
        private float _timer;
        private const float FireInterval = 0.2f;

        public HakanageBossSpecialAttackState(HakanageBossController controller)
            : base(controller) { }

        public override void Enter()
        {
            DevLog.Log("[HakanageBoss] 特殊攻撃（手下生成）ステート開始");
            _timer = 0f;

            if (con.Agent != null)
            {
                con.Agent.ResetPath();
                con.Agent.isStopped = true;
            }

            // プレイヤーを向く
            if (con.Player != null)
            {
                Vector3 dir = (con.Player.transform.position - con.transform.position);
                dir.y = 0f;
                if (dir.sqrMagnitude > 0.001f)
                {
                    con.transform.rotation = Quaternion.LookRotation(dir.normalized);
                }
            }

            SpawnMinions();

            // TODO: アニメーション導入時はここで Animator.SetTrigger("Roar") を追加
        }

        public override void Update()
        {
            _timer += UnityEngine.Time.deltaTime;

            // 予備演出時間が終わったら待機ステートへ
            if (_timer >= con.SpecialSpawnDuration)
            {
                con.ChangeState(
                    new HakanageBossWaitState(
                        con,
                        con.WaitAfterAttackDuration,
                        new HakanageBossStartState(con)
                    )
                );
            }
        }

        public override void Exit()
        {
            if (con.Agent != null)
            {
                con.Agent.isStopped = false;
            }
        }

        private void SpawnMinions()
        {
            if (con.MinionPrefab == null || con.Player == null)
            {
                Debug.LogWarning("[HakanageBoss] MinionPrefab または Player が未設定です。");
                return;
            }

            int count = con.MinionCount;
            float angleStep = 360f / count;

            for (int i = 0; i < count; i++)
            {
                GameObject obj;
                if (con.MinionPrefab != null)
                {
                    obj = Object.Instantiate(con.MinionPrefab);
                }
                else
                {
                    obj = new GameObject("HakanageMinion");
                }

                if (!obj.TryGetComponent(out HakanageBossMinionProjectile minion))
                {
                    minion = obj.AddComponent<HakanageBossMinionProjectile>();
                }

                // 円周状に分散させる（angleStep * i）
                float delay = i * FireInterval;
                minion.Initialize(
                    con.transform,
                    con.Player.transform,
                    angleStep * i,
                    delay,
                    con.MinionDamage
                );
            }
        }
    }
}
