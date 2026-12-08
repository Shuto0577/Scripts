using System;
using System.IO;
using System.Text;
using UnityEngine;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 焦り度ログ（PanicSessionLogger）の保存先を決める。
    ///
    /// エディター … プロジェクト直下の Logs/Panic（git 管理外）
    /// ビルド     … 実行ファイルと同じフォルダの PlayLogs。テストする人がフォルダごと送れるようにするため。
    ///              書き込めない場所（Program Files など）に置かれた時だけ persistentDataPath/PlayLogs に切り替える。
    /// フォルダ名・ファイル名・説明文は遊ぶ人が目にするので、何を測っているかが分かる言葉（焦り度など）を使わない。
    /// </summary>
    public static class PanicLogLocation
    {
        private const string BuildFolderName = "PlayLogs";
        private const string GuideFileName = "ログの送り方.txt";

        /// <summary>保存先のフォルダを決めて作る。どこにも書き込めなければ null。</summary>
        public static string PrepareDirectory()
        {
#if UNITY_EDITOR
            string directory = Path.GetFullPath(
                Path.Combine(Application.dataPath, "..", "Logs", "Panic")
            );
            return CanWrite(directory) ? directory : null;
#else
            // Windows のビルドでは dataPath が「実行ファイルのフォルダ/<名前>_Data」になるので、その親が実行ファイルのフォルダ
            string besideExecutable = Path.Combine(
                Path.GetDirectoryName(Application.dataPath),
                BuildFolderName
            );
            if (CanWrite(besideExecutable))
                return besideExecutable;

            string fallback = Path.Combine(Application.persistentDataPath, BuildFolderName);
            return CanWrite(fallback) ? fallback : null;
#endif
        }

        /// <summary>保存先のフォルダに、テストする人向けの送り方の説明を置く（既にあれば書き直さない）。</summary>
        public static void WriteGuide(string directory)
        {
            string path = Path.Combine(directory, GuideFileName);
            if (File.Exists(path))
                return;

            const string guide =
                "プレイ記録の送り方\r\n"
                + "\r\n"
                + "1. ゲームを終了してください（終了すると最後まで書き込まれます）。\r\n"
                + "2. このフォルダ（PlayLogs）を丸ごと、案内された共有ドライブの自分用のフォルダへアップロードしてください。\r\n"
                + "\r\n"
                + "中身:\r\n"
                + "  play_日付_時刻.csv など … 遊んでいる間の記録\r\n"
                + "  play_日付_時刻_frames   … 戦闘中の画面（小さな画像の連番）\r\n";

            try
            {
                File.WriteAllText(path, guide, new UTF8Encoding(true));
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                // 説明が置けなくても記録自体はできるので、警告だけにする
                Debug.LogWarning(
                    $"[焦り度ログ] 送り方の説明を書けませんでした: {path}\n{e.Message}"
                );
            }
        }

        // フォルダを作り、実際に書き込めるかを試す（作れても書き込みだけ禁止されている場所があるため）
        private static bool CanWrite(string directory)
        {
            try
            {
                Directory.CreateDirectory(directory);
                string probe = Path.Combine(directory, ".write_test");
                File.WriteAllText(probe, string.Empty);
                File.Delete(probe);
                return true;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Debug.LogWarning($"[焦り度ログ] ここには保存できません: {directory}\n{e.Message}");
                return false;
            }
        }
    }
}
