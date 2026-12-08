using UnityEngine;
using UnityEngine.EventSystems;
using TMPro;
using DG.Tweening;

[RequireComponent(typeof(RectTransform))]
public class ButtonAnimSlideGlow : MonoBehaviour, IButtonAnimResettable, ISelectHandler, IDeselectHandler, IPointerEnterHandler, IPointerExitHandler
{
    [Header("アニメーション対象")]
    [SerializeField] private TextMeshProUGUI buttonText;

    [Header("アニメーション設定")]
    [SerializeField] private float moveOffset = 30f;         // 隣接UI要素と被らない範囲で、選択状態を明示するためのスライド量
    [SerializeField] private float animDuration = 0.25f;     // ユーザーを待たせずに反応を伝えるための時間
    [SerializeField] private Ease easeType = Ease.OutCubic;

    [Header("カラー設定")]
    [SerializeField] private Color normalColor = Color.white;
    [ColorUsage(true, true)]
    [SerializeField] private Color highlightColor = new Color(2f, 2f, 2f, 1f); // ブルーム効果を乗せて選択状態を強調するため、HDR輝度(1以上)を設定

    private RectTransform _rectTransform;
    private float _originalPosX;
    private Tweener _moveTween;
    private Tweener _colorTween;

    private void Awake()
    {
        _rectTransform = GetComponent<RectTransform>();
        _originalPosX = _rectTransform.anchoredPosition.x;

        if (buttonText != null)
            buttonText.color = normalColor;
    }

    private void OnDestroy()
    {
        _moveTween?.Kill();
        _colorTween?.Kill();
    }

    public void OnSelect(BaseEventData eventData)
    {
        PlayHighlight();

        // 画面遷移中などの自動フォーカス時に、意図しないSEが連続再生されるのを防ぐため
        bool shouldPlaySE = UINavigationHelper.Instance == null
            || (!UINavigationHelper.Instance.IsForceSelecting
                && !UINavigationHelper.Instance.IsTransitioning);

        if (shouldPlaySE && UISelectSFX.Instance != null)
            UISelectSFX.Instance.PlaySelectSE();
    }

    public void OnDeselect(BaseEventData eventData)
    {
        PlayNormal();
    }


    public void ResetState()
    {
        _moveTween?.Kill();
        _colorTween?.Kill();

        _rectTransform.anchoredPosition = new Vector2(_originalPosX, _rectTransform.anchoredPosition.y);
        if (buttonText != null) buttonText.color = normalColor;
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        EventSystem.current.SetSelectedGameObject(gameObject);
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        // マウスとゲームパッド操作が混在した際、カーソルが外れただけでフォーカスが消失し、ゲームパッド操作が不能になるのを防ぐため
    }

    private void PlayHighlight()
    {
        _moveTween?.Kill();
        _moveTween = _rectTransform
            .DOAnchorPosX(_originalPosX + moveOffset, animDuration)
            .SetEase(easeType)
            .SetUpdate(true)
            .SetLink(gameObject);

        if (buttonText != null)
        {
            _colorTween?.Kill();
            _colorTween = buttonText
                .DOColor(highlightColor, animDuration)
                .SetEase(easeType)
                .SetUpdate(true)
                .SetLink(buttonText.gameObject);
        }
    }

    private void PlayNormal()
    {
        _moveTween?.Kill();
        _moveTween = _rectTransform
            .DOAnchorPosX(_originalPosX, animDuration)
            .SetEase(easeType)
            .SetUpdate(true)
            .SetLink(gameObject);

        if (buttonText != null)
        {
            _colorTween?.Kill();
            _colorTween = buttonText
                .DOColor(normalColor, animDuration)
                .SetEase(easeType)
                .SetUpdate(true)
                .SetLink(buttonText.gameObject);
        }
    }
}
