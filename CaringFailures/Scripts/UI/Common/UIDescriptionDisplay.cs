using TMPro;
using UnityEngine;

namespace CaringFailures
{
    /// <summary>選択中のボタンの説明文を表示する欄（タイトル画面の下部など）。</summary>
    [RequireComponent(typeof(TextMeshProUGUI))]
    public class UIDescriptionDisplay : MonoBehaviour
    {
        private TextMeshProUGUI _text;

        private void Awake()
        {
            _text = GetComponent<TextMeshProUGUI>();
            _text.text = string.Empty;
        }

        public void SetDescription(string description) => _text.text = description;
    }
}
