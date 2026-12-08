using UnityEngine;
using System;

namespace CaringFailures
{
    /// <summary>
    /// 部屋の汚れ（埃・食べ散らかし等）を表すオブジェクト。
    /// 仕様上「モップ：選択中にインタラクトで部屋の汚れを落とす」ため、モップ系の道具を
    /// 選択している場合のみ掃除できる。
    /// </summary>
    public class TrashObject : MonoBehaviour, IItemTarget
    {
        [Tooltip("このゴミを掃除した際に減る汚れ度")]
        [SerializeField] private float _dirtValue = 10f;
        
        public static event Action<TrashObject> OnTrashCreated;
        public static event Action<TrashObject> OnTrashCleaned;

        private bool _isCleaned = false;

        private void Start()
        {
            OnTrashCreated?.Invoke(this);
            if (RoomEnvironment.Instance != null)
            {
                RoomEnvironment.Instance.AddDirt(_dirtValue);
            }
        }

        public bool CanInteract(ItemData selectedItem)
        {
            // モップを持っているときのみ掃除できる（仕様：モップ＝部屋の汚れを落とす道具）
            return selectedItem is CaringToolData tool && tool.ToolType == CaringToolType.Mop;
        }

        public void OnInteract(PlayerInteraction interactor)
        {
            var tool = interactor?.GetSelectedItem() as CaringToolData;
            CleanUp(tool);
        }

        /// <summary>
        /// 汚れを掃除する。ノレンバ等の自動掃除装置からは道具なし（tool = null）で呼ばれる。
        /// </summary>
        public void CleanUp(CaringToolData tool = null)
        {
            if (_isCleaned) return;
            _isCleaned = true;
            OnTrashCleaned?.Invoke(this);
            if (RoomEnvironment.Instance != null)
            {
                RoomEnvironment.Instance.CleanDirt(_dirtValue);
            }

            // 金のモップ・アロマモップ等、道具固有の追加効果（サブクラスのOnCleanedオーバーライド）を適用
            if (tool != null)
            {
                var monster = FindAnyObjectByType<BaseCaringTargetBehaviour>();
                tool.OnCleanedAt(monster, _dirtValue, transform.position);
            }

            Destroy(gameObject);
        }

        public void OnInteractHold(PlayerInteraction interactor) {}

        public string GetInteractPrompt() { return "掃除する"; }
        
        private void OnDestroy()
        {
            // CleanUp経由でない破壊（シーン遷移等）にも対応
            if (!_isCleaned)
            {
                OnTrashCleaned?.Invoke(this);
            }
        }
    }
}
