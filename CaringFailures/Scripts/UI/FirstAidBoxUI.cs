using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace CaringFailures
{
    /// <summary>
    /// 救急箱の中身を、画面左に寄せたアイコン（と、その下に名前）の一覧で出す画面。一覧はスクロールできる。
    /// 選んだ物の名前と説明を一覧の下に出し、「取り出す」で手に取る（インベントリへ入る）。
    ///
    /// 取り出しても閉じない。続けて取り出せるようにし、画面の右側で手に取る演出も見えるようにするため。
    /// 閉じるのは「閉じる」ボタンと Esc（UI/Cancel）だけ。
    /// 選ぶのはクリックか WASD・矢印キーで、マウスを乗せただけでは選ばない（FirstAidItemCard を参照）。
    /// 開いている間はプレイヤー操作とポーズを止める。開閉はフェードと左からのすべり込みで行う。
    /// </summary>
    [RequireComponent(typeof(CanvasGroup))]
    public class FirstAidBoxUI : MonoBehaviour
    {
        [Header("一覧")]
        [SerializeField] private Transform _gridContent;
        [Tooltip("中身1つ分のカードの見本。非表示にしておき、複製して使う")]
        [SerializeField] private FirstAidItemCard _cardTemplate;
        [Tooltip("何も入っていないときに出す文")]
        [SerializeField] private GameObject _emptyLabel;

        [Header("詳細（一覧の下）")]
        [SerializeField] private CanvasGroup _detailGroup;
        [SerializeField] private TextMeshProUGUI _detailNameText;
        [SerializeField] private TextMeshProUGUI _detailDescriptionText;
        [SerializeField] private Button _takeOutButton;
        [Tooltip("取り出した結果（取り出した物・取り出せなかった理由）を出す欄。詳細を隠しても見えるよう、詳細の外に置く")]
        [SerializeField] private TextMeshProUGUI _messageText;

        [Header("その他")]
        [SerializeField] private Button _closeButton;
        [Tooltip("開閉のときにすべらせる窓")]
        [SerializeField] private RectTransform _window;
        [Tooltip("閉じるキー。UI/Cancel を割り当てる")]
        [SerializeField] private InputActionReference _cancelAction;
        [SerializeField] private float _fadeDuration = 0.25f;
        [Tooltip("開くときに左からすべり込ませる距離")]
        [SerializeField] private float _slideDistance = 80f;
        [Tooltip("選んだ物が変わったとき、名前と説明をその場でフェードさせる時間（秒）")]
        [SerializeField] private float _detailFadeDuration = 0.15f;

        [Header("文言")]
        [SerializeField] private string _inventoryFullMessage = "インベントリがいっぱいで取り出せない";
        [SerializeField] private string _handBusyMessage = "手に取り終えてから取り出す";
        [Tooltip("{0}=取り出した物の名前")]
        [SerializeField] private string _takenMessageFormat = "{0}を取り出した";

        private readonly List<FirstAidItemCard> _cards = new List<FirstAidItemCard>();
        private CanvasGroup _canvasGroup;
        private FirstAidBox _box;
        private PlayerInteraction _interactor;
        private ItemData _focusedItem;
        private Vector2 _windowOpenPosition;
        private Tween _openTween;
        private Tween _detailTween;

        public bool IsOpen { get; private set; }

        private void Awake()
        {
            _canvasGroup = GetComponent<CanvasGroup>();
            _cardTemplate.gameObject.SetActive(false);
            _closeButton.onClick.AddListener(Close);
            _takeOutButton.onClick.AddListener(TakeOutFocused);
            SetVisible(false);

            // 例外で止めると上の初期化まで巻き込むため、開閉のすべり込みだけを諦めて知らせる
            if (_window != null) _windowOpenPosition = _window.anchoredPosition;
            else Debug.LogError("[救急箱] 窓（_window）が未設定のため、開閉ですべり込ませない。", this);
        }

        private void OnEnable()
        {
            if (_cancelAction == null) return;
            _cancelAction.action.Enable();
            _cancelAction.action.performed += OnCancelPerformed;
        }

        private void OnDisable()
        {
            if (_cancelAction != null) _cancelAction.action.performed -= OnCancelPerformed;
            if (IsOpen) Close();
        }

        private void OnDestroy()
        {
            _openTween?.Kill();
            _detailTween?.Kill();
        }

        private void OnCancelPerformed(InputAction.CallbackContext context)
        {
            if (!IsOpen) return;
            UISounds.PlayBack(this);
            Close();
        }

        public void Open(FirstAidBox box, PlayerInteraction interactor)
        {
            if (IsOpen) return;

            IsOpen = true;
            _box = box;
            _interactor = interactor;

            _box.OpenBox(); // 開くアニメーション再生
            // ポーズと閉じるキー（Esc）が同じなので、開いている間はポーズを開かせない
            GamePause.AddBlocker(this);
            PlayerControlLock.Acquire(this);

            _messageText.text = string.Empty;
            BuildCards();
            ShowDetail(null);

            SetVisible(true);
            PlayOpenClose(true);

            // キー操作ですぐ選べるよう、最初のカードを選んでおく（選ばれると詳細も出る）
            Select(DefaultSelection(0));
        }

        public void Close()
        {
            if (!IsOpen) return;

            _box.CloseBox(); // 閉じるアニメーション再生
            IsOpen = false;
            _canvasGroup.interactable = false;
            _canvasGroup.blocksRaycasts = false;
            UINavigationHelper.Instance?.ClearSelection();
            UINavigationHelper.ResetAnims(this);
            PlayOpenClose(false);

            PlayerControlLock.Release(this);
            GamePause.RemoveBlocker(this);

            _box = null;
            _interactor = null;
            _focusedItem = null;
        }

        private void BuildCards()
        {
            foreach (var card in _cards) Destroy(card.gameObject);
            _cards.Clear();

            foreach (var item in _box.StoredItems)
            {
                var card = Instantiate(_cardTemplate, _gridContent);
                card.gameObject.SetActive(true);
                card.Setup(item, ShowDetail, ChooseItem);
                _cards.Add(card);
            }

            if (_emptyLabel != null) _emptyLabel.SetActive(_cards.Count == 0);
        }

        /// <summary>index 番目（はみ出したら最後）のカード。空なら「閉じる」。</summary>
        private Selectable DefaultSelection(int index)
        {
            if (_cards.Count == 0) return _closeButton;
            return _cards[Mathf.Clamp(index, 0, _cards.Count - 1)].Button;
        }

        private void Select(Selectable target)
            => UINavigationHelper.Instance?.ForceSelectAsync(target.gameObject, this.GetCancellationTokenOnDestroy()).Forget();

        /// <summary>選ばれている物の名前と説明を一覧の下に出す。null なら詳細を隠す。</summary>
        private void ShowDetail(ItemData item)
        {
            bool changed = item != _focusedItem;
            _focusedItem = item;
            foreach (var card in _cards) card.SetHighlighted(card.Item == item);

            bool hasItem = item != null;
            _detailGroup.alpha = hasItem ? 1f : 0f;
            _detailGroup.interactable = hasItem;
            _detailGroup.blocksRaycasts = hasItem;
            if (!hasItem || !changed) return;

            _detailNameText.text = item.ItemName;
            _detailDescriptionText.text = item.Description;
            FadeInDetailTexts();
        }

        /// <summary>選んだ物が変わったことが分かるよう、名前と説明をその場でフェードさせる（位置は動かさない）。</summary>
        private void FadeInDetailTexts()
        {
            _detailTween?.Kill();
            _detailNameText.alpha = 0f;
            _detailDescriptionText.alpha = 0f;
            _detailTween = DOTween.Sequence()
                .Join(_detailNameText.DOFade(1f, _detailFadeDuration))
                .Join(_detailDescriptionText.DOFade(1f, _detailFadeDuration))
                .SetUpdate(true)
                .SetLink(gameObject);
        }

        /// <summary>カードをクリック（決定）したら、その物を選んだまま「取り出す」へ移る。</summary>
        private void ChooseItem(ItemData item)
        {
            ShowDetail(item);
            Select(_takeOutButton);
        }

        private void TakeOutFocused()
        {
            if (!IsOpen || _focusedItem == null) return;

            var item = _focusedItem;
            var result = _box.TryTakeOut(item, _interactor);
            if (result != FirstAidBox.TakeOutResult.Taken)
            {
                ShowMessage(result == FirstAidBox.TakeOutResult.HandBusy ? _handBusyMessage : _inventoryFullMessage);
                return;
            }

            ShowMessage(string.Format(_takenMessageFormat, item.ItemName));

            // 取り出した物を一覧から外し、同じ位置にある次の物を選び直す。
            // 「取り出す」に選択を残すと、続けて押したときに見ていない物まで取り出してしまうため
            int index = _cards.FindIndex(card => card.Item == item);
            BuildCards();
            ShowDetail(null);
            Select(DefaultSelection(index));
        }

        /// <summary>押した結果を出す。同じ文でも押したことが分かるよう弾ませる。</summary>
        private void ShowMessage(string message)
        {
            _messageText.text = message;
            var rect = _messageText.rectTransform;
            rect.DOKill(true);
            rect.DOPunchScale(Vector3.one * 0.12f, 0.25f, 1, 0.5f).SetUpdate(true).SetLink(_messageText.gameObject);
        }

        private void PlayOpenClose(bool opening)
        {
            _openTween?.Kill();

            var hiddenPosition = _windowOpenPosition + Vector2.left * _slideDistance;
            if (opening) _canvasGroup.alpha = 0f;
            if (opening && _window != null) _window.anchoredPosition = hiddenPosition;

            var sequence = DOTween.Sequence()
                .Join(_canvasGroup.DOFade(opening ? 1f : 0f, _fadeDuration))
                .SetEase(opening ? Ease.OutCubic : Ease.InCubic)
                .SetUpdate(true)
                .SetLink(gameObject);
            if (_window != null) sequence.Join(_window.DOAnchorPos(opening ? _windowOpenPosition : hiddenPosition, _fadeDuration));
            _openTween = sequence;
        }

        private void SetVisible(bool visible)
        {
            _canvasGroup.alpha = visible ? 1f : 0f;
            _canvasGroup.interactable = visible;
            _canvasGroup.blocksRaycasts = visible;
        }
    }
}
