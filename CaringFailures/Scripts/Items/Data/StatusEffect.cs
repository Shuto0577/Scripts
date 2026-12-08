using System;

namespace CaringFailures
{
    /// <summary>
    /// ステータスへの効果を表す構造体。
    /// 薬・特殊効果付き餌などで使用される。
    /// </summary>
    [Serializable]
    public struct StatusEffect
    {
        /// <summary>対象ステータス</summary>
        public StatusType targetStatus;

        /// <summary>true で付与、false で解除</summary>
        public bool add;
    }
}
