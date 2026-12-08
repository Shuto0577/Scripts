using TMPro;
using UnityEngine;


public class UIDescriptionDisplay : MonoBehaviour
{
    [SerializeField] private TextMeshProUGUI descriptionText;

    private void Awake()
    {
        if (descriptionText == null)
            descriptionText = GetComponent<TextMeshProUGUI>();
    }


    public void SetDescription(string text)
    {
        if (descriptionText != null)
            descriptionText.text = text;
    }

    public void ClearDescription()
    {
        if (descriptionText != null)
            descriptionText.text = string.Empty;
    }
}
