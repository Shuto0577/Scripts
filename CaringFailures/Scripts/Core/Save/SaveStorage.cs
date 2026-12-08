using System;
using System.IO;
using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// セーブファイルの読み書きと削除だけを担当する。何を保存するかは SaveCoordinator が決める。
    /// セーブは化け物ごとに1つ持つ（化け物ごとに別々にプレイを進められるようにするため）。
    ///
    /// 書き込み中に強制終了されると、ファイルが途中までしか書かれず読めなくなる。
    /// 一時ファイルへ書き切ってから差し替えることで、壊れたセーブが残らないようにする。
    /// </summary>
    public static class SaveStorage
    {
        private static string FilePath(string speciesId)
            => Path.Combine(Application.persistentDataPath, $"save_{speciesId}.json");

        private static string TempFilePath(string speciesId) => FilePath(speciesId) + ".tmp";

        public static bool Exists(string speciesId) => !string.IsNullOrEmpty(speciesId) && File.Exists(FilePath(speciesId));

        public static void Write(SaveData data)
        {
            string path = FilePath(data.SpeciesId);
            string tempPath = TempFilePath(data.SpeciesId);
            try
            {
                File.WriteAllText(tempPath, JsonUtility.ToJson(data, true));
                if (File.Exists(path)) File.Delete(path);
                File.Move(tempPath, path);
            }
            catch (Exception e)
            {
                Debug.LogError($"[Save] セーブファイルを書き込めなかった: {path}\n{e}");
            }
        }

        /// <summary>セーブを読む。無い・壊れている・形式が古い場合は false。</summary>
        public static bool TryRead(string speciesId, out SaveData data)
        {
            data = null;
            if (!Exists(speciesId)) return false;

            string path = FilePath(speciesId);
            try
            {
                data = JsonUtility.FromJson<SaveData>(File.ReadAllText(path));
            }
            catch (Exception e)
            {
                Debug.LogError($"[Save] セーブファイルを読めなかった: {path}\n{e}");
                return false;
            }

            if (data == null || data.Version != SaveData.CurrentVersion)
            {
                Debug.LogError($"[Save] セーブファイルの形式が現在のバージョン（{SaveData.CurrentVersion}）と違うため読み込まない: {path}");
                data = null;
                return false;
            }
            return true;
        }

        public static void Delete(string speciesId)
        {
            if (string.IsNullOrEmpty(speciesId)) return;

            string path = FilePath(speciesId);
            try
            {
                if (File.Exists(path)) File.Delete(path);
                if (File.Exists(TempFilePath(speciesId))) File.Delete(TempFilePath(speciesId));
            }
            catch (Exception e)
            {
                Debug.LogError($"[Save] セーブファイルを削除できなかった: {path}\n{e}");
            }
        }
    }
}
