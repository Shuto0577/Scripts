using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// 視点の感度（マウス・スティックで視点が回る速さの倍率）の保持。
    ///
    /// 音量と同じく好みの設定なので、セーブデータではなく PlayerPrefs に保存する
    /// （セーブを消したり最初から始めても変わらない）。
    /// </summary>
    public static class LookSensitivitySettings
    {
        private const string PrefsKey = "LookSensitivity";

        public const float Min = 0.2f;
        public const float Max = 3f;
        public const float Default = 1f;

        /// <summary>保存されている倍率。PlayerCameraController が視点の回転量に掛ける。</summary>
        public static float Multiplier => Mathf.Clamp(PlayerPrefs.GetFloat(PrefsKey, Default), Min, Max);

        /// <summary>倍率を変える。ファイルへの書き出しは Save で行う。</summary>
        public static void Set(float multiplier) => PlayerPrefs.SetFloat(PrefsKey, Mathf.Clamp(multiplier, Min, Max));

        /// <summary>変えた倍率をファイルへ書き出す。スライダーを動かすたびに書き出すと重いため、設定画面を閉じるときに呼ぶ。</summary>
        public static void Save() => PlayerPrefs.Save();
    }
}
