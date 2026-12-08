using System.Threading;
using Cysharp.Threading.Tasks;
using DG.Tweening;
using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// 画面全体の暗転と明転を担当する。シーン遷移・ゲームオーバー・リザルトで共通して使う。
    ///
    /// ポーズやゲームオーバーで Time.timeScale を 0 にしている間も動かす必要があるため、
    /// Tween は全て実時間（SetUpdate(true)）で進める。
    /// </summary>
    [RequireComponent(typeof(CanvasGroup))]
    public class ScreenFader : MonoBehaviour
    {
        public static ScreenFader Instance { get; private set; }

        [Tooltip("暗転・明転にかける時間（秒）の既定値")]
        [SerializeField] private float _defaultDuration = 0.6f;

        private CanvasGroup _canvasGroup;
        private Tween _tween;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            _canvasGroup = GetComponent<CanvasGroup>();
            SetAlpha(0f);
        }

        private void OnDestroy()
        {
            _tween?.Kill();
            if (Instance == this) Instance = null;
        }

        /// <summary>画面が真っ暗か（暗転しきっているか）。</summary>
        public bool IsBlack => _canvasGroup.alpha >= 1f;

        /// <summary>画面を黒くしていく。</summary>
        public UniTask FadeOutAsync(CancellationToken token) => FadeAsync(1f, _defaultDuration, token);

        /// <summary>黒から元の画面へ戻していく。</summary>
        public UniTask FadeInAsync(CancellationToken token) => FadeAsync(0f, _defaultDuration, token);

        public async UniTask FadeAsync(float targetAlpha, float duration, CancellationToken token)
        {
            _tween?.Kill();
            // 暗転中の画面を操作させないため、暗くし始めた時点で入力を遮る
            _canvasGroup.blocksRaycasts = true;

            _tween = _canvasGroup.DOFade(targetAlpha, duration)
                .SetEase(Ease.Linear)
                .SetUpdate(true)
                .SetLink(gameObject);
            await _tween.ToUniTask(cancellationToken: token);

            SetAlpha(targetAlpha);
        }

        /// <summary>一瞬で真っ暗にする（死亡時の「プツン」と切れる暗転）。</summary>
        public void CutToBlack()
        {
            _tween?.Kill();
            SetAlpha(1f);
        }

        private void SetAlpha(float alpha)
        {
            _canvasGroup.alpha = alpha;
            _canvasGroup.blocksRaycasts = alpha > 0f;
            _canvasGroup.interactable = false;
        }
    }
}
