using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using RipVertices.QuickDestruction;
using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// 破片の当たり判定のデータ（PhysX の形状）を、壊れる前に作っておく。
    ///
    /// Quick Destruction の破片の当たり判定は、壊れて動き出すときに初めて有効になり、
    /// その瞬間にメインスレッドで1つずつ作られる（壁を割ると1回で100個を超え、割れたフレームと
    /// 数フレーム後の遅れて動き出す破片の両方でカクついていた）。
    /// Physics.BakeMesh で同じメッシュ・同じ凸型か・同じ作り方の設定のデータを先に作っておくと、
    /// 有効にしたときはそれが使われる（エディタで壁の破片60個を比べ、有効化が 7.5ms → 0.6ms）。
    ///
    /// 作るのは読み込み時（Start）。Quick Destruction が Awake で当たり判定の有効・無効や設定を
    /// 決め終わった後でないと、実際に使う設定と食い違うため。
    /// Physics.BakeMesh はメインスレッド以外から呼べるので、並列に作る。
    /// </summary>
    public static class DestructibleColliderPrebaker
    {
        public static void Prebake(DestructibleRoot root, UnityEngine.Object context)
        {
            var targets = new List<(EntityId mesh, bool convex, MeshColliderCookingOptions options)>();
            var seen = new HashSet<(EntityId, bool, MeshColliderCookingOptions)>();

            foreach (var collider in root.GetComponentsInChildren<MeshCollider>(true))
            {
                // 今有効な物は、読み込み時にもう作られている
                if (collider.sharedMesh == null || (collider.enabled && collider.gameObject.activeInHierarchy)) continue;

                var key = (collider.sharedMesh.GetEntityId(), collider.convex, collider.cookingOptions);
                if (seen.Add(key)) targets.Add(key);
            }

            try
            {
                Parallel.For(0, targets.Count, i => Physics.BakeMesh(targets[i].mesh, targets[i].convex, targets[i].options));
            }
            catch (AggregateException e)
            {
                // 作れなかった分は、壊れて有効になる瞬間に作られる（遅くなるだけで当たり判定は正しい）
                Debug.LogError($"[DestructibleColliderPrebaker] {root.name} の破片の当たり判定を先に作れなかった。" +
                               $"壊れた瞬間に作られるため、そのときカクつく。{e.InnerException?.Message}", context);
            }
        }
    }
}
