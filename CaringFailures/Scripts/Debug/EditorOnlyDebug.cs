using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// デバッグ用の画面（世話対象デバッグ F2・デバッグHUD F3・汚れデバッグ F4）を使えるかの判定。
    /// エディタで再生しているときは常に使える。
    /// ビルドでは Scripting Define Symbols に CF_RECORDING がある時だけ使える（撮影用ビルド。RecordingHotkeys と同じ条件）。
    /// 製品版で開けると、パラメータの書き換えや日付の飛ばしができてしまうため、公開用のビルドでは CF_RECORDING を必ず外すこと。
    /// 各デバッグ画面は起動時にこれを見て、使えなければ自分を止める（シーンに置いたままでよい）。
    /// </summary>
    public static class EditorOnlyDebug
    {
#if CF_RECORDING
        public static bool IsAvailable => true;
#else
        public static bool IsAvailable => Application.isEditor;
#endif
    }
}
