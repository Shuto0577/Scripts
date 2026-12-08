#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// 影設定ツール（エディタ拡張）の目印を、Game ビューに重ねて描く。エディタ専用。
    ///
    /// Game ビューには Handles が描けず、Gizmo は Game ビューの Gizmos ボタンの状態や
    /// URP の描画順に左右されるため、IMGUI で画面に直接描く。
    /// ツールが開いている間だけ、保存されない非表示のオブジェクトに付けて使う（シーンには残らない）。
    /// 表示内容（位置・文字・色）はツール側が Markers に詰める。ここは描くだけ。
    /// </summary>
    [ExecuteAlways]
    [AddComponentMenu("")]
    public class LightMarkerGameViewOverlay : MonoBehaviour
    {
        public struct Marker
        {
            public Vector3 Position;
            public string Text;
            public Color Color;

            /// <summary>一覧でマウスを乗せた行、または選択中のライト。枠を付けて目立たせる。</summary>
            public bool IsEmphasized;
        }

        private const float DotSize = 10f;
        private const float EmphasisFrameSize = 22f;
        private const float EmphasisFrameWidth = 3f;
        private static readonly Color EmphasisColor = new Color(0.3f, 0.8f, 1f);
        private static readonly Color LabelBackColor = new Color(0f, 0f, 0f, 0.65f);

        public static LightMarkerGameViewOverlay Instance { get; private set; }

        /// <summary>描く目印。ツールが毎回詰め直す。</summary>
        public static readonly List<Marker> Markers = new List<Marker>();

        private GUIStyle _labelStyle;
        private Texture2D _labelBackground;

        private void OnEnable() => Instance = this;

        private void OnDisable()
        {
            if (Instance == this) Instance = null;
        }

        private void OnDestroy()
        {
            if (_labelBackground != null) DestroyImmediate(_labelBackground);
        }

        private void OnGUI()
        {
            if (Event.current.type != EventType.Repaint) return;

            Camera camera = Camera.main;
            if (camera == null) return;

            EnsureStyle();

            foreach (Marker marker in Markers)
            {
                Vector3 screen = camera.WorldToScreenPoint(marker.Position);
                if (screen.z <= 0f) continue; // カメラの後ろ

                // WorldToScreenPoint は左下原点、IMGUI は左上原点
                var center = new Vector2(screen.x, Screen.height - screen.y);
                DrawMarker(center, marker);
            }
        }

        private void DrawMarker(Vector2 center, Marker marker)
        {
            if (marker.IsEmphasized)
            {
                var frame = new Rect(center.x - EmphasisFrameSize / 2f, center.y - EmphasisFrameSize / 2f, EmphasisFrameSize, EmphasisFrameSize);
                GUI.DrawTexture(frame, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, EmphasisColor, EmphasisFrameWidth, 0f);
            }

            var dot = new Rect(center.x - DotSize / 2f, center.y - DotSize / 2f, DotSize, DotSize);
            GUI.DrawTexture(dot, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, marker.Color, 0f, DotSize / 2f);

            _labelStyle.normal.textColor = marker.Color;
            var content = new GUIContent(marker.Text);
            Vector2 size = _labelStyle.CalcSize(content);
            GUI.Label(new Rect(center.x + DotSize, center.y - size.y / 2f, size.x, size.y), content, _labelStyle);
        }

        private void EnsureStyle()
        {
            if (_labelStyle != null) return;

            _labelBackground = new Texture2D(1, 1) { hideFlags = HideFlags.HideAndDontSave };
            _labelBackground.SetPixel(0, 0, LabelBackColor);
            _labelBackground.Apply();

            _labelStyle = new GUIStyle(GUI.skin.label)
            {
                fontStyle = FontStyle.Bold,
                fontSize = 12,
                padding = new RectOffset(4, 4, 1, 1),
                normal = { background = _labelBackground },
            };
        }
    }
}
#endif
