using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace CaringFailures
{
    public class InventoryUI : MonoBehaviour
    {
        [System.Serializable]
        public struct SlotUI
        {
            public Image Background;
            public Image Icon;
        }

        [Header("References")]
        [Tooltip("プレイヤーのインベントリコンポーネント")]
        [SerializeField] private PlayerInventory _inventory;

        [Header("UI Elements")]
        [Tooltip("3つのスロットUI")]
        [SerializeField] private SlotUI[] _slots = new SlotUI[3];
        [Tooltip("選択中スロットの背景色")]
        [SerializeField] private Color _selectedColor = Color.yellow;
        [Tooltip("非選択スロットの背景色")]
        [SerializeField] private Color _normalColor = Color.gray;

        [Header("資料を見ている間")]
        [Tooltip("資料を取り出すと下へスライドして画面外へ出し、しまうと戻す。その動きにかける時間（秒）")]
        [SerializeField, Min(0.01f)] private float _slideDuration = 0.3f;
        [Tooltip("画面外へ出すとき、一番上の部品（持ち物の名前）が画面下端からさらに下がる量")]
        [SerializeField, Min(0f)] private float _slideMargin = 20f;

        /// <summary>資料。シーンから自動で探す（資料の無いシーンでは動かさない）</summary>
        private MonsterSheetView _sheet;
        private RectTransform _rect;
        private float _shownY;
        private bool _isSlidOut;

        private void Start()
        {
            _rect = (RectTransform)transform;
            _shownY = _rect.anchoredPosition.y;
            _sheet = FindAnyObjectByType<MonsterSheetView>(FindObjectsInactive.Include);

            if (_inventory != null)
            {
                _inventory.OnSlotChanged += UpdateSelection;
                _inventory.OnSlotItemChanged += UpdateSlotItem;
                
                // 初期化
                UpdateSelection(_inventory.SelectedIndex);
                for (int i = 0; i < PlayerInventory.SlotCount; i++)
                {
                    UpdateSlotItem(i, _inventory.GetItem(i));
                }
            }
        }

        private void OnDestroy()
        {
            if (_inventory != null)
            {
                _inventory.OnSlotChanged -= UpdateSelection;
                _inventory.OnSlotItemChanged -= UpdateSlotItem;
            }
        }

        /// <summary>
        /// 資料を見ている間はスロットと持ち物の名前が資料に重なって邪魔なので、下へスライドして画面外へ出す。
        /// しまい始めたら（IsOut が false になったら）戻す。
        /// </summary>
        private void Update()
        {
            if (_sheet == null || _sheet.IsOut == _isSlidOut) return;

            _isSlidOut = _sheet.IsOut;
            _rect.DOKill();
            _rect.DOAnchorPosY(_isSlidOut ? _shownY - SlideOutDistance() : _shownY, _slideDuration)
                .SetEase(_isSlidOut ? Ease.InCubic : Ease.OutCubic)
                .SetLink(gameObject);
        }

        /// <summary>
        /// 一番上の部品（スロットの上に出す持ち物の名前）まで画面外へ出すのに下げる量。
        /// 子の部品は自分の枠からはみ出して置かれているので、子を含めた範囲の上端（自分の基準点からの高さ）から求める。
        /// 画面下端を基準に置いている（anchor の Y が 0）前提で、上端が画面下端より下になるまで下げる。
        /// </summary>
        private float SlideOutDistance()
        {
            Bounds bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(_rect);
            return _shownY + bounds.max.y + _slideMargin;
        }

        /// <summary>
        /// スロットの選択状態（背景色）を更新します。
        /// </summary>
        private void UpdateSelection(int selectedIndex)
        {
            for (int i = 0; i < _slots.Length; i++)
            {
                if (_slots[i].Background != null)
                {
                    _slots[i].Background.color = (i == selectedIndex) ? _selectedColor : _normalColor;
                }
            }
        }

        /// <summary>
        /// スロットに格納されたアイテムのアイコンや名前を更新します。
        /// </summary>
        private void UpdateSlotItem(int index, ItemData item)
        {
            if (index < 0 || index >= _slots.Length) return;

            if (item != null)
            {
                if (_slots[index].Icon != null)
                {
                    _slots[index].Icon.sprite = item.Icon;
                    _slots[index].Icon.enabled = (item.Icon != null);
                }
            }
            else
            {
                if (_slots[index].Icon != null)
                {
                    _slots[index].Icon.sprite = null;
                    _slots[index].Icon.enabled = false;
                }
            }
        }
    }
}
