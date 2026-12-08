using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 再生中に置いた家具・柱・壁を含めて、指定した範囲の NavMesh を作り直す。
    /// 焼いておいた NavMesh は配置が毎回変わるので使えないため、配置の直後にここで作る。
    /// </summary>
    public static class ArenaNavMeshBaker
    {
        /// <summary>
        /// 範囲内の当たり判定から NavMesh を作って登録する。不要になったら戻り値の Remove を呼ぶ。
        /// </summary>
        /// <param name="agentRadius">
        /// 障害物からどれだけ離して歩かせるか（m）。エージェントの種類の設定より大きい体のボスが、
        /// 家具の角に体をめり込ませないように、種類の設定を上書きする。
        /// </param>
        public static NavMeshDataInstance Bake(
            Bounds bounds,
            int agentTypeId,
            float agentRadius,
            LayerMask layers
        )
        {
            // 同じフレームで置いた・動かした物の当たり判定を、今の位置にそろえてから集める。
            // 物理の位置の自動同期（Auto Sync Transforms）はオフなので、そろえないと、
            // 原点に作ってから動かした柱・薄い壁は作った時の位置のまま集められ、見えている場所に穴が開かない（すり抜けられる）
            Physics.SyncTransforms();

            var sources = new List<NavMeshBuildSource>();
            NavMeshBuilder.CollectSources(
                bounds,
                layers,
                NavMeshCollectGeometry.PhysicsColliders,
                0,
                new List<NavMeshBuildMarkup>(),
                sources
            );

            NavMeshBuildSettings settings = NavMesh.GetSettingsByID(agentTypeId);
            settings.agentRadius = agentRadius;
            NavMeshData data = NavMeshBuilder.BuildNavMeshData(
                settings,
                sources,
                bounds,
                Vector3.zero,
                Quaternion.identity
            );
            return NavMesh.AddNavMeshData(data);
        }
    }
}
