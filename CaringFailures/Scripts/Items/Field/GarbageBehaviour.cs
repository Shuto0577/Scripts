using UnityEngine;
using UnityEngine.Serialization;

namespace CaringFailures
{
    /// <summary>
    /// 床に落ちているゴミ。部屋に出た時点でゴミの量を足し、拾われたときに同じ量を引く
    /// （足す側が別の場所にあると、個数と量が食い違って他のゴミの量まで消してしまう）。
    /// </summary>
    public class GarbageBehaviour : MonoBehaviour, IItemTarget, IVacuumable
    {
        [Tooltip("このゴミ1個が部屋のゴミの量（RoomEnvironment.RoomGarbageLevel、0～100）に与える量。出現時に足し、拾うと引く")]
        [FormerlySerializedAs("_cleanAmount")]
        [SerializeField] private float _garbageAmount = 10f;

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
            Collect();
            Debug.Log("[Garbage] ゴミを掃除した。");
        }

        public Vector3 Position => transform.position;

        public void CollectByVacuum()
        {
            Collect();
            Debug.Log("[Garbage] ゴミが自動掃除で吸い込まれた。");
        }

        private void Collect()
        {
            if (RoomEnvironment.Instance != null)
            {
                RoomEnvironment.Instance.CleanGarbage(_garbageAmount);
            }

            Destroy(gameObject);
        }

        public void OnInteractHold(PlayerInteraction interactor) { }

        public string GetInteractPrompt() => "ゴミを掃除する";
    }
}
