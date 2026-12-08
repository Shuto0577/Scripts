using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace CaringFailures.EditorTools
{
    /// <summary>
    /// ライトの影設定の読み書き。
    ///
    /// 編集中・プレイ中とも Undo に記録する（プレイ中の Undo 履歴はプレイを止めると消える）。
    /// 編集中はプレハブインスタンスの上書きとしても記録し、シーンを変更扱いにする（プレハブ本体は変わらない）。
    /// プレイ中の変更はプレイを止めると元へ戻る。見比べ専用。
    ///
    /// URP の解像度段階は UniversalAdditionalLightData に getter しか無いため、SerializedObject 経由で書く。
    /// </summary>
    public static class LightShadowStateAccess
    {
        private const string TierPropertyPath = "m_AdditionalLightsShadowResolutionTier";

        public static LightShadowState Read(Light light) => new LightShadowState
        {
            Shadows = light.shadows,
            ResolutionTier = LightShadowCost.GetTier(light),
            Strength = light.shadowStrength,
        };

        public static void Write(Light light, LightShadowState state)
        {
            bool isPlaying = EditorApplication.isPlaying;

            Undo.RecordObject(light, "ライトの影設定を変更");
            light.shadows = state.Shadows;
            light.shadowStrength = state.Strength;
            if (!isPlaying)
            {
                PrefabUtility.RecordPrefabInstancePropertyModifications(light);
                EditorSceneManager.MarkSceneDirty(light.gameObject.scene);
            }

            WriteTier(light, state.ResolutionTier);
        }

        private static void WriteTier(Light light, int tier)
        {
            if (!light.TryGetComponent(out UniversalAdditionalLightData lightData))
            {
                lightData = Undo.AddComponent<UniversalAdditionalLightData>(light.gameObject);
            }

            var serialized = new SerializedObject(lightData);
            SerializedProperty tierProperty = serialized.FindProperty(TierPropertyPath);
            if (tierProperty == null)
            {
                Debug.LogError($"[影設定ツール] {TierPropertyPath} が見つからないため解像度を変更できない。" +
                               "URP の更新で項目名が変わった可能性がある。", light);
                return;
            }

            if (tierProperty.intValue == tier) return;

            tierProperty.intValue = tier;
            serialized.ApplyModifiedProperties();
        }
    }
}
