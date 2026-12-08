using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using Debug = UnityEngine.Debug;

namespace CreativeAI.EditorTools
{
    /// <summary>
    /// テストする人から届いた焦り度ログの録画（「&lt;ログ名&gt;_frames」フォルダの連番 JPEG）を、
    /// ffmpeg で1本の動画（「&lt;ログ名&gt;.mp4」）にまとめる。どういうプレイをしていたかを後から見返すため。
    /// ffmpeg は、このメニューを使う PC にだけ入っていればよい（PATH から探す。テストする人の PC には要らない）。
    ///
    /// 録画は重さに応じてコマ数が変わり、交戦していない間は撮らないので、コマの時刻（frames.csv）から
    /// 1コマずつ表示時間を決める。交戦の切れ目のように間が長く空いたところは、短く詰めて見せる。
    /// </summary>
    public static class PanicFrameVideoMenu
    {
        private const string FramesFolderSuffix = "_frames";
        private const string FrameListName = "frames.csv";
        private const string ConcatListName = "ffmpeg_list.txt";

        // 1コマを表示する最長の時間（秒）。交戦の切れ目などで、同じ画面が長く止まらないように
        private const float MaxFrameSeconds = 0.5f;

        [MenuItem("Tools/CreativeAI/焦り度/録画を動画にまとめる…")]
        private static void ConvertFromMenu()
        {
            string folder = EditorUtility.OpenFolderPanel(
                "焦り度ログのフォルダを選ぶ（中の録画をすべて動画にする）",
                string.Empty,
                string.Empty
            );
            if (string.IsNullOrEmpty(folder))
                return;

            string[] frameFolders = Directory
                .GetDirectories(folder, "*" + FramesFolderSuffix, SearchOption.AllDirectories)
                .Where(d => File.Exists(Path.Combine(d, FrameListName)))
                .OrderBy(d => d)
                .ToArray();
            if (frameFolders.Length == 0)
            {
                EditorUtility.DisplayDialog(
                    "録画を動画にまとめる",
                    $"{folder} に録画（*{FramesFolderSuffix} フォルダ）がありません。",
                    "OK"
                );
                return;
            }

            int converted = 0;
            try
            {
                for (int i = 0; i < frameFolders.Length; i++)
                {
                    string frameFolder = frameFolders[i];
                    EditorUtility.DisplayProgressBar(
                        "録画を動画にまとめる",
                        Path.GetFileName(frameFolder),
                        (float)i / frameFolders.Length
                    );
                    if (!Convert(frameFolder))
                        return;
                    converted++;
                }
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }

            Debug.Log($"[焦り度ログ] 録画を {converted} 本の動画にまとめました: {folder}");
            EditorUtility.RevealInFinder(folder);
        }

        /// <summary>1つの録画を動画にする。ffmpeg が無いなど、続けても無駄な失敗なら false。</summary>
        private static bool Convert(string frameFolder)
        {
            string listPath = Path.Combine(frameFolder, ConcatListName);
            if (!WriteConcatList(frameFolder, listPath))
            {
                Debug.LogWarning($"[焦り度ログ] コマが無いため飛ばしました: {frameFolder}");
                return true;
            }

            string baseName = Path.GetFileName(frameFolder);
            baseName = baseName.Substring(0, baseName.Length - FramesFolderSuffix.Length);
            string outputPath = Path.Combine(Path.GetDirectoryName(frameFolder), baseName + ".mp4");

            var startInfo = new ProcessStartInfo
            {
                FileName = "ffmpeg",
                Arguments =
                    $"-y -loglevel error -f concat -safe 0 -i \"{listPath}\" "
                    + $"-fps_mode vfr -c:v libx264 -pix_fmt yuv420p \"{outputPath}\"",
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardError = true,
            };

            try
            {
                using Process process = Process.Start(startInfo);
                string errors = process.StandardError.ReadToEnd();
                process.WaitForExit();
                if (process.ExitCode != 0)
                    Debug.LogError($"[焦り度ログ] 動画にできませんでした: {frameFolder}\n{errors}");
                return true;
            }
            catch (Win32Exception)
            {
                EditorUtility.DisplayDialog(
                    "録画を動画にまとめる",
                    "ffmpeg が見つかりません。ffmpeg を入れて、PATH から呼べるようにしてください。",
                    "OK"
                );
                return false;
            }
        }

        // ffmpeg の concat 形式で、コマごとの表示時間を並べる。コマが無ければ false
        private static bool WriteConcatList(string frameFolder, string listPath)
        {
            var frames = new List<(string File, float Time)>();
            foreach (
                string line in File.ReadLines(Path.Combine(frameFolder, FrameListName)).Skip(1)
            )
            {
                string[] cells = line.Split(',');
                if (cells.Length < 3)
                    continue;
                string file = cells[2];
                if (!File.Exists(Path.Combine(frameFolder, file)))
                    continue;
                if (
                    float.TryParse(
                        cells[1],
                        NumberStyles.Float,
                        CultureInfo.InvariantCulture,
                        out float time
                    )
                )
                    frames.Add((file, time));
            }
            if (frames.Count == 0)
                return false;

            var list = new StringBuilder("ffconcat version 1.0\n");
            for (int i = 0; i < frames.Count; i++)
            {
                list.Append("file '").Append(frames[i].File).Append("'\n");
                float seconds =
                    i + 1 < frames.Count
                        ? Math.Min(frames[i + 1].Time - frames[i].Time, MaxFrameSeconds)
                        : MaxFrameSeconds;
                list.Append("duration ")
                    .Append(
                        Math.Max(seconds, 0.01f).ToString("0.###", CultureInfo.InvariantCulture)
                    )
                    .Append('\n');
            }
            // concat 形式では最後のコマの表示時間が無視されるため、最後のコマをもう一度並べる
            list.Append("file '").Append(frames[^1].File).Append("'\n");

            File.WriteAllText(listPath, list.ToString(), new UTF8Encoding(false));
            return true;
        }
    }
}
