using System.Collections.Generic;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 焦り度ログの情報ファイル（*_info.txt）に書き足す項目。検証用ステージの配置のシードなど、
    /// ログを取る側（<see cref="PanicSessionLogger"/>）が知らない情報を、ログ側に依存させずに渡すために静的に持つ。
    /// 書いた側がシーンから消える時に <see cref="Remove"/> で消す（別のシーンの記録に残らないように）。
    /// </summary>
    public static class PanicSessionNotes
    {
        private static readonly Dictionary<string, string> Notes = new Dictionary<string, string>();

        /// <summary>書き足す項目（項目名 → 値）。</summary>
        public static IReadOnlyDictionary<string, string> All => Notes;

        public static void Set(string key, string value) => Notes[key] = value;

        public static void Remove(string key) => Notes.Remove(key);
    }
}
