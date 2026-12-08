using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace CaringFailures.EditorTools
{
    /// <summary>
    /// UI の文字（TextMeshPro）の見た目をまとめて設定するウィンドウ。
    /// 文字サイズ・文字色・選択時の色・ボタンの選択時の動き・選択中の印（縦線）の色・フォントを、チェックを入れた項目だけ上書きする。
    ///
    /// 範囲は「選択中のオブジェクト以下」（部分）か「開いているシーン全体／編集中のプレハブ全体」（一括）。
    /// ボタンの文字（ボタンの子にある文字）と、それ以外の文字を分けて対象にできる。
    /// </summary>
    public class UITextStyleWindow : EditorWindow
    {
        private enum Scope
        {
            Selection,
            Whole,
        }

        /// <summary>ボタンが選ばれたときの動き。</summary>
        private enum MotionChoice
        {
            /// <summary>文字の揃え方で決める（中央揃えなら拡大、それ以外は横スライド）。</summary>
            Auto,
            Slide,
            Scale,
            None,
        }

        private Scope _scope = Scope.Selection;
        private bool _includeButtonTexts = true;
        private bool _includeOtherTexts = true;

        private bool _applySize;
        private float _fontSize = GameFlowBuilderAssets.BodySize;
        private bool _applyNormalColor;
        private Color _normalColor = GameFlowBuilderAssets.ButtonTextColor;
        private bool _applyHighlightColor;
        private Color _highlightColor = GameFlowBuilderAssets.ButtonHighlightColor;
        private bool _applyMotion;
        private MotionChoice _motion = MotionChoice.Auto;
        private bool _applyMarkerColor;
        private Color _markerColor = GameFlowBuilderAssets.NoteColor;
        private bool _applyFont;
        private TMP_FontAsset _font;

        private Vector2 _scroll;

        [MenuItem("CaringFailures/UI/文字の一括設定")]
        private static void Open() => GetWindow<UITextStyleWindow>("文字の一括設定");

        private void OnSelectionChange() => Repaint();

        private void OnGUI()
        {
            _scroll = EditorGUILayout.BeginScrollView(_scroll);

            EditorGUILayout.LabelField("範囲", EditorStyles.boldLabel);
            _scope = (Scope)EditorGUILayout.Popup("対象の範囲", (int)_scope, new[]
            {
                "選択中のオブジェクト以下（部分）",
                PrefabStageUtility.GetCurrentPrefabStage() != null ? "編集中のプレハブ全体（一括）" : "開いているシーン全体（一括）",
            });
            _includeButtonTexts = EditorGUILayout.ToggleLeft("ボタンの文字", _includeButtonTexts);
            _includeOtherTexts = EditorGUILayout.ToggleLeft("ボタン以外の文字（見出し・本文・説明）", _includeOtherTexts);

            var texts = CollectTargets();
            int buttonCount = texts.Count(IsButtonText);
            EditorGUILayout.HelpBox($"対象：ボタンの文字 {buttonCount} 個 ／ それ以外の文字 {texts.Count - buttonCount} 個", MessageType.None);

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("上書きする項目（チェックした項目だけ変える）", EditorStyles.boldLabel);

            _applySize = EditorGUILayout.BeginToggleGroup("文字サイズ", _applySize);
            _fontSize = EditorGUILayout.FloatField("サイズ", _fontSize);
            EditorGUILayout.EndToggleGroup();

            _applyNormalColor = EditorGUILayout.BeginToggleGroup("文字色（ボタンは選ばれていないときの色）", _applyNormalColor);
            _normalColor = EditorGUILayout.ColorField("色", _normalColor);
            EditorGUILayout.EndToggleGroup();

            _applyHighlightColor = EditorGUILayout.BeginToggleGroup("選ばれているときの色（ボタンのみ）", _applyHighlightColor);
            _highlightColor = EditorGUILayout.ColorField(new GUIContent("色（HDR）"), _highlightColor, true, true, true);
            EditorGUILayout.EndToggleGroup();

            _applyMotion = EditorGUILayout.BeginToggleGroup("選ばれたときの動き（ボタンのみ）", _applyMotion);
            _motion = (MotionChoice)EditorGUILayout.Popup("動き", (int)_motion, new[]
            {
                "自動（中央揃えなら拡大、それ以外は横スライド）",
                "横スライド（左寄せの縦メニュー向け）",
                "拡大（中央寄せのボタン向け）",
                "なし",
            });
            EditorGUILayout.EndToggleGroup();

            _applyMarkerColor = EditorGUILayout.BeginToggleGroup("選択中の印（文字の左の縦線）の色（横スライドのボタンのみ）", _applyMarkerColor);
            _markerColor = EditorGUILayout.ColorField("色", _markerColor);
            EditorGUILayout.HelpBox("印が無い横スライドのボタンには、印を付けてから色を設定する。", MessageType.None);
            EditorGUILayout.EndToggleGroup();

            _applyFont = EditorGUILayout.BeginToggleGroup("フォント", _applyFont);
            _font = (TMP_FontAsset)EditorGUILayout.ObjectField("フォント", _font, typeof(TMP_FontAsset), false);
            EditorGUILayout.EndToggleGroup();

            EditorGUILayout.Space();
            using (new EditorGUI.DisabledScope(texts.Count == 0 || !AnyApplyChecked()))
            {
                if (GUILayout.Button("適用する", GUILayout.Height(32f))) Apply(texts);
            }

            if (PrefabStageUtility.GetCurrentPrefabStage() == null)
            {
                EditorGUILayout.HelpBox("共通オーバーレイ（SystemOverlay）の文字は、プレハブを開いて（ダブルクリック）から適用すると全シーンに反映される。" +
                                        "シーン上で適用すると、そのシーンだけの変更になる。", MessageType.Info);
            }

            EditorGUILayout.EndScrollView();
        }

        private bool AnyApplyChecked() => _applySize || _applyNormalColor || _applyHighlightColor || _applyMotion || _applyMarkerColor || _applyFont;

        private List<TextMeshProUGUI> CollectTargets()
        {
            IEnumerable<GameObject> roots;
            if (_scope == Scope.Selection)
            {
                roots = Selection.gameObjects;
            }
            else
            {
                var prefabStage = PrefabStageUtility.GetCurrentPrefabStage();
                roots = prefabStage != null
                    ? new[] { prefabStage.prefabContentsRoot }
                    : EditorSceneManager.GetActiveScene().GetRootGameObjects();
            }

            return roots
                .SelectMany(root => root.GetComponentsInChildren<TextMeshProUGUI>(true))
                .Distinct()
                .Where(text => IsButtonText(text) ? _includeButtonTexts : _includeOtherTexts)
                .ToList();
        }

        private static bool IsButtonText(TextMeshProUGUI text) => text.GetComponentInParent<Button>(true) != null;

        private void Apply(List<TextMeshProUGUI> texts)
        {
            Undo.SetCurrentGroupName("文字の一括設定");
            int group = Undo.GetCurrentGroup();

            foreach (var text in texts)
            {
                Undo.RecordObject(text, "文字の一括設定");
                if (_applySize) text.fontSize = _fontSize;
                if (_applyFont && _font != null) text.font = _font;
                if (_applyNormalColor) text.color = _normalColor;
                PrefabUtility.RecordPrefabInstancePropertyModifications(text);

                if (IsButtonText(text)) ApplyButtonSettings(text);
            }

            Undo.CollapseUndoOperations(group);
            Debug.Log($"[文字の一括設定] {texts.Count} 個の文字に適用した。");
        }

        /// <summary>ボタンの選択時の動きと色を設定する。動きを変える場合は、色などの設定を引き継いで付け替える。</summary>
        private void ApplyButtonSettings(TextMeshProUGUI text)
        {
            var button = text.GetComponentInParent<Button>(true);
            var highlight = button.GetComponent<ButtonTextHighlight>();

            if (_applyMotion)
            {
                var desired = ResolveMotionType(text);
                if (highlight != null && (desired == null || highlight.GetType() != desired))
                {
                    Undo.DestroyObjectImmediate(highlight);
                    highlight = null;
                }
                if (highlight == null && desired != null)
                {
                    highlight = (ButtonTextHighlight)Undo.AddComponent(button.gameObject, desired);
                    // 付け替えた場合は、今の文字色を選ばれていないときの色として引き継ぐ
                    SetHighlightProperties(highlight, text, text.color, null);
                    // 横スライドにしたボタンは、他の横スライドのボタンとそろえて印も付ける
                    if (highlight is ButtonAnimSlideGlow addedSlide) ApplySelectionMarker(addedSlide, null);
                }
            }

            if (highlight == null) return;

            SetHighlightProperties(highlight, text,
                _applyNormalColor ? _normalColor : (Color?)null,
                _applyHighlightColor ? _highlightColor : (Color?)null);

            if (_applyMarkerColor && highlight is ButtonAnimSlideGlow slide) ApplySelectionMarker(slide, _markerColor);
        }

        /// <summary>
        /// 横スライドのボタンに選択中の印（文字の左の縦線）を割り当て、指定があれば色を変える。
        /// 割り当てが無ければ、子にある印を使うか新しく作る（演出を付け替えても印を作り直さないため）。
        /// </summary>
        private static void ApplySelectionMarker(ButtonAnimSlideGlow slide, Color? color)
        {
            var serialized = new SerializedObject(slide);
            var property = serialized.FindProperty("_selectedMarker");
            var marker = property.objectReferenceValue as Image;
            if (marker == null)
            {
                var existing = slide.transform.Find(GameFlowBuilderAssets.SelectionMarkerName);
                marker = existing != null ? existing.GetComponent<Image>() : null;
                if (marker == null)
                {
                    marker = GameFlowBuilderAssets.CreateSelectionMarker(slide.transform, color ?? GameFlowBuilderAssets.NoteColor);
                    Undo.RegisterCreatedObjectUndo(marker.gameObject, "文字の一括設定");
                }
                property.objectReferenceValue = marker;
                serialized.ApplyModifiedProperties();
            }

            if (!color.HasValue) return;
            Undo.RecordObject(marker, "文字の一括設定");
            marker.color = color.Value;
            PrefabUtility.RecordPrefabInstancePropertyModifications(marker);
        }

        private System.Type ResolveMotionType(TextMeshProUGUI text)
        {
            switch (_motion)
            {
                case MotionChoice.Slide: return typeof(ButtonAnimSlideGlow);
                case MotionChoice.Scale: return typeof(ButtonAnimScaleGlow);
                case MotionChoice.None: return null;
                default:
                    // 中央揃えのボタンを横にずらすと並びの中心が崩れて見えるため、拡大にする
                    return text.horizontalAlignment == HorizontalAlignmentOptions.Center
                        ? typeof(ButtonAnimScaleGlow)
                        : typeof(ButtonAnimSlideGlow);
            }
        }

        private static void SetHighlightProperties(ButtonTextHighlight highlight, TextMeshProUGUI text, Color? normal, Color? selected)
        {
            var serialized = new SerializedObject(highlight);
            serialized.FindProperty("_buttonText").objectReferenceValue = text;
            if (normal.HasValue) serialized.FindProperty("_normalColor").colorValue = normal.Value;
            if (selected.HasValue) serialized.FindProperty("_highlightColor").colorValue = selected.Value;
            serialized.ApplyModifiedProperties();
        }
    }
}
