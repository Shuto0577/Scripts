using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using DG.Tweening;
using TMPro;
using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// 操作の結果を短く知らせる一行の通知（「シフトを申請した」「シフトを決めるまで眠れない」など）。
    /// 押したのに何も起きないように見える状態を無くすため、操作の直後にだけ出し、数秒で消す。
    /// 常に出し続ける警告はうるさいので、ここは操作したときだけに使う
    /// （例外は、自室に入ったときに一度だけ出す買い替えの勧め）。
    /// 画面（PCなど）を開いていても見えるよう、シーンをまたいで残る一番手前の画面に置く。
    /// </summary>
    [RequireComponent(typeof(CanvasGroup))]
    public class ScreenToast : MonoBehaviour
    {
        public enum Kind
        {
            /// <summary>操作が受け付けられた。</summary>
            Info,

            /// <summary>操作できなかった理由。</summary>
            Warning,
        }

        public static ScreenToast Instance { get; private set; }

        [SerializeField] private TextMeshProUGUI _text;
        [SerializeField] private Color _infoColor = new Color(0.93f, 0.93f, 0.93f, 1f);
        [SerializeField] private Color _warningColor = new Color(1f, 0.6f, 0.35f, 1f);
        [SerializeField] private float _fadeDuration = 0.25f;
        [SerializeField] private float _showDuration = 2.5f;

        [Header("音")]
        [Tooltip("受け付けたときの音。音素材ができたら割り当てる")]
        [SerializeField] private SoundCue _infoSe;
        [Tooltip("できなかったときの音。音素材ができたら割り当てる")]
        [SerializeField] private SoundCue _warningSe;

        private CanvasGroup _canvasGroup;
        private CancellationTokenSource _cts;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            _canvasGroup = GetComponent<CanvasGroup>();
            _canvasGroup.alpha = 0f;
            _canvasGroup.blocksRaycasts = false;
        }

        private void OnDestroy()
        {
            _cts?.Cancel();
            _cts?.Dispose();
            if (Instance == this) Instance = null;
        }

        /// <summary>通知を出す。前の通知が出ていれば差し替える。</summary>
        public static void Show(string message, Kind kind) => Show(message, kind, -1f);

        /// <summary>表示しておく時間（秒）を指定して通知を出す。読むのに時間がかかる長い文に使う。負なら既定の時間。</summary>
        public static void Show(string message, Kind kind, float showDuration)
        {
            if (Instance == null)
            {
                Debug.LogWarning($"[通知] 通知の画面（ScreenToast）が無いため、画面に出せない：{message}");
                return;
            }
            Instance.ShowInternal(message, kind, showDuration >= 0f ? showDuration : Instance._showDuration);
        }

        private void ShowInternal(string message, Kind kind, float showDuration)
        {
            _cts?.Cancel();
            _cts?.Dispose();
            _cts = CancellationTokenSource.CreateLinkedTokenSource(this.GetCancellationTokenOnDestroy());

            _text.text = message;
            _text.color = kind == Kind.Warning ? _warningColor : _infoColor;
            SoundEffectPlayer.Play(kind == Kind.Warning ? _warningSe : _infoSe, this);

            ShowAsync(showDuration, _cts.Token).Forget();
        }

        private async UniTaskVoid ShowAsync(float showDuration, CancellationToken token)
        {
            var rect = (RectTransform)_text.transform;
            rect.localScale = Vector3.one * 0.9f;

            await DOTween.Sequence()
                .Join(_canvasGroup.DOFade(1f, _fadeDuration))
                .Join(rect.DOScale(1f, _fadeDuration).SetEase(Ease.OutBack))
                .SetUpdate(true)
                .SetLink(gameObject)
                .ToUniTask(cancellationToken: token);

            await UniTask.Delay(TimeSpan.FromSeconds(showDuration), ignoreTimeScale: true, cancellationToken: token);

            await _canvasGroup.DOFade(0f, _fadeDuration).SetUpdate(true).SetLink(gameObject).ToUniTask(cancellationToken: token);
        }
    }
}
