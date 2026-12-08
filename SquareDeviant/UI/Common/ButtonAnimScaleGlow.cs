using UnityEngine;
using UnityEngine.EventSystems;
using TMPro;
using DG.Tweening;

[RequireComponent(typeof(RectTransform))]
public class ButtonAnimScaleGlow : MonoBehaviour, IButtonAnimResettable, ISelectHandler, IDeselectHandler, IPointerEnterHandler, IPointerExitHandler
{
    [Header("アニメーション対象")]
    [SerializeField] private TextMeshProUGUI buttonText;

    [Header("アニメーション設定")]
    [SerializeField] private float scaleMultiplier = 1.15f;   // 視認性と操作感のバランスを取るための拡大率
    [SerializeField] private float animDuration = 0.2f;       // ユーザーを待たせずに反応を伝えるための時間
    [SerializeField] private Ease easeType = Ease.OutCubic;

    [Header("カラー設定")]
    [SerializeField] private Color normalColor = Color.white;
    [ColorUsage(true, true)]
    [SerializeField] private Color glowColor = new Color(3f, 3f, 3f, 1f); // ブルーム効果を乗せて選択状態を強調するため、HDR輝度(1以上)を設定

    private RectTransform _rectTransform;
    private Vector3 _originalScale;
    private Tweener _scaleTween;
    private Tweener _colorTween;

    private void Awake()
    {
        _rectTransform = GetComponent<RectTransform>();
        _originalScale = _rectTransform.localScale;

        if (buttonText != null)
            buttonText.color = normalColor;
    }

    private void OnDestroy()
    {
        _scaleTween?.Kill();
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
        _scaleTween?.Kill();
        _colorTween?.Kill();

        _rectTransform.localScale = _originalScale;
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
        _scaleTween?.Kill();
        Vector3 targetScale = _originalScale * scaleMultiplier;
        _scaleTween = _rectTransform
            .DOScale(targetScale, animDuration)
            .SetEase(easeType)
            .SetUpdate(true)
            .SetLink(gameObject);

        if (buttonText != null)
        {
            _colorTween?.Kill();
            _colorTween = buttonText
                .DOColor(glowColor, animDuration)
                .SetEase(easeType)
                .SetUpdate(true)
                .SetLink(buttonText.gameObject);
        }
    }

    private void PlayNormal()
    {
        _scaleTween?.Kill();
        _scaleTween = _rectTransform
            .DOScale(_originalScale, animDuration)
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
