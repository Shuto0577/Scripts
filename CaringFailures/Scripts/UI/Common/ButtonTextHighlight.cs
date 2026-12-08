using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CaringFailures
{
    /// <summary>
    /// 選ばれたボタンの文字を目立たせる演出の共通部分（文字色の切り替え・マウスでの選択）。
    /// 動き（横にずらす・拡大する）は派生クラスが決める。ボタンの並び方で使い分ける：
    /// ・左寄せで縦に並んだメニュー … ButtonAnimSlideGlow（横にずれる）
    /// ・中央寄せのボタン … ButtonAnimScaleGlow（拡大する）
    ///
    /// キー操作でもマウスでも同じ見た目になるよう、マウスが乗ったら選択状態にする。
    /// ポーズ中（timeScale=0）でも動くよう、Tween は実時間で進める。
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public abstract class ButtonTextHighlight : MonoBehaviour, IButtonAnimResettable, ISelectionVisual,
        ISelectHandler, IDeselectHandler, IPointerEnterHandler
    {
        [Header("アニメーション対象")]
        [SerializeField] private TextMeshProUGUI _buttonText;

        [Header("アニメーション設定")]
        [Tooltip("ユーザーを待たせずに反応を伝えるための時間")]
        [SerializeField] private float _animDuration = 0.2f;
        [SerializeField] private Ease _easeType = Ease.OutCubic;

        [Header("カラー設定")]
        [Tooltip("選ばれていないときの文字色")]
        [SerializeField] private Color _normalColor = new Color(0.78f, 0.78f, 0.78f, 1f);
        [Tooltip("選ばれているときの文字色。ブルームで光らせる場合は HDR の輝度（1以上）にする")]
        [ColorUsage(true, true)]
        [SerializeField] private Color _highlightColor = new Color(1.3f, 1.05f, 0.4f, 1f);

        private Tweener _colorTween;

        protected RectTransform RectTransform { get; private set; }
        protected float AnimDuration => _animDuration;
        protected Ease EaseType => _easeType;

        protected virtual void Awake()
        {
            RectTransform = GetComponent<RectTransform>();
            if (_buttonText != null) _buttonText.color = _normalColor;
        }

        protected virtual void OnDestroy() => _colorTween?.Kill();

        public void OnSelect(BaseEventData eventData)
        {
            PlayMotion(true);
            PlayColor(_highlightColor);
        }

        public void OnDeselect(BaseEventData eventData)
        {
            PlayMotion(false);
            PlayColor(_normalColor);
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            // 操作できない（非表示・遷移中の）ボタンにマウスが乗っても選ばせない
            var selectable = GetComponent<Selectable>();
            if (selectable != null && !selectable.IsInteractable()) return;

            EventSystem.current.SetSelectedGameObject(gameObject);
        }

        public void ResetState()
        {
            // 一度も表示されていない（Awake 前の）ボタンは動いておらず、元の位置・大きさもまだ覚えていないので戻す物が無い
            if (RectTransform == null) return;

            _colorTween?.Kill();
            ResetMotion();
            if (_buttonText != null) _buttonText.color = _normalColor;
        }

        /// <summary>選ばれた／外れたときの動き。</summary>
        protected abstract void PlayMotion(bool isSelected);

        /// <summary>動きを止め、選ばれていない見た目に即座に戻す。</summary>
        protected abstract void ResetMotion();

        private void PlayColor(Color target)
        {
            if (_buttonText == null) return;

            _colorTween?.Kill();
            _colorTween = _buttonText
                .DOColor(target, _animDuration)
                .SetEase(_easeType)
                .SetUpdate(true)
                .SetLink(_buttonText.gameObject);
        }
    }
}
