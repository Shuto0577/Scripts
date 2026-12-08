namespace CaringFailures
{
    public interface IInteractable
    {
        bool CanInteract(ItemData selectedItem);
        void OnInteract(PlayerInteraction interactor);
        void OnInteractHold(PlayerInteraction interactor); // 長押し対応用
        string GetInteractPrompt();
    }
}
