using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// 視線を当てている場所によって、使って効果があるかが変わる対象（汚れの無い所はモップで拭いても何も起きない部屋の面など）。
    /// 効果の無い所で「使う」と案内が出ると混乱するため、PlayerInteraction が CanInteract に加えてこれを確かめる。
    /// </summary>
    public interface IAimDependentTarget
    {
        /// <param name="aimPoint">視線が当たっている位置（ワールド）</param>
        bool HasEffectAt(ItemData selectedItem, Vector3 aimPoint);
    }
}
