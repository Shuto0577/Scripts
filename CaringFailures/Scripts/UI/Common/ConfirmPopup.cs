using System.Threading;
using Cysharp.Threading.Tasks;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace CaringFailures
{
    /// <summary>
    /// 2択の確認ポップアップ。タイトル（終了・続きから／はじめから）とポーズ（タイトルへ・終了）で共用する。
    /// 呼び出し側は ShowAsync の結果を待つだけでよい。
    ///
    /// 誤操作で取り返しのつかない操作をしないよう、開いた直後は2つ目（いいえ側）を選んでおく。
    /// 開くときは少し縮んだ状態からフェードしながら等倍へ戻し、閉じるときはその逆にする（唐突に出入りさせない）。
    /// </summary>
    [RequireComponent(typeof(CanvasGroup))]
    public class ConfirmPopup : MonoBehaviour
    {
        public enum Result
        {
            /// <summary>1つ目のボタン（はい・続きから など）。</summary>
            First,

            /// <summary>2つ目のボタン（いいえ・はじめから など）。</summary>
            Second,

            /// <summary>キャンセルキー（Esc）で閉じた。</summary>
            Cancelled,
        }

        public static ConfirmPopup Instance { get; private set; }

        [SerializeField] private TextMeshProUGUI _messageText;
        [SerializeField] private Button _yesButton;
        [SerializeField] private Button _noButton;

        [Tooltip("閉じる（キャンセル扱い）キー。UI/Cancel を割り当てる")]
        [SerializeField] private InputActionReference _cancelAction;

        [Tooltip("窓（Window）。開閉のときに大きさを変える。空なら大きさは変えない")]
        [SerializeField] private RectTransform _window;
        [SerializeField] private float _fadeDuration = 0.25f;
        [Tooltip("開き始め・閉じ終わりの窓の大きさ（等倍に対する割合）")]
        [SerializeField] private float _closedScale = 0.9f;

        [SerializeField] private string _defaultYesLabel = "はい";
        [SerializeField] private string _defaultNoLabel = "いいえ";

        private CanvasGroup _canvasGroup;
        private TextMeshProUGUI _yesLabel;
        private TextMeshProUGUI _noLabel;
        private UniTaskCompletionSource<Result> _answer;

        /// <summary>
        /// 開いている間（閉じる演出の途中も含む）。
        /// ポップアップを閉じたキー入力で、後ろのメニューまで閉じてしまわないよう、呼び出し側はこれを見て入力を無視する。
        /// </summary>
        public bool IsOpen { get; private set; }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            _canvasGroup = GetComponent<CanvasGroup>();
            _yesLabel = _yesButton.GetComponentInChildren<TextMeshProUGUI>();
            _noLabel = _noButton.GetComponentInChildren<TextMeshProUGUI>();
            SetVisible(false);

            _yesButton.onClick.AddListener(() => _answer?.TrySetResult(Result.First));
            _noButton.onClick.AddListener(() => _answer?.TrySetResult(Result.Second));
        }

        private void OnEnable()
        {
            if (_cancelAction == null) return;
            _cancelAction.action.Enable();
            _cancelAction.action.performed += OnCancelPerformed;
        }

        private void OnDisable()
        {
            if (_cancelAction == null) return;
            _cancelAction.action.performed -= OnCancelPerformed;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void OnCancelPerformed(InputAction.CallbackContext context)
        {
            if (_answer == null) return;
            UISounds.PlayBack(this);
            _answer.TrySetResult(Result.Cancelled);
        }

        /// <summary>「はい／いいえ」で確認し、「はい」なら true を返す（キャンセルは「いいえ」扱い）。</summary>
        public async UniTask<bool> ShowAsync(string message, CancellationToken token)
            => await ShowChoiceAsync(message, _defaultYesLabel, _defaultNoLabel, token) == Result.First;

        /// <summary>ボタンの文言を指定して2択を出し、選ばれた方（またはキャンセル）を返す。</summary>
        public async UniTask<Result> ShowChoiceAsync(string message, string firstLabel, string secondLabel, CancellationToken token)
        {
            IsOpen = true;
            _messageText.text = message;
            if (_yesLabel != null) _yesLabel.text = firstLabel;
            if (_noLabel != null) _noLabel.text = secondLabel;
            _answer = new UniTaskCompletionSource<Result>();

            SetVisible(true);
            _canvasGroup.interactable = false;
            await PlayAsync(true, token);
            _canvasGroup.interactable = true;

            if (UINavigationHelper.Instance != null)
                await UINavigationHelper.Instance.ForceSelectAsync(_noButton.gameObject, token);

            var result = await _answer.Task.AttachExternalCancellation(token);
            _answer = null;

            _canvasGroup.interactable = false;
            UINavigationHelper.ResetAnims(this);
            await PlayAsync(false, token);

            SetVisible(false);
            IsOpen = false;
            return result;
        }

        private UniTask PlayAsync(bool opening, CancellationToken token)
        {
            _canvasGroup.alpha = opening ? 0f : 1f;
            var sequence = DOTween.Sequence()
                .Join(_canvasGroup.DOFade(opening ? 1f : 0f, _fadeDuration))
                .SetEase(opening ? Ease.OutCubic : Ease.InCubic)
                .SetUpdate(true)
                .SetLink(gameObject);

            if (_window != null)
            {
                _window.localScale = Vector3.one * (opening ? _closedScale : 1f);
                sequence.Join(_window.DOScale(opening ? 1f : _closedScale, _fadeDuration));
            }
            return sequence.ToUniTask(cancellationToken: token);
        }

        private void SetVisible(bool visible)
        {
            _canvasGroup.alpha = visible ? 1f : 0f;
            _canvasGroup.interactable = visible;
            _canvasGroup.blocksRaycasts = visible;
        }
    }
}
