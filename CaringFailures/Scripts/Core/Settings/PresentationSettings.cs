using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// 演出のオン・オフ（被弾時に三人称で見せるか・瀕死時の画面の赤み）の保持。
    /// 読む側（PlayerStunReceiver・LowHealthHeartbeat）が使う瞬間に値を見るので、変えた時点から効く。
    ///
    /// 音量と同じく好みの設定なので、セーブデータではなく PlayerPrefs に保存する。どちらも既定はオン（従来の挙動）。
    /// </summary>
    public static class PresentationSettings
    {
        private const string DamageThirdPersonKey = "Presentation.DamageThirdPerson";
        private const string LowHealthVignetteKey = "Presentation.LowHealthVignette";

        /// <summary>選択肢の表示。番号は 0=オフ, 1=オン</summary>
        public static readonly string[] OnOffLabels = { "オフ", "オン" };

        /// <summary>被弾してスタンしたとき、三人称カメラへ切り替えて自分の体を見せるか。</summary>
        public static bool DamageThirdPerson => PlayerPrefs.GetInt(DamageThirdPersonKey, 1) == 1;

        /// <summary>体力が少ないとき（瀕死）、画面の縁を赤くするか。</summary>
        public static bool LowHealthVignette => PlayerPrefs.GetInt(LowHealthVignetteKey, 1) == 1;

        public static void SetDamageThirdPerson(bool enabled) => PlayerPrefs.SetInt(DamageThirdPersonKey, enabled ? 1 : 0);

        public static void SetLowHealthVignette(bool enabled) => PlayerPrefs.SetInt(LowHealthVignetteKey, enabled ? 1 : 0);

        /// <summary>変えた値をファイルへ書き出す。設定画面を閉じるときに呼ぶ。</summary>
        public static void Save() => PlayerPrefs.Save();
    }
}
