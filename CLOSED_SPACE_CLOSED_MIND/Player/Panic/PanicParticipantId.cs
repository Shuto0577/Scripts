using System;
using System.IO;
using System.Text;
using UnityEngine;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 遊んだ人を見分けるための ID を、記録のフォルダごとに1つ自動で決めて覚えておく。
    /// 番号を自分で入れてもらうと被ったり間違えたりするので、最初に記録した時に無作為な ID を作ってフォルダに保存し、
    /// 以後の記録（情報ファイル）にも同じ ID を書く。1人1つずつビルドを配る前提で、配ったビルド＝1人になる。
    /// </summary>
    public static class PanicParticipantId
    {
        private const string FileName = "participant_id.txt";

        // 人数（十数人）に対して被らない長さ。16進6桁で約1600万通り
        private const int IdLength = 6;

        /// <summary>フォルダに保存した ID を読む。無ければ作って保存する。保存できなくてもその回の ID は返す。</summary>
        public static string GetOrCreate(string directory)
        {
            string path = Path.Combine(directory, FileName);
            try
            {
                if (File.Exists(path))
                {
                    string saved = File.ReadAllText(path).Trim();
                    if (saved.Length > 0)
                        return saved;
                }
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Debug.LogWarning($"[焦り度ログ] 参加者IDを読めませんでした: {e.Message}");
            }

            string id = Guid.NewGuid().ToString("N").Substring(0, IdLength).ToUpperInvariant();
            try
            {
                File.WriteAllText(path, id, new UTF8Encoding(false));
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Debug.LogWarning($"[焦り度ログ] 参加者IDを保存できませんでした: {e.Message}");
            }
            return id;
        }
    }
}
