using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CaringFailures
{
    /// <summary>
    /// キー操作で選んだ物が、スクロールする一覧の見えない所にあるとき、見える位置まで縦にスクロールする。
    /// uGUI のキー操作は選択を移すだけで、ScrollRect は追いかけないため。
    /// </summary>
    public static class ScrollIntoView
    {
        /// <summary>
        /// 選ばれた（OnSelect）ときに呼ぶ。マウスで選ばれたときは何もしない。
        /// クリックの最中に一覧が動くと、離した位置が別の物になってクリックが成立しなくなるため。
        /// </summary>
        public static void OnSelected(RectTransform target, BaseEventData eventData)
        {
            if (eventData is PointerEventData) return;
            Scroll(target);
        }

        private static void Scroll(RectTransform target)
        {
            var scrollRect = target.GetComponentInParent<ScrollRect>();
            if (scrollRect == null || scrollRect.content == null || !scrollRect.vertical) return;

            var viewport = scrollRect.viewport != null ? scrollRect.viewport : (RectTransform)scrollRect.transform;
            var bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(viewport, target);
            var view = viewport.rect;

            float overflow = 0f;
            if (bounds.max.y > view.yMax) overflow = bounds.max.y - view.yMax;
            else if (bounds.min.y < view.yMin) overflow = bounds.min.y - view.yMin;
            if (Mathf.Approximately(overflow, 0f)) return;

            // 上にはみ出していれば中身を下げ、下にはみ出していれば上げる（行き過ぎは ScrollRect が端で止める）
            var position = scrollRect.content.anchoredPosition;
            position.y -= overflow;
            scrollRect.content.anchoredPosition = position;
            scrollRect.velocity = Vector2.zero;
        }
    }
}
