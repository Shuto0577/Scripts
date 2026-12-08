using UnityEngine;
using UnityEngine.UI;
using static CaringFailures.EditorTools.UIBuilderUtility;

namespace CaringFailures.EditorTools
{
    /// <summary>
    /// 「文字の一括設定」ツールで使う、UIの色・文字サイズの初期値と選択中の印の作り方。
    /// </summary>
    public static class GameFlowBuilderAssets
    {
        // ── 色 ──
        // 全部を白にすると、見出し・本文・選択中の区別がつかず読みにくい。役割ごとに色を分ける

        /// <summary>選ばれていないボタンの文字。選択中との差が分かるよう、白より一段暗くする。</summary>
        public static readonly Color ButtonTextColor = new Color(0.78f, 0.78f, 0.78f, 1f);

        /// <summary>選ばれているボタンの文字。ブルームで光るよう HDR の輝度にしてある。</summary>
        public static readonly Color ButtonHighlightColor = new Color(1.3f, 1.05f, 0.4f, 1f);

        /// <summary>補足（操作案内・説明文）。</summary>
        public static readonly Color NoteColor = new Color(1f, 0.92f, 0.3f, 1f);

        // ── 文字サイズ（1920x1080 基準）──

        public const int BodySize = 46;

        /// <summary>横スライドのボタンに付ける選択中の印（文字の左の縦線）の名前。付いているかの判定にも使う。</summary>
        public const string SelectionMarkerName = "SelectedMarker";

        /// <summary>
        /// 横スライドのボタンに、選ばれている間だけ出る印（文字の左の縦線）を作る（演出への割り当ては呼び出し側で行う）。
        /// 位置と大きさは全ボタン共通にして見た目をそろえる。
        /// </summary>
        public static Image CreateSelectionMarker(Transform button, Color color)
        {
            var rect = NewRect(SelectionMarkerName, button);
            // 文字の左端（ボタンの左端）から少し離した外側に、細い縦線を置く
            Place(rect, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-14f, 0f), new Vector2(10f, 56f));
            var marker = AddImage(rect, color);
            marker.raycastTarget = false;
            rect.gameObject.SetActive(false);
            return marker;
        }
    }
}
