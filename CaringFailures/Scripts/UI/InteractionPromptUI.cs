using System;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.Assertions;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace CaringFailures
{
    /// <summary>
    /// 画面中央の照準と、視線先の対象に対して「今押せば実際にできる操作」のキーと行動名を出す。
    /// インタラクト（設置物の操作）・使用（手の物を使う）・回収の3種類を、できるものだけ並べる。
    /// 何か操作できる対象を捉えている間は、照準を大きく・色付きにして狙えていることを知らせる。
    /// プレイヤーの操作が止まっている間（画面を開いている・ポーズ・演出中）は全部隠す。
    /// </summary>
    public class InteractionPromptUI : MonoBehaviour
    {
        /// <summary>操作案内の1行（キーの札と行動名）。</summary>
        [Serializable]
        private class PromptRow
        {
            public CanvasGroup Group;
            public TextMeshProUGUI KeyText;
            public TextMeshProUGUI ActionText;
        }

        [Header("参照")]
        [SerializeField] private PlayerInteraction _interaction;
        [SerializeField] private PlayerInputReceiver _inputReceiver;
        [SerializeField] private PlayerInput _playerInput;

        [Header("表示先")]
        [Tooltip("照準も案内もまとめて出し入れする入れ物")]
        [SerializeField] private CanvasGroup _rootGroup;
        [SerializeField] private Image _crosshair;
        [SerializeField] private PromptRow _interactRow;
        [SerializeField] private PromptRow _useRow;
        [SerializeField] private PromptRow _pickUpRow;

        [Header("照準")]
        [SerializeField] private Color _crosshairIdleColor = new Color(1f, 1f, 1f, 0.55f);
        [SerializeField] private Color _crosshairTargetColor = new Color(1f, 0.84f, 0.42f, 1f);
        [Tooltip("操作できる対象を捉えたときの照準の大きさ（倍）")]
        [SerializeField] private float _crosshairTargetScale = 1.8f;

        [Header("動き")]
        [SerializeField] private float _fadeDuration = 0.12f;

        private const string InteractActionName = "Interact";
        private const string UseActionName = "Use";
        private const string PickUpActionName = "PickUp";

        private InputAction _interactAction;
        private InputAction _useAction;
        private InputAction _pickUpAction;
        private string _shownControlScheme;
        private bool _isShown = true;
        private bool _isCrosshairOnTarget;

        private void Awake()
        {
            Assert.IsNotNull(_interaction, "[InteractionPromptUI] PlayerInteraction が未設定");
            Assert.IsNotNull(_inputReceiver, "[InteractionPromptUI] PlayerInputReceiver が未設定");
            Assert.IsNotNull(_playerInput, "[InteractionPromptUI] PlayerInput が未設定");

            HideRow(_interactRow);
            HideRow(_useRow);
            HideRow(_pickUpRow);
        }

        /// <summary>PlayerInput が自身の Awake で入力アクションを用意し終えてから取りに行くため、Start で取得する。</summary>
        private void Start()
        {
            _interactAction = _playerInput.actions.FindAction(InteractActionName);
            _useAction = _playerInput.actions.FindAction(UseActionName);
            _pickUpAction = _playerInput.actions.FindAction(PickUpActionName);
            if (_interactAction == null || _useAction == null || _pickUpAction == null)
            {
                Debug.LogError($"[InteractionPromptUI] 入力アクション（{InteractActionName}/{UseActionName}/{PickUpActionName}）が" +
                               "見つからないため、キーの名前を出せない。", this);
            }
        }

        private void Update()
        {
            // 操作できない間（PC・救急箱・ポーズ・ゲームオーバー・ジャンプスケア・資料を見ている間）は照準ごと隠す
            SetShown(_playerInput.inputIsActive && _inputReceiver.AcceptsActions);
            if (!_isShown) return;

            RefreshKeyLabelsIfSchemeChanged();

            bool anyRow = false;
            anyRow |= UpdateRow(_interactRow, _interaction.CanInteractNow, _interaction.CurrentInteractPrompt);
            anyRow |= UpdateRow(_useRow, _interaction.CanUseNow, _interaction.CurrentUsePrompt);
            anyRow |= UpdateRow(_pickUpRow, _interaction.HasPickUpTarget, _interaction.CurrentPickUpPrompt);
            SetCrosshairOnTarget(anyRow);
        }

        /// <summary>キーボードとゲームパッドを持ち替えたら、キーの札をその操作方法の割り当てに変える。</summary>
        private void RefreshKeyLabelsIfSchemeChanged()
        {
            string scheme = _playerInput.currentControlScheme;
            if (scheme == _shownControlScheme) return;

            _shownControlScheme = scheme;
            _interactRow.KeyText.text = InputKeyLabels.Of(_interactAction, scheme);
            _useRow.KeyText.text = InputKeyLabels.Of(_useAction, scheme);
            _pickUpRow.KeyText.text = InputKeyLabels.Of(_pickUpAction, scheme);
        }

        /// <returns>この行を表示したか</returns>
        private bool UpdateRow(PromptRow row, bool canAct, string prompt)
        {
            bool show = canAct && !string.IsNullOrEmpty(prompt);
            if (!show)
            {
                if (row.Group.gameObject.activeSelf) HideRow(row);
                return false;
            }

            if (row.ActionText.text != prompt) row.ActionText.text = prompt;
            if (!row.Group.gameObject.activeSelf)
            {
                // 行の出入りで他の行が詰められるよう、隠すときは非アクティブにしてレイアウトから外す
                row.Group.gameObject.SetActive(true);
                row.Group.alpha = 0f;
                row.Group.DOFade(1f, _fadeDuration).SetUpdate(true).SetLink(row.Group.gameObject);
            }
            return true;
        }

        private static void HideRow(PromptRow row)
        {
            row.Group.DOKill();
            row.Group.gameObject.SetActive(false);
        }

        private void SetShown(bool shown)
        {
            if (shown == _isShown) return;
            _isShown = shown;

            _rootGroup.DOKill();
            _rootGroup.DOFade(shown ? 1f : 0f, _fadeDuration).SetUpdate(true).SetLink(gameObject);
        }

        private void SetCrosshairOnTarget(bool onTarget)
        {
            if (onTarget == _isCrosshairOnTarget) return;
            _isCrosshairOnTarget = onTarget;

            var crosshairRect = _crosshair.rectTransform;
            crosshairRect.DOKill();
            _crosshair.DOKill();
            crosshairRect.DOScale(onTarget ? _crosshairTargetScale : 1f, _fadeDuration)
                .SetEase(onTarget ? Ease.OutBack : Ease.OutQuad).SetUpdate(true).SetLink(_crosshair.gameObject);
            _crosshair.DOColor(onTarget ? _crosshairTargetColor : _crosshairIdleColor, _fadeDuration)
                .SetUpdate(true).SetLink(_crosshair.gameObject);
        }
    }
}
