using System;
using System.Text;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CaringFailures
{
    /// <summary>
    /// 選んだシフトの内容を表示するパネル。
    /// 仕様書どおり「必ず与えられるステータス」と「初期付与パラメータの傾向」の2つを出す。
    /// </summary>
    public class ShiftDetailPanel : MonoBehaviour
    {
        [Tooltip("シフトを選んでいないときに出す案内")]
        [SerializeField] private GameObject _placeholder;

        [Tooltip("シフト内容の表示部分")]
        [SerializeField] private GameObject _content;

        [SerializeField] private TMP_Text _shiftNameText;
        [SerializeField] private TMP_Text _timeOfDayText;
        [SerializeField] private TMP_Text _guaranteedStatusText;
        [SerializeField] private TMP_Text _tendencyText;

        [SerializeField] private Button _applyButton;

        [Tooltip("申請した後、申請ボタンに出す文言")]
        [SerializeField] private string _appliedLabel = "申請済み";

        public Button ApplyButton => _applyButton;

        private readonly StringBuilder _builder = new StringBuilder();
        private TMP_Text _applyLabel;
        private string _applyDefaultLabel;

        private void Awake()
        {
            _applyLabel = _applyButton.GetComponentInChildren<TMP_Text>();
            _applyDefaultLabel = _applyLabel != null ? _applyLabel.text : string.Empty;
            Clear();
        }

        /// <summary>
        /// 申請した瞬間の反応。ボタンを弾ませて「申請済み」に変え、押せなくする。
        /// 押しても見た目が変わらないと、申請できたのか分からないため。
        /// </summary>
        public void PlayAppliedFeedback()
        {
            _applyButton.interactable = false;
            if (_applyLabel != null) _applyLabel.text = _appliedLabel;

            var rect = _applyButton.transform;
            rect.DOKill(true);
            rect.DOPunchScale(Vector3.one * 0.15f, 0.4f, 6, 0.6f).SetUpdate(true).SetLink(_applyButton.gameObject);
        }

        /// <summary>シフト内容を表示する。申請済みの場合は申請ボタンを押せなくする。</summary>
        public void Show(ShiftOffer offer, bool canApply, Action onApply)
        {
            if (offer == null)
            {
                Clear();
                return;
            }

            _placeholder.SetActive(false);
            _content.SetActive(true);

            _shiftNameText.text = offer.ShiftName;
            _timeOfDayText.text = $"時間帯：{GameTermLabels.Of(offer.ShiftTimeOfDay)}";
            _guaranteedStatusText.text = $"必ず付与されるステータス：{GameTermLabels.Of(offer.GuaranteedStatus)}";
            _tendencyText.text = BuildTendencyText(offer);

            _applyButton.gameObject.SetActive(true);
            _applyButton.interactable = canApply;
            if (_applyLabel != null) _applyLabel.text = canApply ? _applyDefaultLabel : _appliedLabel;
            _applyButton.onClick.RemoveAllListeners();
            _applyButton.onClick.AddListener(() => onApply?.Invoke());
        }

        public void Clear()
        {
            _placeholder.SetActive(true);
            _content.SetActive(false);
            _applyButton.gameObject.SetActive(false);
        }

        private string BuildTendencyText(ShiftOffer offer)
        {
            _builder.Clear();
            _builder.Append("初期パラメータの傾向：");

            if (offer.Tendencies.Count == 0)
            {
                _builder.Append("なし");
                return _builder.ToString();
            }

            for (int i = 0; i < offer.Tendencies.Count; i++)
            {
                var tendency = offer.Tendencies[i];
                if (i > 0) _builder.Append(" / ");
                _builder.Append(GameTermLabels.Of(tendency.Parameter));
                _builder.Append(' ');
                _builder.Append(GameTermLabels.Of(tendency.Level));
            }
            return _builder.ToString();
        }
    }
}
