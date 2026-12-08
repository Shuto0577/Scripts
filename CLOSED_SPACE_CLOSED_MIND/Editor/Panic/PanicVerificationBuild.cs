using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace CreativeAI.EditorTools
{
    /// <summary>
    /// 焦り度の検証用ステージ（TBoss・クラゲ）だけを入れた「焦り度検証用ビルド」を書き出す。メンバー内で遊んでもらう用。
    /// 焦り度の記録・録画・振り返りは、このビルドにだけ付ける PANIC_VERIFICATION_BUILD で動く（PanicSessionLogger）。
    /// エディターや他のビルドでは検証しない（環境が実際と違いすぎ、ログも溜まるため）。
    /// 開発ビルドにはしない（動きが遅くなり、遊んだ感触や重さの記録が実際と変わるため）。
    /// シーン一覧はここで持ち、共有の Build Settings には触れない。
    /// </summary>
    public static class PanicVerificationBuild
    {
        // 先頭のシーンが起動時のシーンになる。起動用のシーンで、どちらのボスから遊ぶかを無作為に決める。
        private static readonly string[] ScenePaths =
        {
            "Assets/_Project/Scenes/Battle/PanicVerification/PanicVerify_Boot.unity",
            "Assets/_Project/Scenes/Battle/PanicVerification/PanicVerify_TBoss.unity",
            "Assets/_Project/Scenes/Battle/PanicVerification/PanicVerify_Kurage.unity",
        };

        private const string DefaultOutputFolder = "Build_Windows/PanicVerification";

        // 遊ぶ人が目にする名前なので、何を測っているかが分かる言葉（焦り度など）を使わない
        private const string ExecutableName = "PlayTest.exe";

        // 焦り度の記録を動かす印。このビルドの時だけ付ける（共有の Player Settings には足さない）
        private const string VerificationDefine = "PANIC_VERIFICATION_BUILD";

        [MenuItem("Tools/CreativeAI/Build/焦り度検証用ビルドを書き出す")]
        private static void BuildFromMenu()
        {
            foreach (string path in ScenePaths)
            {
                if (AssetDatabase.LoadAssetAtPath<SceneAsset>(path) == null)
                {
                    Debug.LogError($"[PanicVerificationBuild] シーンが見つかりません: {path}");
                    return;
                }
            }

            string folder = EditorUtility.SaveFolderPanel(
                "焦り度検証用ビルドの書き出し先",
                DefaultOutputFolder,
                ""
            );
            if (string.IsNullOrEmpty(folder))
                return;

            Build(Path.Combine(folder, ExecutableName));
        }

        private static void Build(string executablePath)
        {
            var options = new BuildPlayerOptions
            {
                scenes = ScenePaths,
                locationPathName = executablePath,
                target = BuildTarget.StandaloneWindows64,
                targetGroup = BuildTargetGroup.Standalone,
                options = BuildOptions.None,
                extraScriptingDefines = new[] { VerificationDefine },
            };

            BuildSummary summary = BuildPipeline.BuildPlayer(options).summary;
            if (summary.result == BuildResult.Succeeded)
            {
                Debug.Log(
                    $"[PanicVerificationBuild] 書き出しました: {executablePath}({summary.totalSize / (1024 * 1024)} MB)"
                );
                EditorUtility.RevealInFinder(executablePath);
            }
            else
            {
                Debug.LogError(
                    $"[PanicVerificationBuild] 失敗しました: {summary.result}(エラー {summary.totalErrors} 件)"
                );
            }
        }
    }
}
