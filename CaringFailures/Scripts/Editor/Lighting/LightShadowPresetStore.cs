using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace CaringFailures.EditorTools
{
    /// <summary>
    /// 影設定プリセット（LightShadowPreset）の作成・上書き・適用。
    /// ウィンドウの見た目とは分け、保存形式と適用手順だけをここに置く。
    /// </summary>
    public static class LightShadowPresetStore
    {
        private const string DefaultFolder = "Assets/_Caring Failures/Data/LightShadowPresets";

        public static List<LightShadowPreset> FindAll()
        {
            var presets = new List<LightShadowPreset>();
            foreach (string guid in AssetDatabase.FindAssets($"t:{nameof(LightShadowPreset)}"))
            {
                var preset = AssetDatabase.LoadAssetAtPath<LightShadowPreset>(AssetDatabase.GUIDToAssetPath(guid));
                if (preset != null) presets.Add(preset);
            }
            presets.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
            return presets;
        }

        /// <summary>現在のシーンの状態を新しいプリセットとして保存する。キャンセルされたら null。</summary>
        public static LightShadowPreset CreateFromScene(IReadOnlyList<Light> lights, UniversalRenderPipelineAsset asset)
        {
            EnsureFolder(DefaultFolder);

            string path = EditorUtility.SaveFilePanelInProject(
                "影設定プリセットを保存", "LightShadowPreset", "asset", "プリセット名を入力", DefaultFolder);
            if (string.IsNullOrEmpty(path)) return null;

            var preset = ScriptableObject.CreateInstance<LightShadowPreset>();
            Capture(preset, lights, asset);
            AssetDatabase.CreateAsset(preset, path);
            AssetDatabase.SaveAssets();
            return preset;
        }

        /// <summary>既存のプリセットを現在のシーンの状態で上書きする。</summary>
        public static void Overwrite(LightShadowPreset preset, IReadOnlyList<Light> lights, UniversalRenderPipelineAsset asset)
        {
            Undo.RecordObject(preset, "影設定プリセットを上書き");
            Capture(preset, lights, asset);
            EditorUtility.SetDirty(preset);
            AssetDatabase.SaveAssets();
        }

        /// <summary>
        /// プリセットをシーンへ適用する。編集中は Undo 付きでシーンへ書き込み、プレイ中は見比べ用に一時的に書き換える。
        /// </summary>
        /// <returns>シーンで見つからなかったライトの数（ライトの削除・改名で起きる）</returns>
        public static int Apply(LightShadowPreset preset, UniversalRenderPipelineAsset asset)
        {
            // 直前の別操作と同じ Undo にまとめられないよう、新しいまとまりを始める
            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName($"影設定プリセット「{preset.name}」を適用");

            int missingCount = 0;
            foreach (LightShadowPreset.Entry entry in preset.Entries)
            {
                Light light = LightHierarchyPath.Resolve(entry.LightPath);
                if (light == null)
                {
                    missingCount++;
                    continue;
                }
                LightShadowStateAccess.Write(light, entry.State);
            }

            if (preset.AtlasResolution > 0 && asset.additionalLightsShadowmapResolution != preset.AtlasResolution)
            {
                Undo.RecordObject(asset, "シャドウアトラス解像度を変更");
                asset.additionalLightsShadowmapResolution = preset.AtlasResolution;
                EditorUtility.SetDirty(asset);
            }

            Undo.CollapseUndoOperations(group);

            if (missingCount > 0)
            {
                Debug.LogWarning($"[影設定ツール] プリセット「{preset.name}」のうち {missingCount} 灯がシーンに見つからなかった" +
                                 "（ライトの削除・改名・階層移動で起きる）。そのライトは変更していない。", preset);
            }
            return missingCount;
        }

        /// <summary>AssetDatabase 経由でフォルダを作る。直接作ると、インポートされるまで保存ダイアログに出てこない。</summary>
        private static void EnsureFolder(string folder)
        {
            if (AssetDatabase.IsValidFolder(folder)) return;

            string parent = Path.GetDirectoryName(folder).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
        }

        private static void Capture(LightShadowPreset preset, IReadOnlyList<Light> lights, UniversalRenderPipelineAsset asset)
        {
            preset.SceneName = SceneManager.GetActiveScene().name;
            preset.AtlasResolution = asset.additionalLightsShadowmapResolution;
            preset.Entries.Clear();

            foreach (Light light in lights)
            {
                preset.Entries.Add(new LightShadowPreset.Entry
                {
                    LightPath = LightHierarchyPath.Build(light.transform),
                    State = LightShadowStateAccess.Read(light),
                });
            }
        }
    }
}
