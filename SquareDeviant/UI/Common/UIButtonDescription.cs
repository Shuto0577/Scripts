using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Localization;


public class UIButtonDescription : MonoBehaviour, ISelectHandler
{
    [Tooltip("ローカライズされた説明テキスト（Localization対応）")]
    [SerializeField] private LocalizedString localizedDescription;

    [Tooltip("送り先のUIDescriptionDisplay。未設定の場合はScene内を自動検索する。")]
    [SerializeField] private UIDescriptionDisplay targetDisplay;


    private string _resolvedText = string.Empty;

    private void Start()
    {
        if (targetDisplay == null)
            targetDisplay = Object.FindFirstObjectByType<UIDescriptionDisplay>();
    }

    private void OnEnable()
    {
        if (localizedDescription != null && !localizedDescription.IsEmpty)
        {
            localizedDescription.StringChanged += OnLocalizedStringChanged;
        }
    }

    private void OnDisable()
    {
        if (localizedDescription != null && !localizedDescription.IsEmpty)
        {
            localizedDescription.StringChanged -= OnLocalizedStringChanged;
        }
    }


    private void OnLocalizedStringChanged(string value)
    {
        _resolvedText = value;

        if (targetDisplay != null
            && EventSystem.current != null
            && EventSystem.current.currentSelectedGameObject == gameObject)
        {
            targetDisplay.SetDescription(_resolvedText);
        }
    }

    public void OnSelect(BaseEventData eventData)
    {
        if (targetDisplay != null)
            targetDisplay.SetDescription(_resolvedText);
    }


    public void SetDescriptionText(string text)
    {
        _resolvedText = text;
    }
}
