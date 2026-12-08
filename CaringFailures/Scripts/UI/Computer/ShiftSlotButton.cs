using System;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.Assertions;
using UnityEngine.UI;

namespace CaringFailures
{
    /// <summary>
    /// シフト画面のカレンダーに並ぶ枠1つ分。
    /// 空いていない枠は押せず、募集が無いことだけを示す。
    /// </summary>
    public class ShiftSlotButton : MonoBehaviour
    {
        public enum SlotState
        {
            Closed,   // 募集なし
            Open,     // 募集中
            Selected, // 選択中（詳細を表示している）
            Applied,  // 申請済み
        }

        [SerializeField] private Button _button;
        [SerializeField] private Image _background;
        [SerializeField] private TMP_Text _dayLabel;
        [SerializeField] private TMP_Text _stateLabel;

        [Header("状態ごとの色")]
        [SerializeField] private Color _closedColor = new Color(0.20f, 0.22f, 0.26f);
        [SerializeField] private Color _openColor = new Color(0.16f, 0.38f, 0.52f);
        [SerializeField] private Color _selectedColor = new Color(0.22f, 0.60f, 0.80f);
        [SerializeField] private Color _appliedColor = new Color(0.30f, 0.55f, 0.28f);

        public Button Button => _button;

        private void Awake()
        {
            Assert.IsNotNull(_button, "[シフト] 枠の Button が未設定。");
            Assert.IsNotNull(_background, "[シフト] 枠の背景 Image が未設定。");
        }

        public void Setup(int slotIndex, bool isOpen, Action<int> onClick)
        {
            _dayLabel.text = (slotIndex + 1).ToString();

            _button.onClick.RemoveAllListeners();
            _button.onClick.AddListener(() => onClick?.Invoke(slotIndex));

            SetState(isOpen ? SlotState.Open : SlotState.Closed);
        }

        /// <summary>
        /// 申請した瞬間の反応。枠を弾ませ、明るく光らせてから申請済みの色へ落ち着かせる。
        /// 色が変わるだけでは、押して決まったことに気付きにくいため。
        /// </summary>
        public void PlayAppliedFeedback()
        {
            transform.DOKill(true);
            transform.DOPunchScale(Vector3.one * 0.18f, 0.4f, 6, 0.6f).SetUpdate(true).SetLink(gameObject);

            _background.DOKill();
            _background.color = Color.white;
            _background.DOColor(_appliedColor, 0.5f).SetUpdate(true).SetLink(gameObject);
        }

        public void SetState(SlotState state)
        {
            _button.interactable = state != SlotState.Closed;

            _background.color = state switch
            {
                SlotState.Open => _openColor,
                SlotState.Selected => _selectedColor,
                SlotState.Applied => _appliedColor,
                _ => _closedColor,
            };

            _stateLabel.text = state switch
            {
                SlotState.Open => "募集中",
                SlotState.Selected => "募集中",
                SlotState.Applied => "申請済み",
                _ => "―",
            };
        }
    }
}
