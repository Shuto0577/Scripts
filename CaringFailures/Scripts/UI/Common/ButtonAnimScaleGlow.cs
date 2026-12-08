using DG.Tweening;
using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// 選ばれたボタンを少し拡大し、文字を光らせる。中央寄せのボタン（はい／いいえ・タイトルへ など）向け。
    /// 中央寄せのボタンを横にずらすと、並びの中心が崩れて見えるため、こちらを使う。
    /// </summary>
    public class ButtonAnimScaleGlow : ButtonTextHighlight
    {
        [Tooltip("選択中の拡大率。視認性と操作感のバランスを取る")]
        [SerializeField] private float _scaleMultiplier = 1.15f;

        private Vector3 _originalScale;
        private Tweener _scaleTween;

        protected override void Awake()
        {
            base.Awake();
            _originalScale = RectTransform.localScale;
        }

        protected override void OnDestroy()
        {
            base.OnDestroy();
            _scaleTween?.Kill();
        }

        protected override void PlayMotion(bool isSelected)
        {
            _scaleTween?.Kill();
            _scaleTween = RectTransform
                .DOScale(isSelected ? _originalScale * _scaleMultiplier : _originalScale, AnimDuration)
                .SetEase(EaseType)
                .SetUpdate(true)
                .SetLink(gameObject);
        }

        protected override void ResetMotion()
        {
            _scaleTween?.Kill();
            RectTransform.localScale = _originalScale;
        }
    }
}
