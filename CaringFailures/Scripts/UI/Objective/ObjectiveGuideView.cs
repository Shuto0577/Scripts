using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using DG.Tweening;
using TMPro;
using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// 「今なにをすればいいか」の案内パネルを表示する部品。何をいつ出すかは各シーンの案内役
    /// （CaringObjectiveGuide・MyRoomObjectiveGuide）が決め、ここは見せ方だけを担当する。
    ///
    /// 新しい案内は画面中央に大きく出し、数秒後に縮小しながら左下へ移して、次の案内が来るまで出し続ける。
    /// 演出はポーズで止まるよう、ゲーム内の時間で進める。
    /// </summary>
    public class ObjectiveGuideView : MonoBehaviour
    {
        [Tooltip("案内の入れ物。画面中央を基準（anchor・pivot とも中央）に置き、背景・見出し・することを子に持つ")]
        [SerializeField] private RectTransform _panel;
        [SerializeField] private TextMeshProUGUI _titleText;
        [SerializeField] private TextMeshProUGUI _objectiveText;

        [Header("動き")]
        [Tooltip("画面中央に大きく出しておく時間（秒）")]
        [SerializeField] private float _centerDuration = 3f;
        [Tooltip("出てくるとき、この倍率から等倍へ縮めて目を引く")]
        [SerializeField] private float _popScale = 1.15f;
        [SerializeField] private float _popDuration = 0.5f;
        [Tooltip("左下へ移るのにかける時間（秒）")]
        [SerializeField] private float _dockDuration = 0.8f;
        [Tooltip("左下へ寄せたときの大きさ（中央に出したときに対する倍率）。インベントリと重ならない大きさにする")]
        [SerializeField] private float _dockedScale = 0.6f;
        [Tooltip("左下へ寄せたときの、画面の端からの距離")]
        [SerializeField] private Vector2 _dockMargin = new Vector2(24f, 24f);
        [Tooltip("PC・救急箱・ポーズなどの画面を開いている間は案内を隠す。その出し入れにかける時間（秒）")]
        [SerializeField] private float _screenOpenFadeDuration = 0.2f;

        private CanvasGroup _canvasGroup;
        private Vector2 _centerPosition;
        private CancellationTokenSource _showCts;

        /// <summary>
        /// 画面を開いている間だけ案内全体を隠すための CanvasGroup。
        /// 案内パネル自身の CanvasGroup は出し入れの演出で使っているので、それとは別に持つ（CanvasGroup の透明度は掛け合わさる）。
        /// </summary>
        private CanvasGroup _screenOpenGroup;
        private bool _isHiddenForScreen;

        private void Awake()
        {
            _canvasGroup = _panel.GetComponent<CanvasGroup>();
            if (_canvasGroup == null)
            {
                Debug.LogError("[ObjectiveGuideView] 案内の入れ物（Panel）に CanvasGroup が無いため、案内を出し入れできない。", this);
                enabled = false;
                return;
            }

            _screenOpenGroup = GetComponent<CanvasGroup>();
            if (_screenOpenGroup == null) _screenOpenGroup = gameObject.AddComponent<CanvasGroup>();
            _screenOpenGroup.interactable = false;
            _screenOpenGroup.blocksRaycasts = false;

            _centerPosition = _panel.anchoredPosition;
            HideImmediately();
        }

        private void OnDestroy() => CancelShow();

        /// <summary>
        /// ショップなどの画面を操作している間、左下に寄せた案内がその画面に重なって邪魔になるので隠す。
        /// 画面を開いている間はプレイヤー操作が止まっている（PlayerControlLock）ので、それで判断する。
        /// ポーズ中も隠すため、時間が止まっていても進むようにする。
        /// </summary>
        private void Update()
        {
            bool shouldHide = PlayerControlLock.IsLocked;
            if (shouldHide == _isHiddenForScreen) return;

            _isHiddenForScreen = shouldHide;
            _screenOpenGroup.DOKill();
            _screenOpenGroup.DOFade(shouldHide ? 0f : 1f, _screenOpenFadeDuration).SetUpdate(true).SetLink(gameObject);
        }

        /// <summary>新しい案内を出す。前の案内が残っていれば先に消してから出す。</summary>
        public void Show(string title, string objective, SoundCue se, float delay = 0f)
        {
            CancelShow();
            _showCts = CancellationTokenSource.CreateLinkedTokenSource(this.GetCancellationTokenOnDestroy());
            ShowAsync(title, objective, se, delay, _showCts.Token).Forget();
        }

        /// <summary>案内を消す（退勤・眠るなど、その場面が終わったとき）。</summary>
        public void Hide()
        {
            CancelShow();
            if (_canvasGroup == null || _canvasGroup.alpha <= 0f) return;
            _canvasGroup.DOFade(0f, _popDuration).SetLink(gameObject);
        }

        private async UniTaskVoid ShowAsync(string title, string objective, SoundCue se, float delay, CancellationToken token)
        {
            if (_canvasGroup.alpha > 0f)
            {
                await _canvasGroup.DOFade(0f, _popDuration).SetLink(gameObject).ToUniTask(cancellationToken: token);
            }
            if (delay > 0f) await UniTask.Delay(TimeSpan.FromSeconds(delay), cancellationToken: token);

            // PCなどの画面を操作している間に出すと、その画面に重なって邪魔になる。閉じてから出す
            await UniTask.WaitUntil(() => !PlayerControlLock.IsLocked, cancellationToken: token);

            _titleText.text = title;
            _objectiveText.text = objective;
            SoundEffectPlayer.Play(se, this);

            _panel.anchoredPosition = _centerPosition;
            _panel.localScale = Vector3.one * _popScale;
            _canvasGroup.alpha = 0f;

            await DOTween.Sequence()
                .Join(_canvasGroup.DOFade(1f, _popDuration).SetEase(Ease.OutQuad))
                .Join(_panel.DOScale(1f, _popDuration).SetEase(Ease.OutCubic))
                .SetLink(gameObject)
                .ToUniTask(cancellationToken: token);

            await UniTask.Delay(TimeSpan.FromSeconds(_centerDuration), cancellationToken: token);

            await DOTween.Sequence()
                .Join(_panel.DOAnchorPos(DockedPosition(), _dockDuration).SetEase(Ease.InOutCubic))
                .Join(_panel.DOScale(_dockedScale, _dockDuration).SetEase(Ease.InOutCubic))
                .SetLink(gameObject)
                .ToUniTask(cancellationToken: token);
        }

        /// <summary>
        /// 縮小した案内が、画面左下の角から指定の余白だけ離れた位置に収まるときの中心位置。
        /// 案内は画面中央を基準に置いているので、画面の大きさから左下の位置を求める。
        /// </summary>
        private Vector2 DockedPosition()
        {
            var parentSize = ((RectTransform)_panel.parent).rect.size;
            var dockedSize = _panel.rect.size * _dockedScale;
            return new Vector2(
                -parentSize.x * 0.5f + _dockMargin.x + dockedSize.x * 0.5f,
                -parentSize.y * 0.5f + _dockMargin.y + dockedSize.y * 0.5f);
        }

        private void CancelShow()
        {
            _showCts?.Cancel();
            _showCts?.Dispose();
            _showCts = null;
        }

        private void HideImmediately()
        {
            _canvasGroup.alpha = 0f;
            _canvasGroup.interactable = false;
            _canvasGroup.blocksRaycasts = false;
        }
    }
}
