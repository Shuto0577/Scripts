using System;
using System.Collections.Generic;
using UnityEngine;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 焦り度の計測で「交戦しているか」「どの敵を基準にするか」「攻撃が来ているか」を決める。
    ///
    /// 交戦の始まりは、最寄りの敵（PlayerTargetManager の索敵半径内）が気付いている時か、イベントの強制戦闘
    /// （<see cref="ForcedBattleEnemyRegistry"/>）の敵がいる時。始まった後は、交戦半径の中に気付いている敵が
    /// 1体でもいる間続ける。索敵半径の外へ逃げた瞬間に交戦が切れると、逃避を測れないため。
    ///
    /// 敵が何体いても同じルールで測れるよう、交戦中の敵をすべて見る。
    ///   - 向きと距離の基準（<see cref="EngagedEnemy"/>）は、交戦中の敵のうち最も近い1体
    ///   - 攻撃が来ているか（<see cref="IsAnyEnemyAttacking"/>）は、交戦中の敵のどれかが攻撃の最中か
    /// 最寄りの1体だけで決めると、入れ替わった瞬間に交戦が切れたり、別の敵の攻撃を見落としたりするため。
    /// </summary>
    [Serializable]
    public class PanicEngagementTracker
    {
        [Tooltip(
            "交戦が始まった後、この水平距離（m）以内に気付いている敵がいる間は交戦を続ける。索敵半径（PlayerTargetManager）より大きくする"
        )]
        [SerializeField]
        private float _engagementRadius = 30f;

        // コライダーから親の EnemyBaseController を引き直さないための覚え
        private readonly Dictionary<Collider, EnemyBaseController> _enemyByCollider =
            new Dictionary<Collider, EnemyBaseController>();

        private readonly List<EnemyBaseController> _engagedEnemies =
            new List<EnemyBaseController>();

        private bool _isEngaged;

        /// <summary>交戦を続ける水平距離（m）。周りの敵を集める範囲に使う。</summary>
        public float EngagementRadius => _engagementRadius;

        /// <summary>交戦中の敵のうち、プレイヤーに最も近い敵。交戦していなければ null。</summary>
        public EnemyBaseController EngagedEnemy { get; private set; }

        /// <summary>交戦中の敵のどれかが攻撃の最中か。</summary>
        public bool IsAnyEnemyAttacking { get; private set; }

        /// <summary>
        /// 交戦状況を更新する。
        /// </summary>
        /// <param name="nearestEnemyCollider">索敵半径内の最寄りの敵のコライダー（交戦の始まりの判定に使う）。</param>
        /// <param name="enemyCollidersAround">交戦半径の周りにある敵のコライダー（範囲の絞り込みはここで水平距離で行う）。</param>
        /// <param name="playerPosition">プレイヤーの位置。</param>
        public void Refresh(
            Collider nearestEnemyCollider,
            IReadOnlyList<Collider> enemyCollidersAround,
            Vector3 playerPosition
        )
        {
            EnemyBaseController nearest = ResolveEnemy(nearestEnemyCollider);
            EnemyBaseController forced = ForcedBattleEnemyRegistry.FindAlive();

            _engagedEnemies.Clear();
            AddIfEngaged(nearest, playerPosition);
            for (int i = 0; i < enemyCollidersAround.Count; i++)
            {
                AddIfEngaged(ResolveEnemy(enemyCollidersAround[i]), playerPosition);
            }
            // 強制戦闘の敵（クラゲなど）はステージの外を回るので、距離に関係なく交戦相手にする
            if (forced != null && !_engagedEnemies.Contains(forced))
                _engagedEnemies.Add(forced);

            bool startsEngagement = IsEngageable(nearest) || forced != null;
            _isEngaged = _isEngaged ? _engagedEnemies.Count > 0 : startsEngagement;
            if (!_isEngaged)
                _engagedEnemies.Clear();

            EngagedEnemy = FindClosest(playerPosition);
            IsAnyEnemyAttacking = _engagedEnemies.Exists(enemy => enemy.IsAttacking);
        }

        private void AddIfEngaged(EnemyBaseController enemy, Vector3 playerPosition)
        {
            if (
                IsEngageable(enemy)
                && HorizontalDistance(enemy.transform.position, playerPosition) <= _engagementRadius
                && !_engagedEnemies.Contains(enemy)
            )
            {
                _engagedEnemies.Add(enemy);
            }
        }

        private EnemyBaseController FindClosest(Vector3 playerPosition)
        {
            EnemyBaseController closest = null;
            float closestDistance = float.MaxValue;
            foreach (EnemyBaseController enemy in _engagedEnemies)
            {
                float distance = HorizontalDistance(enemy.transform.position, playerPosition);
                if (distance < closestDistance)
                {
                    closestDistance = distance;
                    closest = enemy;
                }
            }
            return closest;
        }

        private EnemyBaseController ResolveEnemy(Collider enemyCollider)
        {
            if (enemyCollider == null)
                return null;
            if (!_enemyByCollider.TryGetValue(enemyCollider, out EnemyBaseController enemy))
            {
                enemy = enemyCollider.GetComponentInParent<EnemyBaseController>();
                _enemyByCollider[enemyCollider] = enemy;
            }
            return enemy;
        }

        /// <summary>
        /// プレイヤーに気付いていて（警戒中）、生きている敵か。
        /// 敵の操作クラスを持たない対象は、気付いているか分からないため交戦相手にしない。
        /// </summary>
        private static bool IsEngageable(EnemyBaseController enemy)
        {
            return enemy != null
                && enemy.isActiveAndEnabled
                && enemy.IsAlerted
                && !enemy.Status.IsDead;
        }

        private static float HorizontalDistance(Vector3 a, Vector3 b)
        {
            return Vector2.Distance(new Vector2(a.x, a.z), new Vector2(b.x, b.z));
        }
    }
}
