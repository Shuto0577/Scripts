using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace CaringFailures.EditorTools
{
    /// <summary>
    /// 影設定ツールの対象ライトを、Scene ビューと Game ビューに目印として描く。
    ///
    /// プレハブを使い回していてライト名では区別がつかないため、
    /// 「一覧の番号」と「影の状態（色）」をライトの位置に直接表示する。
    ///
    /// ・Scene ビュー：Handles で描く。壁越しでも見え、クリックすると一覧のその行へ飛ぶ
    /// ・Game ビュー：LightMarkerGameViewOverlay（保存されない非表示オブジェクト）が画面に重ねて描く。
    ///   Game ビューはクリックを受け取れないため、選択は一覧か Scene ビューで行う
    /// </summary>
    public sealed class LightShadowSceneMarkers : IDisposable

    {
        private static readonly Color SoftColor = new Color(0.35f, 1f, 0.45f);
        private static readonly Color HardColor = new Color(1f, 0.65f, 0.15f);
        private static readonly Color NoShadowColor = new Color(0.6f, 0.6f, 0.6f);
        private static readonly Color HighlightColor = new Color(0.3f, 0.8f, 1f);

        /// <summary>Scene ビューの目印の大きさ。画面上の大きさを揃えるため HandleUtility.GetHandleSize に掛ける。</summary>
        private const float MarkerSizeScale = 0.12f;

        /// <summary>消灯中のライトの目印の濃さ。点いているライトと区別するため薄くする。</summary>
        private const float DisabledAlpha = 0.35f;

        private const string OverlayObjectName = "影設定ツール Game ビュー表示";

        private readonly Func<IReadOnlyList<Light>> _getLights;
        private readonly Func<Light, int> _getNumber;
        private GUIStyle _labelStyle;

        /// <summary>範囲まで描いて強調するライト（一覧でマウスを乗せた行、または選択・クリックしたもの）。</summary>
        public Light HighlightedLight { get; set; }

        public bool IsVisible { get; set; } = true;
        public bool ShowLabels { get; set; } = true;

        /// <summary>Scene ビューで目印がクリックされたとき。</summary>
        public event Action<Light> LightClicked;

        public LightShadowSceneMarkers(Func<IReadOnlyList<Light>> getLights, Func<Light, int> getNumber)
        {
            _getLights = getLights;
            _getNumber = getNumber;
            SceneView.duringSceneGui += OnSceneGUI;
        }

        public void Dispose()
        {
            SceneView.duringSceneGui -= OnSceneGUI;
            LightMarkerGameViewOverlay.Markers.Clear();
            if (LightMarkerGameViewOverlay.Instance != null)
            {
                UnityEngine.Object.DestroyImmediate(LightMarkerGameViewOverlay.Instance.gameObject);
            }
        }

        public static Color GetStateColor(LightShadows shadows) => shadows switch
        {

            LightShadows.Soft => SoftColor,

            LightShadows.Hard => HardColor,
            _ => NoShadowColor,
        };

        /// <summary>
        /// Game ビューの目印の内容を今の状態で詰め直し、Scene ビューと Game ビューを描き直す。
        /// 影の設定・絞り込み・強調するライトが変わったときに呼ぶ。
        /// </summary>
        public void Refresh()
        {
            UpdateGameViewOverlay();
            SceneView.RepaintAll();

            // 編集中の Game ビューはシーンが変わらないと描き直されないため、明示的に更新を頼む
            EditorApplication.QueuePlayerLoopUpdate();
        }

        private void UpdateGameViewOverlay()
        {

            List<LightMarkerGameViewOverlay.Marker> markers = LightMarkerGameViewOverlay.Markers;
            markers.Clear();
            if (!IsVisible) return;

            EnsureOverlay();

            foreach (Light light in _getLights())
            {
                if (light == null) continue;
                markers.Add(new LightMarkerGameViewOverlay.Marker
                {
                    Position = light.transform.position,
                    Text = ShowLabels ? GetLabelText(light) : "",
                    Color = GetMarkerColor(light),
                    IsEmphasized = light == HighlightedLight || Selection.Contains(light.gameObject),
                });
            }
        }

        /// <summary>
        /// Game ビューに描くためのオブジェクトを用意する。保存されず Hierarchy にも出ない。
        /// プレイの開始・終了でシーンが読み直されると消えることがあるため、毎回確認する。
        /// </summary>
        private static void EnsureOverlay()
        {
            if (LightMarkerGameViewOverlay.Instance != null) return;

            var go = new GameObject(OverlayObjectName) { hideFlags = HideFlags.HideAndDontSave };
            go.AddComponent<LightMarkerGameViewOverlay>();
        }

        private static Color GetMarkerColor(Light light)
        {

            Color color = GetStateColor(light.shadows);
            if (!light.isActiveAndEnabled) color.a = DisabledAlpha;
            return color;
        }

        private string GetLabelText(Light light) => $"#{_getNumber(light)} {GetStateText(light)}";

        private void OnSceneGUI(SceneView sceneView)
        {
            if (!IsVisible) return;

            // 壁やモデルの奥にあるライトも見えるように、深度に関係なく描く
            Handles.zTest = CompareFunction.Always;

            foreach (Light light in _getLights())
            {
                if (light == null) continue;
                DrawSceneMarker(light, sceneView);
            }

            if (HighlightedLight != null) DrawSceneHighlight(HighlightedLight, sceneView);
        }

        private void DrawSceneMarker(Light light, SceneView sceneView)
        {

            Vector3 position = light.transform.position;
            float size = HandleUtility.GetHandleSize(position) * MarkerSizeScale;

            Color color = GetMarkerColor(light);

            Handles.color = color;
            if (Handles.Button(position, sceneView.rotation, size, size * 1.3f, Handles.SphereHandleCap))
            {
                LightClicked?.Invoke(light);
            }

            if (Selection.Contains(light.gameObject))
            {
                Handles.color = HighlightColor;
                Handles.DrawWireDisc(position, sceneView.camera.transform.forward, size * 1.8f, 3f);
            }

            if (!ShowLabels) return;

            _labelStyle ??= new GUIStyle(EditorStyles.helpBox) { fontStyle = FontStyle.Bold, fontSize = 11 };
            _labelStyle.normal.textColor = color;
            Handles.Label(position + Vector3.up * size * 2f, GetLabelText(light), _labelStyle);
        }

        /// <summary>強調するライトは、光の届く範囲まで描いて、どこを照らしているかを分かるようにする。</summary>
        private static void DrawSceneHighlight(Light light, SceneView sceneView)
        {

            Vector3 position = light.transform.position;
            float size = HandleUtility.GetHandleSize(position) * MarkerSizeScale;

            Handles.color = HighlightColor;
            Handles.DrawWireDisc(position, sceneView.camera.transform.forward, size * 2.6f, 4f);

            if (light.type == LightType.Point)
            {
                Handles.DrawWireDisc(position, Vector3.up, light.range, 2f);
                Handles.DrawWireDisc(position, Vector3.right, light.range, 2f);
                Handles.DrawWireDisc(position, Vector3.forward, light.range, 2f);
            }
            else
            {
                // スポットライトは照らす向きと届く距離を線で示す
                Handles.DrawLine(position, position + light.transform.forward * light.range, 2f);
            }
        }

        private static string GetStateText(Light light)
        {
            if (light.shadows == LightShadows.None) return "影なし";

            string type = light.shadows == LightShadows.Soft ? "Soft" : "Hard";
            string tier = LightShadowCost.GetTier(light) switch
            {
                <= 0 => "L",
                1 => "M",
                _ => "H",
            };
            return $"{type} {tier}";
        }
    }
}
