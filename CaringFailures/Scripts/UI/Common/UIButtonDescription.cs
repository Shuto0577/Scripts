using UnityEngine;
using UnityEngine.EventSystems;

namespace CaringFailures
{
    /// <summary>このボタンが選ばれたとき、説明欄（UIDescriptionDisplay）に説明文を出す。</summary>
    public class UIButtonDescription : MonoBehaviour, ISelectHandler
    {
        [SerializeField, TextArea] private string _description;
        [SerializeField] private UIDescriptionDisplay _display;

        private void Awake()
        {
            if (_display == null)
                Debug.LogError($"[UIButtonDescription] {name} の説明欄が未設定のため、説明文を出せない。", this);
        }

        public void OnSelect(BaseEventData eventData)
        {
            if (_display != null) _display.SetDescription(_description);
        }
    }
}
