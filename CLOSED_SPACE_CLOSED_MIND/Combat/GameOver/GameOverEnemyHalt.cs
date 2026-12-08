using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Assertions;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// ゲームオーバーの演出が始まったら、場にいる敵をすべてその場で止める。
    /// 操作を止めたプレイヤーを、演出の間に敵が攻撃し続けないようにするため。
    /// 敵の行動（EnemyBaseController）と移動（NavMeshAgent）と攻撃の当たり判定（EnemyMeleeHitbox）を止める。
    /// </summary>
    public sealed class GameOverEnemyHalt : MonoBehaviour
    {
        [SerializeField]
        private ExplosionGameOverSequence _gameOver;

        private void Awake()
        {
            Assert.IsNotNull(_gameOver, $"{name}: ゲームオーバーの演出（_gameOver）が未設定です");
        }

        private void OnEnable() => _gameOver.Started += HaltAllEnemies;

        private void OnDisable() => _gameOver.Started -= HaltAllEnemies;

        private static void HaltAllEnemies()
        {
            foreach (EnemyBaseController enemy in FindObjectsByType<EnemyBaseController>())
            {
                enemy.enabled = false;
                NavMeshAgent agent = enemy.Agent;
                if (agent != null && agent.isOnNavMesh)
                    agent.isStopped = true;
                foreach (
                    EnemyMeleeHitbox hitbox in enemy.GetComponentsInChildren<EnemyMeleeHitbox>()
                )
                {
                    hitbox.DisableHitbox();
                    hitbox.enabled = false;
                }
            }
        }
    }
}
