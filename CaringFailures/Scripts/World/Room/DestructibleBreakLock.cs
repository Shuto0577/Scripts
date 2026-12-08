using RipVertices.QuickDestruction;
using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// Quick Destruction の破壊物を「こちらが BreakNow を呼んだときだけ壊れる」状態にする。
    ///
    /// Quick Destruction には独自の壊れ方（衝突・落下ダメージ、周りへの衝撃の伝播、
    /// 他の破壊物の爆発・衝撃波、足場を失ったときの崩落）があり、プロファイル次第でどれかが有効になっている。
    /// プロファイルの設定に頼ると、別のプロファイルを選んだ瞬間に抜けが生まれるため、起動時にコードで全部止める。
    ///
    /// プロファイルは他の破壊物とも共有しているアセットなので、複製してからその破壊物にだけ適用する。
    /// 下限ダメージを無限大にすると、外から来るダメージはすべて「押されるだけ」になる（BreakNow は下限に関係なく壊す）。
    /// </summary>
    public static class DestructibleBreakLock
    {
        /// <summary>
        /// 指定した破壊物の独自の壊れ方を止める。
        /// </summary>
        /// <returns>複製したプロファイル。持ち主が破棄されるときに Destroy すること（プロファイルが無ければ null）</returns>
        public static DestructionProfile Apply(DestructibleRoot root, string ownerName)
        {
            foreach (var node in root.GetComponentsInChildren<StructuralSupportNode>(true))
                node.enabled = false;

            DestructionProfile source = root.Profile;
            if (source == null) return null;

            DestructionProfile locked = Object.Instantiate(source);
            locked.name = $"{source.name}（{ownerName} 専用：指示したときだけ壊れる）";
            locked.CollisionDamage = false;
            locked.FallDamage = false;
            locked.DamageTrigger = DamageTriggerMode.ScriptedOnly;
            locked.SpreadImpactToNearbyObjects = false;
            locked.MinimumHitDamage = float.MaxValue;
            root.Profile = locked;
            return locked;
        }
    }
}
