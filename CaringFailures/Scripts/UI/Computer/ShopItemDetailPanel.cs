using DG.Tweening;
using TMPro;
using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// アイテムにカーソルを合わせている間だけ出る説明パネル。
    /// 位置はレイアウト側で決め打ちにしてあり、中身の差し替えだけを行う
    /// （カーソル追従にすると画面端で見切れるため）。
    /// </summary>
    public class ShopItemDetailPanel : MonoBehaviour
    {
        [SerializeField] private CanvasGroup _canvasGroup;
        [SerializeField] private TMP_Text _nameText;
        [SerializeField] private TMP_Text _priceText;
        [SerializeField] private TMP_Text _descriptionText;

        [SerializeField] private float _fadeDuration = 0.1f;

        [Header("持っている物の減り具合")]
        [Tooltip("説明の下に添える、持っている物の耐久度・残量の文字の色")]
        [SerializeField] private Color _ownedNoteColor = new Color(0.75f, 0.85f, 0.95f, 1f);
        [Tooltip("持っている物が買い替え時のときの文字の色")]
        [SerializeField] private Color _replaceNoteColor = new Color(1f, 0.45f, 0.35f, 1f);

        private Tween _fadeTween;

        private void Awake() => HideImmediate();

        private void OnDestroy() => _fadeTween?.Kill();

        /// <param name="ownedNote">持っている物の減り具合（説明の下に添える）。無ければ null</param>
        /// <param name="shouldReplace">持っている物が買い替え時か（添える文字の色を変える）</param>
        public void Show(ItemData item, float price, string ownedNote = null, bool shouldReplace = false)
        {
            if (item == null) return;

            _nameText.text = item.ItemName;
            _priceText.text = $"{price:F0} G";
            _descriptionText.text = string.IsNullOrEmpty(ownedNote)
                ? item.Description
                : $"{item.Description}\n\n<color=#{ColorUtility.ToHtmlStringRGB(shouldReplace ? _replaceNoteColor : _ownedNoteColor)}>{ownedNote}</color>";

            _fadeTween?.Kill();
            _canvasGroup.blocksRaycasts = false; // 説明パネルがアイテムのカーソル判定を奪わないようにする
            _fadeTween = _canvasGroup.DOFade(1f, _fadeDuration);
        }

        public void Hide()
        {
            _fadeTween?.Kill();
            _fadeTween = _canvasGroup.DOFade(0f, _fadeDuration);
        }

        private void HideImmediate()
        {
            _canvasGroup.alpha = 0f;
            _canvasGroup.blocksRaycasts = false;
        }
    }
}
