using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CaringFailures
{
    /// <summary>
    /// 押すとアンケート（Googleフォーム）をブラウザで開くボタン。
    /// どのビルドの報告か分かるよう、フォームのバージョン欄に Application.version を事前入力して開く。
    /// 全画面ではブラウザがゲームの裏に開いて気づかれないことがあるため、押した後しばらく文言を変えて知らせる。
    /// </summary>
    [RequireComponent(typeof(Button))]
    public class FeedbackFormButton : MonoBehaviour
    {
        [Tooltip("Googleフォームの「事前入力したURLを取得」で作ったURL。バージョン欄に入れた仮の文字を含める")]
        [SerializeField] private string _prefilledUrl =
            "https://docs.google.com/forms/d/e/1FAIpQLSeom6C04LbiiVcrMX-97EaHeurKqquInTpymLd6WEZdJBWfDw/viewform?usp=pp_url&entry.991347938=VERSION";

        [Tooltip("事前入力URLの中で、実際のバージョンに置き換える仮の文字")]
        [SerializeField] private string _versionPlaceholder = "VERSION";

        [Tooltip("ボタンの文字。押した後の知らせに使う。空なら文言は変えない")]
        [SerializeField] private TextMeshProUGUI _label;
        [SerializeField] private string _openedText = "ブラウザで開きました";
        [SerializeField] private float _openedTextDuration = 3f;

        [Header("他のUIとのつながり（このオブジェクトを消せば一緒に外れる）")]
        [Tooltip("出入りを合わせるメニューの CanvasGroup。空ならこのボタンは常に出ている")]
        [SerializeField] private CanvasGroup _followGroup;
        [Tooltip("右キーでこのボタンへ移れるようにするボタン。左キーで1つ目へ戻る")]
        [SerializeField] private Selectable[] _navigateFrom;

        [Header("ボタンの上を歩くキャラ（注意を引く）")]
        [Tooltip("歩くキャラの Image。空なら歩かせない")]
        [SerializeField] private Image _walker;
        [Tooltip("スプライトシートを切り分けた歩きのコマ。順に再生する")]
        [SerializeField] private Sprite[] _walkFrames;
        [Tooltip("1秒あたりのコマ数")]
        [SerializeField] private float _frameRate = 10f;
        [Tooltip("歩く速さ（UIの単位/秒）。歩く幅はボタンの幅から自動で決まる")]
        [SerializeField] private float _walkSpeed = 160f;
        [Tooltip("端で振り返るときの回転にかける秒数")]
        [SerializeField] private float _turnDuration = 0.35f;
        [SerializeField] private Ease _turnEase = Ease.InOutSine;
        [Tooltip("描いた絵が右を向いているならオン")]
        [SerializeField] private bool _spriteFacesRight = true;

        private string _defaultText;
        private CancellationTokenSource _labelCts;
        private CancellationTokenSource _walkCts;
        private CanvasGroup _ownGroup;

        private void Awake()
        {
            var button = GetComponent<Button>();
            button.onClick.AddListener(Open);
            if (_label != null) _defaultText = _label.text;
            if (_walker != null) _walker.raycastTarget = false;
            if (_followGroup != null && !TryGetComponent(out _ownGroup)) _ownGroup = gameObject.AddComponent<CanvasGroup>();
            LinkNavigation(button);
        }

        /// <summary>
        /// 他のボタンの側にこのボタンへのつながりを持たせると、このボタンを消したときに外し忘れが出る。
        /// 実行時にこちらから張ることで、このオブジェクトを消すだけで元に戻るようにする。
        /// </summary>
        private void LinkNavigation(Button button)
        {
            if (_navigateFrom == null || _navigateFrom.Length == 0) return;
            foreach (var from in _navigateFrom)
            {
                var nav = from.navigation;
                nav.mode = Navigation.Mode.Explicit;
                nav.selectOnRight = button;
                from.navigation = nav;
            }
            var own = button.navigation;
            own.mode = Navigation.Mode.Explicit;
            own.selectOnLeft = _navigateFrom[0];
            button.navigation = own;
        }

        private void LateUpdate()
        {
            if (_ownGroup == null) return;
            _ownGroup.alpha = _followGroup.alpha;
            _ownGroup.interactable = _followGroup.interactable;
            _ownGroup.blocksRaycasts = _followGroup.blocksRaycasts;
        }

        private void OnEnable()
        {
            if (_walker == null) return;
            bool hasFrames = _walkFrames != null && _walkFrames.Length > 0;
            _walker.enabled = hasFrames;
            if (!hasFrames) return;

            _walkCts = new CancellationTokenSource();
            WalkLoopAsync(_walkCts.Token).Forget();
        }

        private void OnDisable()
        {
            RestoreLabel();
            if (_walkCts != null)
            {
                _walkCts.Cancel();
                _walkCts.Dispose();
                _walkCts = null;
            }
        }

        private void Update()
        {
            if (_walker == null || !_walker.enabled) return;
            // 終わりの画面は時間を止めて出ることがあるため、実時間でコマを進める
            int frame = (int)(Time.unscaledTime * _frameRate) % _walkFrames.Length;
            _walker.sprite = _walkFrames[frame];
        }

        /// <summary>ボタンの幅の端から端へ歩き、端に着くたび縦の軸で半回転して向きを変える。</summary>
        private async UniTaskVoid WalkLoopAsync(CancellationToken token)
        {
            var walkerRect = _walker.rectTransform;
            float halfRange = Mathf.Max(0f, (((RectTransform)transform).rect.width - walkerRect.rect.width) * 0.5f);
            float faceRightY = _spriteFacesRight ? 0f : 180f;
            float walkDuration = halfRange * 2f / Mathf.Max(1f, _walkSpeed);

            walkerRect.anchoredPosition = new Vector2(-halfRange, walkerRect.anchoredPosition.y);
            walkerRect.localEulerAngles = new Vector3(0f, faceRightY, 0f);
            float direction = 1f;

            while (!token.IsCancellationRequested)
            {
                bool canceled = await walkerRect.DOAnchorPosX(halfRange * direction, walkDuration)
                    .SetEase(Ease.Linear).SetUpdate(true).SetLink(gameObject)
                    .ToUniTask(TweenCancelBehaviour.Kill, token).SuppressCancellationThrow();
                if (canceled) return;

                direction = -direction;
                float targetY = direction > 0f ? faceRightY : faceRightY + 180f;
                canceled = await walkerRect.DOLocalRotate(new Vector3(0f, targetY, 0f), _turnDuration)
                    .SetEase(_turnEase).SetUpdate(true).SetLink(gameObject)
                    .ToUniTask(TweenCancelBehaviour.Kill, token).SuppressCancellationThrow();
                if (canceled) return;
            }
        }

        private void OnDestroy() => _labelCts?.Dispose();

        private void Open()
        {
            string version = Uri.EscapeDataString(Application.version);
            Application.OpenURL(_prefilledUrl.Replace(_versionPlaceholder, version));

            if (_label != null) ShowOpenedAsync().Forget();
        }

        private async UniTaskVoid ShowOpenedAsync()
        {
            RestoreLabel();
            _labelCts = new CancellationTokenSource();
            var token = _labelCts.Token;

            _label.text = _openedText;
            // タイトル以外の画面は時間を止めた状態で出ることがあるため、実時間で待つ
            bool canceled = await UniTask.Delay(TimeSpan.FromSeconds(_openedTextDuration), DelayType.Realtime,
                cancellationToken: token).SuppressCancellationThrow();
            if (!canceled) _label.text = _defaultText;
        }

        private void RestoreLabel()
        {
            if (_labelCts == null) return;
            _labelCts.Cancel();
            _labelCts.Dispose();
            _labelCts = null;
            _label.text = _defaultText;
        }
    }
}
