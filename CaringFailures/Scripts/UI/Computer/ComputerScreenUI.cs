using Cysharp.Threading.Tasks;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.Assertions;
using UnityEngine.UI;

namespace CaringFailures
{
    /// <summary>
    /// PC画面のタブ管理。ショップ・カート・次のシフトの3画面を切り替える。
    ///
    /// 各画面の中身はそれぞれの専用クラスが持ち、ここは「どれを出すか」と
    /// 全画面共通の表示（所持金）だけを扱う。
    /// </summary>
    public class ComputerScreenUI : MonoBehaviour
    {
        public enum Page
        {
            Shop,
            Cart,
            Shift,
        }

        [Header("画面")]
        [SerializeField] private ShopScreenUI _shopScreen;
        [SerializeField] private CartScreenUI _cartScreen;
        [SerializeField] private ShiftScreenUI _shiftScreen;

        [Header("タブ")]
        [Tooltip("ショップタブ。表示中のタブは押せない状態にして選択中を示す")]
        [SerializeField] private Button _shopTabButton;
        [SerializeField] private Button _shiftTabButton;

        [Tooltip("PCの操作を終えるボタン")]
        [SerializeField] private Button _closeButton;

        [Header("共通表示")]
        [SerializeField] private TMP_Text _moneyText;

        [Header("表示切り替え")]
        [Tooltip("画面全体のフェードに使う。未設定ならフェードなしで切り替える")]
        [SerializeField] private CanvasGroup _canvasGroup;
        [SerializeField] private float _fadeDuration = 0.15f;
        [Tooltip("ショップ・カート・シフトを切り替えたときに、出てきた画面をフェードさせる時間（秒）")]
        [SerializeField] private float _pageFadeDuration = 0.2f;

        [Tooltip("PC本体。閉じるボタンから操作を終える")]
        [SerializeField] private ComputerTerminal _terminal;

        private Tween _fadeTween;

        private void Awake()
        {
            Assert.IsNotNull(_shopScreen, "[PC] ショップ画面が未設定。");
            Assert.IsNotNull(_cartScreen, "[PC] カート画面が未設定。");
            Assert.IsNotNull(_shiftScreen, "[PC] シフト画面が未設定。");
            Assert.IsNotNull(_terminal, "[PC] ComputerTerminal が未設定。");

            _shopTabButton.onClick.AddListener(ShowShop);
            _shiftTabButton.onClick.AddListener(ShowShift);
            _closeButton.onClick.AddListener(() => _terminal.Close());
        }

        private void OnDestroy()
        {
            _fadeTween?.Kill();
            if (Shop.Instance != null) Shop.Instance.OnMoneyChanged -= UpdateMoneyText;
        }

        /// <summary>PCを操作している間だけ画面を表示する。</summary>
        public void SetVisible(bool visible)
        {
            _fadeTween?.Kill();

            if (!visible)
            {
                if (Shop.Instance != null) Shop.Instance.OnMoneyChanged -= UpdateMoneyText;
                // 閉じた後も選択が残ると、歩くための WASD がこの画面のカーソル移動にも使われてしまう
                UINavigationHelper.Instance?.ClearSelection();
                UINavigationHelper.ResetAnims(this);
                gameObject.SetActive(false);
                return;
            }

            gameObject.SetActive(true);

            if (Shop.Instance != null)
            {
                Shop.Instance.OnMoneyChanged -= UpdateMoneyText;
                Shop.Instance.OnMoneyChanged += UpdateMoneyText;
                UpdateMoneyText(Shop.Instance.CurrentMoney);
            }

            ShowShop();

            if (_canvasGroup != null)
            {
                _canvasGroup.alpha = 0f;
                _fadeTween = _canvasGroup.DOFade(1f, _fadeDuration).SetUpdate(true);
            }
        }

        public void ShowShop() => Show(Page.Shop);
        public void ShowCart() => Show(Page.Cart);
        public void ShowShift() => Show(Page.Shift);

        private void Show(Page page)
        {
            _shopScreen.SetVisible(page == Page.Shop);
            _cartScreen.SetVisible(page == Page.Cart);
            _shiftScreen.SetVisible(page == Page.Shift);

            // 画面が一瞬で切り替わると何が起きたか追いにくいので、出てきた画面だけ短くフェードさせる
            Component shown = page switch
            {
                Page.Shop => _shopScreen,
                Page.Cart => _cartScreen,
                _ => _shiftScreen,
            };
            FadeInPage(shown);

            // 表示中のタブは押せなくして選択中であることを示す。
            // カート画面はショップタブの中の画面なので、ショップタブを選択中として扱う。
            _shopTabButton.interactable = page == Page.Shift;
            _shiftTabButton.interactable = page != Page.Shift;

            SelectDefault(page);
        }

        /// <summary>
        /// 出てきた画面の起点を選ぶ。何も選ばれていないと WASD・矢印キーで操作できず、マウスでしか触れないため。
        /// </summary>
        private void SelectDefault(Page page)
        {
            Selectable target = page switch
            {
                Page.Shop => _shopScreen.DefaultSelection,
                Page.Cart => _cartScreen.DefaultSelection,
                _ => _shiftScreen.DefaultSelection,
            };
            if (target == null) target = _closeButton;

            UINavigationHelper.Instance?.ForceSelectAsync(target.gameObject, this.GetCancellationTokenOnDestroy()).Forget();
        }

        private void FadeInPage(Component page)
        {
            var group = page.GetComponent<CanvasGroup>();
            if (group == null) group = page.gameObject.AddComponent<CanvasGroup>();

            group.DOKill();
            group.alpha = 0f;
            group.DOFade(1f, _pageFadeDuration).SetUpdate(true).SetLink(page.gameObject);
        }

        private void UpdateMoneyText(float money)
        {
            if (_moneyText != null) _moneyText.text = $"所持金 {money:F0} G";
        }
    }
}
