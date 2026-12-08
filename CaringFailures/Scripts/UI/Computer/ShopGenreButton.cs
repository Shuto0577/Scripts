using System;
using TMPro;
using UnityEngine;
using UnityEngine.Assertions;
using UnityEngine.UI;

namespace CaringFailures
{
    /// <summary>ショップ画面左側のジャンル一覧に並ぶボタン1つ分。</summary>
    public class ShopGenreButton : MonoBehaviour
    {
        [SerializeField] private Button _button;
        [SerializeField] private TMP_Text _label;

        private void Awake()
        {
            Assert.IsNotNull(_button, "[ショップ] ジャンルボタンの Button が未設定。");
            Assert.IsNotNull(_label, "[ショップ] ジャンルボタンのラベルが未設定。");
        }

        public void Setup(string displayName, Action onClick)
        {
            _label.text = displayName;
            _button.onClick.RemoveAllListeners();
            _button.onClick.AddListener(() => onClick?.Invoke());
        }

        /// <summary>選択中のジャンルは押せなくして、選ばれていることを示す。</summary>
        public void SetSelected(bool selected) => _button.interactable = !selected;
    }
}
