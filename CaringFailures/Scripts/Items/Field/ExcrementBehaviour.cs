using UnityEngine;
using UnityEngine.Serialization;

namespace CaringFailures
{
    /// <summary>
    /// 排泄物の塊。部屋に出た時点でゴミの量を足し、ゴミ袋で拾ったときに同じ量を引く。
    ///
    /// 足す側と引く側で別々の値を持つと、拾っても汚れが残り続ける
    /// （以前は排泄で30足し、拾うと20しか引かれず、見えないゴミが10ずつ溜まっていた）。
    /// </summary>
    public class ExcrementBehaviour : MonoBehaviour, IItemTarget
    {
        [Tooltip("この排泄物が部屋のゴミの量（RoomEnvironment.RoomGarbageLevel、0～100）に与える量")]
        [FormerlySerializedAs("_cleanAmount")]
        [SerializeField] private float _garbageAmount = 20f;

        private void Start()
        {
            RoomEnvironment.Instance?.AddGarbage(_garbageAmount);
        }

        public bool CanInteract(ItemData selectedItem)
        {
            // ゴミ袋を持っているときのみ掃除できる
            return selectedItem is CaringToolData tool && tool.ToolType == CaringToolType.GarbageBag;
        }

        public void OnInteract(PlayerInteraction interactor)
        {
            RoomEnvironment.Instance?.CleanGarbage(_garbageAmount);

            Debug.Log("[Excrement] 排泄物を掃除した。");
            Destroy(gameObject);
        }

        public void OnInteractHold(PlayerInteraction interactor) { }

        public string GetInteractPrompt() => "排泄物を掃除する";
    }
}
