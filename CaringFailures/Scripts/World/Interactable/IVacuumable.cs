using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// ノレンバのような自動掃除装置が、プレイヤーの手を介さずに回収できるゴミ。
    /// 回収したときの部屋の汚れの減り方は、ゴミ袋で回収した場合と同じにすること。
    /// </summary>
    public interface IVacuumable
    {
        /// <summary>吸い込む位置</summary>
        Vector3 Position { get; }

        /// <summary>自動掃除装置に吸い込まれた</summary>
        void CollectByVacuum();
    }
}
