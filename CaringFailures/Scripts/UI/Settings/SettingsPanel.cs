using System.Threading;
using Cysharp.Threading.Tasks;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace CaringFailures
{
    /// <summary>
    /// 設定画面。共通オーバーレイに1つだけ置き、タイトルとポーズの両方から開く。
    /// 呼び出し側は ShowAsync が終わる（閉じられる）のを待つだけでよい。
    ///
    /// 左（3割）に設定のグループ（音量・カメラ感度・グラフィック・キーコンフィグ・言語）、右（7割）に選んだグループの詳細を出す。
    /// ・グループを選んでいる間、詳細は薄く出すだけで触れない（中身を見比べられるようにするため）
    /// ・決定すると詳細を少し濃くして、その項目を選べるようにする。Esc で左のグループへ戻る
    /// ・未実装のグループは詳細に「未実装」と出し、決定しても中へは入らない
    ///
    /// 値は変えた瞬間に反映される（確定ボタンは無い）。ファイルへの書き出しは閉じたときに各スライダーが行う。
    /// そのため中身（_content）は閉じている間は非アクティブにし、開閉で各スライダーの OnEnable / OnDisable が呼ばれるようにする。
    /// 出入りは確認ポップアップと同じく、少し縮んだ状態からのフェードにする。
    /// </summary>
    [RequireComponent(typeof(CanvasGroup))]
    public class SettingsPanel : MonoBehaviour
    {
        public static SettingsPanel Instance { get; private set; }

        [Tooltip("開いている間だけアクティブにする中身（暗幕と窓）")]
        [SerializeField] private GameObject _content;
        [Tooltip("開閉のときに大きさを変える窓")]
        [SerializeField] private RectTransform _window;
        [SerializeField] private Button _backButton;

        [Header("グループと詳細")]
        [Tooltip("左に並ぶグループ。上から順に。開いたときは先頭を選ぶ")]
        [SerializeField] private SettingsGroup[] _groups = new SettingsGroup[0];
        [Tooltip("右側の詳細パネルの背景。薄く出す・濃くするで不透明度を変える")]
        [SerializeField] private Image _detailBackground;
        [Tooltip("下に出す操作の案内")]
        [SerializeField] private TextMeshProUGUI _hintText;

        [Tooltip("グループを選んでいる間（詳細を見ているだけ）の詳細の濃さ")]
        [Range(0f, 1f)]
        [SerializeField] private float _previewAlpha = 0.45f;
        [Tooltip("グループを選んでいる間の、詳細パネル背景の不透明度")]
        [Range(0f, 1f)]
        [SerializeField] private float _previewBackgroundAlpha = 0.35f;
        [Tooltip("決定して詳細を操作している間の、詳細パネル背景の不透明度")]
        [Range(0f, 1f)]
        [SerializeField] private float _editingBackgroundAlpha = 0.9f;
        [Tooltip("薄い ↔ 濃い の切り替えにかける時間（秒）")]
        [SerializeField] private float _modeFadeDuration = 0.15f;

        [SerializeField] private string _groupHint = "上下でグループを選び、決定で詳細を設定（Esc で閉じる）";
        [SerializeField] private string _editingHint = "上下で項目を選び、左右で調整（Esc でグループへ戻る）";

        [Tooltip("閉じるキー。UI/Cancel を割り当てる")]
        [SerializeField] private InputActionReference _cancelAction;

        [SerializeField] private float _fadeDuration = 0.25f;
        [Tooltip("開き始め・閉じ終わりの窓の大きさ（等倍に対する割合）")]
        [SerializeField] private float _closedScale = 0.9f;

        private CanvasGroup _canvasGroup;
        private UniTaskCompletionSource _closeRequest;
        private SettingsGroup _currentGroup;
        private bool _isEditing;
        private Sequence _modeTween;

        /// <summary>
        /// 開いている間（閉じる演出の途中も含む）。
        /// 閉じたキー入力で後ろのメニューまで閉じてしまわないよう、呼び出し側はこれを見て入力を無視する。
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
            SetVisible(false);

            _backButton.onClick.AddListener(RequestClose);
            foreach (var group in _groups)
            {
                group.Selected += OnGroupSelected;
                group.Submitted += OnGroupSubmitted;
            }

            if (_groups.Length == 0)
                Debug.LogError("[設定画面] グループが1つも登録されていない。インスペクタでグループを割り当てること。", this);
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
            _modeTween?.Kill();
            if (Instance == this) Instance = null;
        }

        /// <summary>
        /// 詳細を操作している間に、選択が詳細の外（マウスを乗せたグループ・戻るボタン）へ移ったら、詳細を薄い表示へ戻す。
        /// 選択の移動はキー・マウスのどちらからも起きるため、ここでまとめて見る。
        /// </summary>
        private void Update()
        {
            if (!_isEditing || _currentGroup == null || EventSystem.current == null) return;

            var selected = EventSystem.current.currentSelectedGameObject;
            if (selected != null && !selected.transform.IsChildOf(_currentGroup.Page.transform)) SetEditing(false);
        }

        private void OnCancelPerformed(InputAction.CallbackContext context)
        {
            // キーの入力待ちを Esc で取り消したとき、同じ Esc で設定画面まで閉じたり戻ったりしないようにする
            if (_closeRequest == null || KeyRebinder.IsActive) return;
            UISounds.PlayBack(this);

            if (_isEditing)
            {
                // 詳細を操作していたら閉じずに、そのグループへ戻る
                SetEditing(false);
                Select(_currentGroup.Button);
                return;
            }
            RequestClose();
        }

        private void RequestClose() => _closeRequest?.TrySetResult();

        private void OnGroupSelected(SettingsGroup group) => ShowGroup(group, editing: false);

        private void OnGroupSubmitted(SettingsGroup group)
        {
            if (!group.IsImplemented)
            {
                ShowGroup(group, editing: false);
                group.PlayNotImplementedFeedback();
                return;
            }

            ShowGroup(group, editing: true);
            Select(group.FirstItem);
        }

        /// <summary>group の詳細を右に出す。editing なら濃くして操作できるようにし、そうでなければ薄く出すだけにする。</summary>
        private void ShowGroup(SettingsGroup group, bool editing)
        {
            if (_currentGroup != group)
            {
                if (_currentGroup != null) _currentGroup.SetCurrent(false);
                _currentGroup = group;
                _currentGroup.SetCurrent(true);
                // 切り替わった直後に前の濃さが残らないよう、新しい詳細は薄い状態から始める
                _currentGroup.Page.alpha = _previewAlpha;
            }
            SetEditing(editing);
        }

        private void SetEditing(bool editing)
        {
            _isEditing = editing;
            if (_hintText != null) _hintText.text = editing ? _editingHint : _groupHint;
            if (_currentGroup == null) return;

            _currentGroup.SetEditing(editing);
            var page = _currentGroup.Page;
            page.interactable = editing;
            page.blocksRaycasts = editing;

            _modeTween?.Kill();
            _modeTween = DOTween.Sequence()
                .Join(page.DOFade(editing ? 1f : _previewAlpha, _modeFadeDuration))
                .SetUpdate(true)
                .SetLink(gameObject);
            if (_detailBackground != null)
                _modeTween.Join(_detailBackground.DOFade(editing ? _editingBackgroundAlpha : _previewBackgroundAlpha, _modeFadeDuration));
        }

        private void Select(Selectable target)
        {
            if (target == null || UINavigationHelper.Instance == null) return;
            UINavigationHelper.Instance.ForceSelectAsync(target.gameObject, this.GetCancellationTokenOnDestroy()).Forget();
        }

        /// <summary>設定画面を開き、閉じられるまで待つ。ポーズ中（timeScale=0）でも動く。</summary>
        public async UniTask ShowAsync(CancellationToken token)
        {
            if (IsOpen) return;
            IsOpen = true;

            SetVisible(true);
            foreach (var group in _groups) group.SetCurrent(false);
            _currentGroup = null;
            if (_groups.Length > 0) ShowGroup(_groups[0], editing: false);

            _canvasGroup.interactable = false;
            await PlayAsync(true, token);
            _canvasGroup.interactable = true;

            _closeRequest = new UniTaskCompletionSource();
            var first = _groups.Length > 0 ? (Selectable)_groups[0].Button : _backButton;
            if (UINavigationHelper.Instance != null)
                await UINavigationHelper.Instance.ForceSelectAsync(first.gameObject, token);

            await _closeRequest.Task.AttachExternalCancellation(token);
            _closeRequest = null;

            _canvasGroup.interactable = false;
            UINavigationHelper.Instance?.ClearSelection();
            UINavigationHelper.ResetAnims(this);
            await PlayAsync(false, token);

            _isEditing = false;
            SetVisible(false);
            IsOpen = false;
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
            _content.SetActive(visible);
            _canvasGroup.alpha = visible ? 1f : 0f;
            _canvasGroup.interactable = visible;
            _canvasGroup.blocksRaycasts = visible;
        }
    }
}
