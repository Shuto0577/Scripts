using UnityEngine;
using TMPro;
using System.Text;
using System.Linq;
using System;

namespace CaringFailures
{
    public class DebugHUDUI : MonoBehaviour

    {
        [Header("Target References")]
        [SerializeField] private CaringTargetParameters _targetParameters;
        [SerializeField] private CaringTargetStatus _statusController;
        [SerializeField] private CaringTargetPersonality _personality;

        [Header("UI Elements")]
        [SerializeField] private GameObject _panel;
        [SerializeField] private TMP_Text _parametersText;
        [SerializeField] private TMP_Text _statusesText;
        [SerializeField] private TMP_Text _personalityText;

        private void Start()
        {
            if (_panel != null) _panel.SetActive(false);
            if (_targetParameters != null) _targetParameters.OnParameterChanged += UpdateParametersUI;
            if (_statusController != null) _statusController.OnStatusChanged += UpdateStatusesUI;
            RefreshAll();
        }

        private void OnDestroy()
        {
            if (_targetParameters != null) _targetParameters.OnParameterChanged -= UpdateParametersUI;
            if (_statusController != null) _statusController.OnStatusChanged -= UpdateStatusesUI;
        }

        public void SetVisible(bool isVisible)
        {
            if (_panel != null)
            {
                _panel.SetActive(isVisible);
                if (isVisible) RefreshAll();
            }
        }

        /// <summary>
        /// ドンナキーモチ（アイテム案.md：「化け物をインタラクトで各種パラメータを表示できる」）から
        /// 呼び出される想定の表示切り替え。デバッグ用に常時表示するのではなく、
        /// アイテムを使った時だけ可視化するための入口。
        /// </summary>
        public void Toggle()
        {
            bool isCurrentlyVisible = _panel != null && _panel.activeSelf;
            SetVisible(!isCurrentlyVisible);
        }

        private void UpdateParametersUI(ParameterType type, float value)
        {
            if (_panel == null || !_panel.activeInHierarchy) return;
            RefreshParameters();
        }

        private void UpdateStatusesUI(StatusType type, bool isAdded)
        {
            if (_panel == null || !_panel.activeInHierarchy) return;
            RefreshStatuses();
        }

        private void RefreshAll()
        {
            RefreshParameters();
            RefreshStatuses();
            RefreshPersonality();
        }

        private void RefreshParameters()
        {
            if (_targetParameters == null || _parametersText == null) return;
            var sb = new StringBuilder();
            sb.AppendLine("=== Parameters ===");
            foreach (ParameterType pt in Enum.GetValues(typeof(ParameterType)))
            {
                float val = _targetParameters.GetParameter(pt);
                sb.AppendLine($"{pt}: {val:F1} / {CaringTargetParameters.MaxValue:F1}");
            }
            _parametersText.text = sb.ToString();
        }

        private void RefreshStatuses()
        {
            if (_statusController == null || _statusesText == null) return;
            var sb = new StringBuilder();
            sb.AppendLine("=== Statuses ===");
            var statuses = _statusController.ActiveStatuses.ToList();
            if (statuses.Count == 0)
            {
                sb.AppendLine("None");
            }
            else
            {
                foreach (var st in statuses)
                {
                    sb.AppendLine($"- {st}");
                }
            }
            _statusesText.text = sb.ToString();
        }

        private void RefreshPersonality()
        {
            if (_personality == null || _personalityText == null) return;
            var sb = new StringBuilder();
            sb.AppendLine("=== Personality ===");
            var personalities = _personality.Personalities.ToList();
            if (personalities.Count == 0)
            {
                sb.AppendLine("None");
            }
            else
            {
                foreach (var p in personalities)
                {
                    sb.AppendLine($"- {p}");
                }
            }
            _personalityText.text = sb.ToString();
        }
    }
}
