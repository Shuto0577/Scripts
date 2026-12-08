using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace CaringFailures.EditorTools
{
    /// <summary>
    /// シーン中のポイント／スポットライトの影設定を、1画面で一覧・変更・見比べるツール。
    ///
    /// ライトごとに階層を開いて Inspector で項目を探す手間を無くすためのもの。
    /// ・Scene ビューと Game ビューの各ライトに一覧と同じ番号と影の状態（色）を表示する。
    ///   Scene ビューの目印をクリックすると一覧のその行へ飛ぶ
    /// ・一覧の行にマウスを乗せると、そのライトと照らす範囲を強調する
    /// ・ボタン1つでライトを選択し、Scene ビューをそのライトへ寄せる
    /// ・影のオン／オフ、種類、解像度、強さをその行で直接変える
    /// ・今の状態をプリセットとして保存し、ボタン1つで切り替えて見比べる
    /// ・プレイ中に切り替えると、実際の見た目と負荷の目安をその場で確認できる（プレイを止めると元に戻る）
    /// </summary>
    public class LightShadowEditorWindow : EditorWindow
    {
        private static readonly string[] TierNames = { "Low", "Medium", "High" };
        private static readonly string[] ShadowTypeNames = { "Hard", "Soft" };
        private static readonly int[] AtlasResolutions = { 256, 512, 1024, 2048, 4096, 8192 };

        /// <summary>一覧の1行の高さ。Scene ビューでクリックしたライトの行までスクロールする位置の計算に使う。</summary>
        private const float RowHeight = 20f;

        private static readonly Color RowHighlightColor = new Color(0.3f, 0.8f, 1f, 0.25f);

        private readonly List<Light> _lights = new List<Light>();
        private readonly Dictionary<Light, string> _paths = new Dictionary<Light, string>();

        /// <summary>一覧と Scene ビューで共通の番号。並べ替えや絞り込みをしても変わらない。</summary>
        private readonly Dictionary<Light, int> _numbers = new Dictionary<Light, int>();

        /// <summary>絞り込み後に一覧へ出しているライト。目印もこれだけ描く。</summary>
        private List<Light> _visibleLights = new List<Light>();

        private LightShadowSceneMarkers _markers;

        /// <summary>目印（Scene / Game ビュー）を描き直す必要があるか。OnGUI の最後にまとめて反映する。</summary>
        private bool _markersDirty = true;
        private Light _hoveredLight;
        private Light _pinnedLight;
        private bool _scrollToPinned;

        /// <summary>影をオフにする直前の種類。オンに戻すとき同じ種類で戻すために覚える。</summary>
        private readonly Dictionary<Light, LightShadows> _lastShadowTypes = new Dictionary<Light, LightShadows>();

        private List<LightShadowPreset> _presets = new List<LightShadowPreset>();
        private LightingFrameStats _frameStats;

        private bool _showShadowedOnly;
        private bool _showUnderSelectionOnly;
        private bool _sortBySceneCameraDistance;
        private Vector2 _scroll;

        [MenuItem("CaringFailures/ライティング/影設定ツール")]
        private static void Open() => GetWindow<LightShadowEditorWindow>("影設定ツール");

        private void OnEnable()
        {
            // 行へマウスを乗せただけで Scene ビューを強調するため、移動イベントを受け取る
            wantsMouseMove = true;

            RefreshLights();
            _presets = LightShadowPresetStore.FindAll();

            _markers = new LightShadowSceneMarkers(
                () => _visibleLights,
                light => _numbers.TryGetValue(light, out int n) ? n : 0);
            _markersDirty = true;
            _markers.LightClicked += HandleMarkerClicked;

            EditorApplication.playModeStateChanged += HandlePlayModeChanged;
            Undo.undoRedoPerformed += HandleUndoRedo;
            if (EditorApplication.isPlaying) StartFrameStats();
        }

        /// <summary>Undo / Redo でライトの設定が戻ったら、一覧と目印を描き直す。</summary>
        private void HandleUndoRedo() => MarkMarkersDirty();

        private void MarkMarkersDirty()
        {
            _markersDirty = true;
            Repaint();
        }

        private void OnDisable()
        {
            EditorApplication.playModeStateChanged -= HandlePlayModeChanged;
            Undo.undoRedoPerformed -= HandleUndoRedo;
            StopFrameStats();

            _markers.LightClicked -= HandleMarkerClicked;
            _markers.Dispose();
            SceneView.RepaintAll();
        }

        private void HandleMarkerClicked(Light light)
        {
            _pinnedLight = light;
            _markers.HighlightedLight = light;
            _scrollToPinned = true;
            Selection.activeGameObject = light.gameObject;
            Focus();
            MarkMarkersDirty();
        }

        private void OnHierarchyChange()
        {
            RefreshLights();
            MarkMarkersDirty();
        }

        private void OnProjectChange() => _presets = LightShadowPresetStore.FindAll();

        // 選択中のライトの行と目印を強調しているため、選択が変わるたびに描き直す
        private void OnSelectionChange() => MarkMarkersDirty();

        // プレイ中は負荷の目安を更新し、ゲーム側で点灯状態が変わったライトの目印も追従させる
        private void OnInspectorUpdate()
        {
            if (EditorApplication.isPlaying) MarkMarkersDirty();
        }

        private void HandlePlayModeChanged(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.EnteredPlayMode) StartFrameStats();
            if (change == PlayModeStateChange.ExitingPlayMode) StopFrameStats();

            // プレイの開始・終了でシーンのオブジェクトが入れ替わるため、覚えた参照を取り直す
            if (change == PlayModeStateChange.EnteredPlayMode || change == PlayModeStateChange.EnteredEditMode)
            {
                _lastShadowTypes.Clear();
                RefreshLights();
                MarkMarkersDirty();
            }
        }

        private void StartFrameStats()
        {
            StopFrameStats();
            _frameStats = new LightingFrameStats();
            _frameStats.Start();
        }

        private void StopFrameStats()
        {
            _frameStats?.Dispose();
            _frameStats = null;
        }

        private void RefreshLights()
        {
            _lights.Clear();
            _paths.Clear();

            foreach (Light light in FindObjectsByType<Light>(FindObjectsInactive.Include))
            {
                if (LightShadowCost.GetSliceCount(light.type) == 0) continue; // 追加ライト（ポイント／スポット）だけ扱う
                _lights.Add(light);
                _paths[light] = LightHierarchyPath.Build(light.transform);
            }

            _lights.Sort((a, b) => string.CompareOrdinal(_paths[a], _paths[b]));

            _numbers.Clear();
            for (int i = 0; i < _lights.Count; i++) _numbers[_lights[i]] = i + 1;
        }

        private void OnGUI()
        {
            var asset = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (asset == null)
            {
                EditorGUILayout.HelpBox("使用中のレンダーパイプラインが URP ではないため使えない。", MessageType.Error);
                return;
            }

            _lights.RemoveAll(light => light == null);

            // マウス移動・ウィンドウ外へ出たときに描き直し、行の強調を追従させる
            if (Event.current.type == EventType.MouseMove || Event.current.type == EventType.MouseLeaveWindow) Repaint();

            if (EditorApplication.isPlaying)
            {
                EditorGUILayout.HelpBox("プレイ中の変更は見比べ用で、プレイを止めると元に戻る（プレイ中も Undo / Redo は使える）。" +
                                        "残したい設定はプリセットに保存し、停止後に「適用」する。", MessageType.Info);
            }

            DrawUndoRedo();
            DrawStatus(asset);
            DrawPresets(asset);

            _visibleLights = FilterLights();
            DrawFilterAndBulk(_visibleLights);
            DrawLightList(_visibleLights);

            // 影の状態・絞り込み・強調が変わったら、Scene / Game ビューの目印へまとめて反映する
            if (GUI.changed) _markersDirty = true;
            if (_markersDirty)
            {
                _markersDirty = false;
                _markers.Refresh();
            }
        }

        private void DrawStatus(UniversalRenderPipelineAsset asset)
        {
            EditorGUILayout.LabelField("状況", EditorStyles.boldLabel);

            using (new EditorGUILayout.HorizontalScope())
            {
                int current = asset.additionalLightsShadowmapResolution;
                int selected = EditorGUILayout.IntPopup("シャドウアトラス解像度", current,
                    System.Array.ConvertAll(AtlasResolutions, r => r.ToString()), AtlasResolutions);
                if (selected != current)
                {
                    Undo.RecordObject(asset, "シャドウアトラス解像度を変更");
                    asset.additionalLightsShadowmapResolution = selected;
                    EditorUtility.SetDirty(asset);
                }
                GUILayout.Label($"（{asset.name}。プロジェクト設定なのでプレイ後も残る）", EditorStyles.miniLabel);
            }

            int shadowedCount = 0;
            foreach (Light light in _lights)
            {
                if (light.shadows != LightShadows.None) shadowedCount++;
            }
            EditorGUILayout.LabelField("影ありのライト（シーン全体）", $"{shadowedCount} / {_lights.Count} 灯");

            // URP が影を割り当てるのはカメラに映るライトだけなので、シーン全体ではなくカメラごとに見積もる
            DrawCameraUsage("Game ビューのカメラ", Camera.main, asset);
            SceneView sceneView = SceneView.lastActiveSceneView;
            DrawCameraUsage("Scene ビューのカメラ", sceneView != null ? sceneView.camera : null, asset);

            if (_frameStats != null) DrawFrameStats();
            else EditorGUILayout.LabelField("負荷の目安", "プレイ中に表示");

            if (GUILayout.Button("Profiler を開く（正確な負荷を見る）", GUILayout.Width(240)))
            {
                GetWindow<ProfilerWindow>();
            }

            EditorGUILayout.Space();
        }

        /// <summary>
        /// そのカメラに映るライトの影が、URP の2つの上限に対してどうなるかを表示する。
        /// ・影の枚数の上限（超えた分の影は消える）
        /// ・アトラスの広さ（超えると全部の影の解像度が 1/2, 1/4… に下がる）
        /// </summary>
        private void DrawCameraUsage(string label, Camera camera, UniversalRenderPipelineAsset asset)
        {
            if (camera == null)
            {
                EditorGUILayout.LabelField(label, "カメラが見つからない");
                return;
            }

            LightShadowCost.Usage usage = LightShadowCost.EstimateVisibleUsage(asset, _lights, camera);
            int atlasResolution = asset.additionalLightsShadowmapResolution;
            int maxSlices = UniversalRenderPipeline.maxVisibleAdditionalLights;
            int scaleFactor = LightShadowCost.EstimateScaleFactor(usage.Texels, atlasResolution);
            double atlasPercent = (double)usage.Texels / ((long)atlasResolution * atlasResolution) * 100.0;

            string result = usage.SliceCount > maxSlices ? $"上限超え：{usage.SliceCount - maxSlices} 枚の影が消える"
                : scaleFactor > 1 ? $"影の解像度が 1/{scaleFactor} に下がる"
                : "問題なし";

            EditorGUILayout.LabelField(label,
                $"影あり {usage.LightCount} 灯 / 影 {usage.SliceCount} 枚（上限 {maxSlices}）/ アトラス {atlasPercent:F0}% → {result}");
        }

        /// <summary>Unity の Undo / Redo をツールから直接実行する。</summary>
        private void DrawUndoRedo()
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Undo（元に戻す）")) Undo.PerformUndo();
                if (GUILayout.Button("Redo（やり直す）")) Undo.PerformRedo();
            }
            EditorGUILayout.Space();
        }

        private void DrawFrameStats()
        {
            string main = _frameStats.TryGetMainThreadMs(out double mainMs) ? $"{mainMs:F2} ms" : "取得不可";
            string render = _frameStats.TryGetRenderThreadMs(out double renderMs) ? $"{renderMs:F2} ms" : "取得不可";
            string casters = _frameStats.TryGetShadowCasters(out double count) ? $"{count:F0}" : "取得不可";

            EditorGUILayout.LabelField("負荷の目安（30フレーム平均・エディタ込み）",
                $"メイン {main} / レンダー {render} / 影を落とす物体 {casters}");
        }

        private void DrawPresets(UniversalRenderPipelineAsset asset)
        {
            EditorGUILayout.LabelField("プリセット", EditorStyles.boldLabel);

            // 削除されたプリセットは OnProjectChange で一覧から消えるまで null として残るため飛ばす
            foreach (LightShadowPreset preset in _presets)
            {
                if (preset == null) continue;

                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button(preset.name, EditorStyles.label)) EditorGUIUtility.PingObject(preset);

                    if (GUILayout.Button("適用", GUILayout.Width(60)))
                    {
                        WarnIfOtherScene(preset);
                        LightShadowPresetStore.Apply(preset, asset);
                    }

                    using (new EditorGUI.DisabledScope(EditorApplication.isPlaying))
                    {
                        if (GUILayout.Button(new GUIContent("上書き", "今のシーンの状態でこのプリセットを上書きする"), GUILayout.Width(60))
                            && EditorUtility.DisplayDialog("上書き確認", $"「{preset.name}」を今の状態で上書きする？", "上書き", "やめる"))
                        {
                            LightShadowPresetStore.Overwrite(preset, _lights, asset);
                        }
                    }
                }
            }

            if (GUILayout.Button("今の状態を新しいプリセットとして保存"))
            {
                LightShadowPreset created = LightShadowPresetStore.CreateFromScene(_lights, asset);
                if (created != null) _presets = LightShadowPresetStore.FindAll();
            }

            EditorGUILayout.Space();
        }

        private static void WarnIfOtherScene(LightShadowPreset preset)
        {
            string activeScene = SceneManager.GetActiveScene().name;
            if (!string.IsNullOrEmpty(preset.SceneName) && preset.SceneName != activeScene)
            {
                Debug.LogWarning($"[影設定ツール] プリセット「{preset.name}」は {preset.SceneName} で作ったもの。" +
                                 $"今のシーン（{activeScene}）では一致したライトにだけ適用する。", preset);
            }
        }

        private List<Light> FilterLights()
        {
            var result = new List<Light>();
            Transform[] selected = _showUnderSelectionOnly ? Selection.transforms : null;

            foreach (Light light in _lights)
            {
                if (_showShadowedOnly && light.shadows == LightShadows.None) continue;
                if (selected != null && !IsUnderAny(light.transform, selected)) continue;
                result.Add(light);
            }

            SceneView sceneView = SceneView.lastActiveSceneView;
            if (_sortBySceneCameraDistance && sceneView != null)
            {
                Vector3 cameraPosition = sceneView.camera.transform.position;
                result.Sort((a, b) => (a.transform.position - cameraPosition).sqrMagnitude
                    .CompareTo((b.transform.position - cameraPosition).sqrMagnitude));
            }
            return result;
        }

        private static bool IsUnderAny(Transform transform, Transform[] roots)
        {
            foreach (Transform root in roots)
            {
                if (transform == root || transform.IsChildOf(root)) return true;
            }
            return false;
        }

        private void DrawFilterAndBulk(List<Light> visibleLights)
        {
            EditorGUILayout.LabelField("ライト", EditorStyles.boldLabel);

            using (new EditorGUILayout.HorizontalScope())
            {
                _markers.IsVisible = EditorGUILayout.ToggleLeft("Scene ビューに目印", _markers.IsVisible, GUILayout.Width(130));
                _markers.ShowLabels = EditorGUILayout.ToggleLeft("番号と状態を表示", _markers.ShowLabels, GUILayout.Width(120));
                GUILayout.FlexibleSpace();
                DrawLegend();
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                _showShadowedOnly = EditorGUILayout.ToggleLeft("影ありだけ", _showShadowedOnly, GUILayout.Width(100));
                _showUnderSelectionOnly = EditorGUILayout.ToggleLeft("Hierarchy で選択中の配下だけ", _showUnderSelectionOnly, GUILayout.Width(190));
                _sortBySceneCameraDistance = EditorGUILayout.ToggleLeft("Scene ビューのカメラに近い順", _sortBySceneCameraDistance);
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Label($"表示中の {visibleLights.Count} 灯をまとめて：", GUILayout.Width(170));
                if (GUILayout.Button("影オン")) ForEachWithUndo(visibleLights, "影をオン", light => SetShadowEnabled(light, true));
                if (GUILayout.Button("影オフ")) ForEachWithUndo(visibleLights, "影をオフ", light => SetShadowEnabled(light, false));
                if (GUILayout.Button("Hard")) ForEachWithUndo(visibleLights, "影を Hard に", light => SetShadowType(light, LightShadows.Hard));
                if (GUILayout.Button("Soft")) ForEachWithUndo(visibleLights, "影を Soft に", light => SetShadowType(light, LightShadows.Soft));
                for (int tier = 0; tier < TierNames.Length; tier++)
                {
                    int capturedTier = tier;
                    if (GUILayout.Button(TierNames[tier]))
                    {
                        ForEachWithUndo(visibleLights, $"解像度を {TierNames[tier]} に", light => SetTier(light, capturedTier));
                    }
                }
                if (GUILayout.Button("全部選択")) Selection.objects = visibleLights.ConvertAll(l => (Object)l.gameObject).ToArray();
            }
        }

        private static void DrawLegend()
        {
            DrawLegendItem("Soft", LightShadowSceneMarkers.GetStateColor(LightShadows.Soft));
            DrawLegendItem("Hard", LightShadowSceneMarkers.GetStateColor(LightShadows.Hard));
            DrawLegendItem("影なし", LightShadowSceneMarkers.GetStateColor(LightShadows.None));
        }

        private static void DrawLegendItem(string label, Color color)
        {
            Rect swatch = GUILayoutUtility.GetRect(10, 10, GUILayout.Width(10), GUILayout.Height(10));
            swatch.y += 4;
            EditorGUI.DrawRect(swatch, color);
            GUILayout.Label(label, GUILayout.Width(label.Length * 12 + 6));
        }

        private void DrawLightList(List<Light> visibleLights)
        {
            if (_scrollToPinned && Event.current.type == EventType.Layout)
            {
                int rowIndex = visibleLights.IndexOf(_pinnedLight);
                if (rowIndex >= 0) _scroll.y = rowIndex * RowHeight;
                _scrollToPinned = false;
            }

            DrawListHeader();
            _scroll = EditorGUILayout.BeginScrollView(_scroll);

            Light hovered = null;
            foreach (Light light in visibleLights)
            {
                Rect row = EditorGUILayout.BeginHorizontal(GUILayout.Height(RowHeight));

                bool isHighlighted = light == _pinnedLight || Selection.Contains(light.gameObject);
                if (isHighlighted && Event.current.type == EventType.Repaint) EditorGUI.DrawRect(row, RowHighlightColor);
                if (row.Contains(Event.current.mousePosition)) hovered = light;

                DrawLightRow(light);

                EditorGUILayout.EndHorizontal();
            }

            EditorGUILayout.EndScrollView();

            UpdateHoveredLight(hovered);
        }

        /// <summary>一覧の列名。幅は DrawLightRow / DrawShadowControls の各列と揃えてある。</summary>
        private static void DrawListHeader()
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Label("", GUILayout.Width(40));
                GUILayout.Label("番号", EditorStyles.miniBoldLabel, GUILayout.Width(36));
                GUILayout.Label("名前（マウスを乗せると階層）", EditorStyles.miniBoldLabel, GUILayout.MinWidth(100));
                GUILayout.Label("種類", EditorStyles.miniBoldLabel, GUILayout.Width(36));
                GUILayout.Label("影", EditorStyles.miniBoldLabel, GUILayout.Width(36));
                GUILayout.Label("影の種類", EditorStyles.miniBoldLabel, GUILayout.Width(52));
                GUILayout.Label("解像度", EditorStyles.miniBoldLabel, GUILayout.Width(64));
                GUILayout.Label(new GUIContent("影の濃さ", "Shadow Strength。0で影が見えず、1で最も濃い"),
                    EditorStyles.miniBoldLabel, GUILayout.Width(104));
            }
        }

        private void DrawLightRow(Light light)
        {
            if (GUILayout.Button(new GUIContent("選択", "選択して Scene ビューをこのライトへ寄せる"), GUILayout.Width(40)))
            {
                _pinnedLight = light;
                FocusLight(light);
            }

            // 番号は Scene ビューの目印と同じ。色も影の状態に合わせ、Scene ビューと対応が取れるようにする
            var numberStyle = new GUIStyle(EditorStyles.boldLabel) { normal = { textColor = LightShadowSceneMarkers.GetStateColor(light.shadows) } };
            GUILayout.Label($"#{_numbers[light]}", numberStyle, GUILayout.Width(36));

            EditorGUILayout.LabelField(new GUIContent(light.name, _paths[light]), GUILayout.MinWidth(100));
            GUILayout.Label(light.type == LightType.Point ? "Point" : "Spot", GUILayout.Width(36));

            DrawShadowControls(light);
        }

        /// <summary>
        /// マウスを乗せている行のライトを Scene ビューで強調する。行から外れたら、固定中（クリック・選択ボタン）のライトに戻す。
        /// 描画イベント以外ではマウス位置と行の位置が揃わないため、Repaint のときだけ判定する。
        /// </summary>
        private void UpdateHoveredLight(Light hovered)
        {
            if (Event.current.type != EventType.Repaint) return;
            if (mouseOverWindow != this) hovered = null;
            if (hovered == _hoveredLight) return;

            _hoveredLight = hovered;
            _markers.HighlightedLight = hovered != null ? hovered : _pinnedLight;
            _markersDirty = true; // この OnGUI の最後で目印へ反映される
        }

        private void DrawShadowControls(Light light)
        {
            bool isOn = light.shadows != LightShadows.None;
            bool newIsOn = GUILayout.Toggle(isOn, "影", GUILayout.Width(36));
            if (newIsOn != isOn) SetShadowEnabled(light, newIsOn);

            using (new EditorGUI.DisabledScope(!isOn))
            {
                LightShadowState state = LightShadowStateAccess.Read(light);

                int typeIndex = state.Shadows == LightShadows.Hard ? 0 : 1;
                int newTypeIndex = EditorGUILayout.Popup(typeIndex, ShadowTypeNames, GUILayout.Width(52));

                int tier = Mathf.Clamp(state.ResolutionTier, 0, TierNames.Length - 1);
                int newTier = EditorGUILayout.Popup(tier, TierNames, GUILayout.Width(64));

                float newStrength = GUILayout.HorizontalSlider(state.Strength, 0f, 1f, GUILayout.Width(70));
                GUILayout.Label(state.Strength.ToString("F2"), GUILayout.Width(30));

                if (isOn && (newTypeIndex != typeIndex || newTier != tier || !Mathf.Approximately(newStrength, state.Strength)))
                {
                    state.Shadows = newTypeIndex == 0 ? LightShadows.Hard : LightShadows.Soft;
                    state.ResolutionTier = newTier;
                    state.Strength = newStrength;
                    LightShadowStateAccess.Write(light, state);
                }
            }
        }

        private void SetShadowEnabled(Light light, bool isOn)
        {
            LightShadowState state = LightShadowStateAccess.Read(light);
            if ((state.Shadows != LightShadows.None) == isOn) return;

            if (isOn)
            {
                // 以前の種類が分からないライトはソフト影にする（URP のライトを新規作成したときの既定と同じ）
                state.Shadows = _lastShadowTypes.TryGetValue(light, out LightShadows last) ? last : LightShadows.Soft;
            }
            else
            {
                _lastShadowTypes[light] = state.Shadows;
                state.Shadows = LightShadows.None;
            }

            LightShadowStateAccess.Write(light, state);
        }

        /// <summary>影の種類（Hard / Soft）を変える。影なしのライトは影なしのまま（一括変更で勝手に影を付けないため）。</summary>
        private static void SetShadowType(Light light, LightShadows type)
        {
            LightShadowState state = LightShadowStateAccess.Read(light);
            if (state.Shadows == LightShadows.None || state.Shadows == type) return;

            state.Shadows = type;
            LightShadowStateAccess.Write(light, state);
        }

        private static void SetTier(Light light, int tier)
        {
            LightShadowState state = LightShadowStateAccess.Read(light);
            state.ResolutionTier = tier;
            LightShadowStateAccess.Write(light, state);
        }

        private static void ForEachWithUndo(List<Light> lights, string undoName, System.Action<Light> action)
        {
            // 直前の別操作と同じ Undo にまとめられないよう、新しいまとまりを始める
            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName(undoName);
            foreach (Light light in lights) action(light);
            Undo.CollapseUndoOperations(group);
        }

        private static void FocusLight(Light light)
        {
            Selection.activeGameObject = light.gameObject;
            EditorGUIUtility.PingObject(light.gameObject);
            if (SceneView.lastActiveSceneView != null) SceneView.lastActiveSceneView.FrameSelected();
        }
    }
}
