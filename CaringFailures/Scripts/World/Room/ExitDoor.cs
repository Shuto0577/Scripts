using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// お世話部屋の出口ドアに付けるインタラクタブルコンポーネント。
    /// StageSession.IsExitReady が true のときのみインタラクト可能になり、
    /// インタラクトすると StageSession.ExitStage() を呼び出して1日を終了します。
    /// </summary>
    public class ExitDoor : MonoBehaviour, IInteractable
    {
        [Tooltip("シーン内のStageSessionへの参照")]
        [SerializeField] private StageSession _stageManager;

        public bool CanInteract(ItemData selectedItem)
        {
            return _stageManager != null && _stageManager.IsExitReady;
        }

        public void OnInteract(PlayerInteraction interactor)
        {
            if (_stageManager == null || !_stageManager.IsExitReady) return;
            _stageManager.ExitStage();
        }

        public void OnInteractHold(PlayerInteraction interactor) { }

        public string GetInteractPrompt()
        {
            if (_stageManager == null || !_stageManager.IsExitReady)
                return "（まだ帰れない...）";
            return "退勤する";
        }
    }
}
