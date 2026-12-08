using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CaringFailures
{
    /// <summary>
    /// 化け物の紹介（名前・誕生経緯・好み・ステータスごとの行動傾向）を画面右のパネルに表示する。
    /// 文章は長さが化け物ごとに違うため、名前より下はスクロールで読めるようにし、出すたびに先頭へ戻す。
    /// </summary>
    [RequireComponent(typeof(CanvasGroup))]
    public class MonsterInfoView : MonoBehaviour

    {
        [SerializeField] private TextMeshProUGUI _nameText;
        [SerializeField] private TextMeshProUGUI _birthStoryText;
        [SerializeField] private TextMeshProUGUI _preferencesText;
        [SerializeField] private TextMeshProUGUI _statusBehavioursText;
        [Tooltip("名前より下の本文をスクロールさせる ScrollRect")]
        [SerializeField] private ScrollRect _scroll;
        [SerializeField] private float _fadeDuration = 0.3f;

        private CanvasGroup _canvasGroup;
        private Tween _fadeTween;

        private void Awake()
        {
            _canvasGroup = GetComponent<CanvasGroup>();
            _canvasGroup.alpha = 0f;
            _canvasGroup.interactable = false;
            _canvasGroup.blocksRaycasts = false;
        }

        private void OnDestroy() => _fadeTween?.Kill();

        public void Show(CaringTargetSpeciesData species)
        {
            _nameText.text = species.DisplayName;
            _birthStoryText.text = species.BirthStory;
            _preferencesText.text = species.Preferences;
            _statusBehavioursText.text = species.StatusBehaviours;
            if (_scroll != null)
            {
                // 文章の長さが変わった直後は高さの計算が済んでいないため、先に計算させてから先頭へ戻す
                Canvas.ForceUpdateCanvases();
                _scroll.verticalNormalizedPosition = 1f;
            }
            FadeTo(1f);
        }

        public void Hide() => FadeTo(0f);

        private void FadeTo(float alpha)
        {
            // 出している間は、マウスホイールで本文をスクロールできるようにする
            _canvasGroup.blocksRaycasts = alpha > 0f;
            _fadeTween?.Kill();
            _fadeTween = _canvasGroup.DOFade(alpha, _fadeDuration).SetUpdate(true).SetLink(gameObject);
        }
    }
}
