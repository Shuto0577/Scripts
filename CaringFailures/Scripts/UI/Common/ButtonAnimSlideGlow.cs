using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

namespace CaringFailures
{
    /// <summary>
    /// 選ばれたボタンを横へずらし、文字を光らせる。左寄せで縦に並んだメニュー（タイトル・ポーズ）向け。
    /// 印（文字の左の縦線）を割り当てると、選ばれている間それも出す。
    /// </summary>
    public class ButtonAnimSlideGlow : ButtonTextHighlight
    {
        [Tooltip("選択中にずらす量。隣のUIと重ならない範囲にする")]
        [SerializeField] private float _moveOffset = 30f;
        [Tooltip("選ばれている間だけ出す印（文字の左の縦線）。空なら印は出さない。色は「文字の一括設定」でまとめて変えられる")]
        [SerializeField] private Image _selectedMarker;

        private float _originalPosX;
        private Tweener _moveTween;
        private bool _isSelected;
        private bool _isMarkerPinned;

        protected override void Awake()
        {
            base.Awake();
            _originalPosX = RectTransform.anchoredPosition.x;
            RefreshMarker();
        }

        protected override void OnDestroy()
        {
            base.OnDestroy();
            _moveTween?.Kill();
        }

        /// <summary>
        /// 選ばれていなくても印を出し続けるか。設定画面のグループのように、選択が詳細側へ移っても
        /// 「今どれを見ているか」を示したいボタンで使う。
        /// </summary>
        public void SetMarkerPinned(bool pinned)
        {
            _isMarkerPinned = pinned;
            RefreshMarker();
        }

        protected override void PlayMotion(bool isSelected)
        {
            _isSelected = isSelected;
            RefreshMarker();

            _moveTween?.Kill();
            _moveTween = RectTransform
                .DOAnchorPosX(isSelected ? _originalPosX + _moveOffset : _originalPosX, AnimDuration)
                .SetEase(EaseType)
                .SetUpdate(true)
                .SetLink(gameObject);
        }

        protected override void ResetMotion()
        {
            _isSelected = false;
            RefreshMarker();

            _moveTween?.Kill();
            RectTransform.anchoredPosition = new Vector2(_originalPosX, RectTransform.anchoredPosition.y);
        }

        private void RefreshMarker()
        {
            if (_selectedMarker != null) _selectedMarker.gameObject.SetActive(_isSelected || _isMarkerPinned);
        }
    }
}
