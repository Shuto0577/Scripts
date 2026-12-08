using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace CaringFailures
{
    /// <summary>
    /// 選ばれていることが見た目で分からない Button・Slider に、選ばれている間だけ縁取りを付ける。
    ///
    /// 標準の Button は「選択中の色」が既定でほぼ白（通常時とほぼ同じ）のため、
    /// キー操作で選択が移っても画面上は何も変わらず、キー入力が効いていないように見えていた。
    /// ボタンごとに色を設定し直さなくても済むよう、選ばれている物に共通の縁取りを付ける。
    /// 自分で選択を見せる UI（ISelectionVisual）には付けない。
    /// </summary>
    public class SelectionOutline
    {
        private readonly Color _color;
        private readonly float _thickness;

        /// <summary>ここで付けた縁取り。元から付いていた Outline は触らないため、自分で付けた物だけを覚える</summary>
        private readonly HashSet<Outline> _created = new HashSet<Outline>();

        private GameObject _current;
        private Outline _shown;

        public SelectionOutline(Color color, float thickness)
        {
            _color = color;
            _thickness = thickness;
        }

        /// <summary>選ばれている物が変わったら、縁取りを付け替える。毎フレーム呼んでよい。</summary>
        public void Follow(GameObject selected)
        {
            if (selected == _current) return;
            _current = selected;

            if (_shown != null) _shown.enabled = false;
            _shown = null;

            if (selected == null || selected.GetComponent<ISelectionVisual>() != null) return;
            if (!selected.TryGetComponent<Selectable>(out var selectable)) return;

            var graphic = selectable.targetGraphic != null ? selectable.targetGraphic : selected.GetComponent<Graphic>();
            if (graphic == null) return;

            if (!graphic.TryGetComponent<Outline>(out var outline))
            {
                outline = graphic.gameObject.AddComponent<Outline>();
                _created.Add(outline);
            }
            if (!_created.Contains(outline)) return;

            outline.effectColor = _color;
            outline.effectDistance = new Vector2(_thickness, -_thickness);
            outline.useGraphicAlpha = false;
            outline.enabled = true;
            _shown = outline;
        }
    }
}
