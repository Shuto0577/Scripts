using System.Collections.Generic;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// イベントの強制戦闘で出てくる、距離に関係なく「戦闘中」の敵の一覧（クラゲなど）。
    /// こうした敵にはプレイヤーに気付いていない段階が無く、ステージの外を回るなど近づかない時間も長いので、
    /// 「近くの警戒中の敵」で交戦相手を決める仕組み（焦り度の検知）では拾えない。そのため敵の側からここへ登録する。
    /// 有効になった時に <see cref="Register"/>、無効になった時に <see cref="Unregister"/> を呼ぶ。
    /// </summary>
    public static class ForcedBattleEnemyRegistry
    {
        private static readonly List<EnemyBaseController> Enemies = new List<EnemyBaseController>();

        public static void Register(EnemyBaseController enemy)
        {
            if (!Enemies.Contains(enemy))
                Enemies.Add(enemy);
        }

        public static void Unregister(EnemyBaseController enemy) => Enemies.Remove(enemy);

        /// <summary>登録されている、生きていて有効な敵を1体返す。いなければ null。</summary>
        public static EnemyBaseController FindAlive()
        {
            foreach (EnemyBaseController enemy in Enemies)
            {
                if (enemy != null && enemy.isActiveAndEnabled && !enemy.Status.IsDead)
                    return enemy;
            }
            return null;
        }
    }
}
