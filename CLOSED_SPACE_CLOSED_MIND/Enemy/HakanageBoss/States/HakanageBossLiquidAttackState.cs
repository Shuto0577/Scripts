using UnityEngine;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 遠距離攻撃。予備動作後、液体弾を liquidShotCount 本 liquidFanAngle の扇形に均等射出し、着弾地点に一定時間ダメージを与える HakanageBossPoisonArea を生成する（ひるみなし）。
    /// アニメ導入時は TODO 箇所に Animator.SetTrigger を追加する。
    /// </summary>
    public sealed class HakanageBossLiquidAttackState : HakanageBossBaseState
    {
        private enum Phase
        {
            Windup,
            Fire,
            Done,
        }

        private Phase _phase;
        private float _phaseTimer;

        public HakanageBossLiquidAttackState(HakanageBossController controller)
            : base(controller) { }

        public override void Enter()
        {
            DevLog.Log("[HakanageBoss] 遠距離攻撃2（液体）ステート開始");
            _phase = Phase.Windup;
            _phaseTimer = 0f;

            if (con.Agent != null)
            {
                con.Agent.ResetPath();
                con.Agent.isStopped = true;
            }

            // TODO: アニメーション導入時はここで Animator.SetTrigger("LiquidWindup") を追加
        }

        public override void Update()
        {
            _phaseTimer += Time.deltaTime;

            switch (_phase)
            {
                case Phase.Windup:
                    // 予備動作中はプレイヤー方向を向く
                    if (con.Player != null)
                    {
                        Vector3 dir = con.Player.transform.position - con.transform.position;
                        dir.y = 0f;
                        if (dir.sqrMagnitude > 0.001f)
                        {
                            con.transform.rotation = Quaternion.Slerp(
                                con.transform.rotation,
                                Quaternion.LookRotation(dir.normalized),
                                Time.deltaTime * 5f
                            );
                        }
                    }

                    if (_phaseTimer >= con.LiquidWindupDuration)
                    {
                        FireLiquid();
                        _phase = Phase.Fire;
                        _phaseTimer = 0f;
                        // TODO: アニメーション導入時はここで Animator.SetTrigger("LiquidFire") を追加
                    }
                    break;

                case Phase.Fire:
                    // 発射後は少し待ってから終了（エフェクトが見える時間を確保）
                    if (_phaseTimer >= 0.3f)
                    {
                        _phase = Phase.Done;
                    }
                    break;

                case Phase.Done:
                    con.ChangeState(
                        new HakanageBossWaitState(
                            con,
                            con.WaitAfterAttackDuration,
                            new HakanageBossStartState(con)
                        )
                    );
                    break;
            }
        }

        public override void Exit()
        {
            if (con.Agent != null)
            {
                con.Agent.isStopped = false;
            }
        }

        private float _fallbackTargetDistance = 10f; // プレイヤーがいないときのフォールバック用射出距離
        private float _aimHeightOffset = 0.5f; // プレイヤーを狙う際の、足元からの高さオフセット

        private void FireLiquid()
        {
            Vector3 targetPos =
                con.Player != null
                    ? con.Player.transform.position + Vector3.up * _aimHeightOffset
                    : con.transform.position + con.transform.forward * _fallbackTargetDistance;

            int count = Random.Range(con.LiquidShotMinCount, con.LiquidShotMaxCount + 1);
            float fanAngle = con.LiquidFanAngle;
            // 扇形の左端から右端へ均等配置（count=1 なら正面のみ）
            float startAngle = count > 1 ? -fanAngle * 0.5f : 0f;
            float angleStep = count > 1 ? fanAngle / (count - 1) : 0f;

            for (int i = 0; i < count; i++)
            {
                float angle = startAngle + angleStep * i;
                Vector3 dir = Quaternion.Euler(0f, angle, 0f) * con.transform.forward;
                dir.Normalize();

                Vector3 spawnPos = con.LiquidFirePos.position;

                HakanageBossLiquidProjectile proj = con.SpawnLiquid(spawnPos);

                // 各弾の目標は扇形の各方向へ十分遠い地面上の点にする
                // targetPosからの距離ではなく、スポーン位置からdirの方向に伸ばした先を目標にする
                float range = Vector3.Distance(spawnPos, targetPos);
                Vector3 adjustedTarget = spawnPos + dir * range;
                // Y座標はプレイヤーの地面と同じ高さにそろえる（正しい放物線になるよう）
                adjustedTarget.y = targetPos.y;
                proj.Initialize(
                    con,
                    spawnPos,
                    adjustedTarget,
                    con.LiquidDamage,
                    con.DamageAreaDuration,
                    con.DamageAreaInterval,
                    con.PoisonDuration,
                    con.PoisonDamagePerTick,
                    con.PoisonTickInterval
                );
            }
        }
    }
}
