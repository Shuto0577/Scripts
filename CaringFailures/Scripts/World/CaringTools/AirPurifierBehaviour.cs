using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// 空気清浄機：部屋に置いてスイッチを入れている間、埃が発生しにくくなる。化け物に殴られると壊れる（耐久度1）。
    /// アイテム案.md では世話道具系に分類される。スイッチ・壊れ判定は BaseCaringToolBehaviour が持つ。
    /// </summary>
    public class AirPurifierBehaviour : BaseCaringToolBehaviour
    {
        public static AirPurifierBehaviour Instance { get; private set; }

        /// <summary>
        /// お世話部屋の埃を抑えている最中か。スイッチが入っていても、お世話部屋の外に置かれていれば効かない。
        /// </summary>
        public bool IsPurifyingCareRoom => IsRunning && IsInCareRoom;

        protected override void Awake()
        {
            base.Awake();
            if (Instance == null) Instance = this;
        }

        protected override void OnDestroy()
        {
            base.OnDestroy();
            if (Instance == this) Instance = null;
        }
    }
}
