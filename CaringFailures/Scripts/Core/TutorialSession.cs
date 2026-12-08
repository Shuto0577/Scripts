using System.Collections.Generic;
using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// 今回のプレイでチュートリアルを行うか。タイトルの「はじめから」で選び、「続きから」では行わない。
    ///
    /// 準備中の操作の案内は1日目だけ（1日目にゲームオーバーになってやり直した場合も、その1日目では行う）。
    /// 出来事の説明（ゴミ・空腹など）は、1日目に起きなかった物があるので、日をまたいでも
    /// 「まだ出していない説明は、初めて起きたときに1回だけ出す」。どれを出したかはここで覚えておく。
    /// セーブには残さない（続きからはチュートリアル無しで始めるため）。
    /// </summary>
    public static class TutorialSession
    {
        private static bool _requested;
        private static readonly HashSet<string> ShownHints = new HashSet<string>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            _requested = false;
            ShownHints.Clear();
        }

        /// <summary>このプレイでチュートリアルを行うと選んだか（何日目でも）。出来事の説明はこれを見る。</summary>
        public static bool IsRequested => _requested;

        /// <summary>準備中の操作の案内を出すか（1日目だけ）。</summary>
        public static bool IsActive => _requested && DayCycle.Instance != null && DayCycle.Instance.CurrentDay == 1;

        /// <summary>新しく始めるプレイでチュートリアルを行うかを決める。出した説明の記録も消す。</summary>
        public static void SetRequested(bool requested)
        {
            _requested = requested;
            ShownHints.Clear();
        }

        /// <summary>その説明をまだ出していなければ、出したことにして true を返す（説明は1プレイで1回だけ）。</summary>
        public static bool TryMarkHintShown(string hintId) => _requested && ShownHints.Add(hintId);

        /// <summary>その説明をもう出したか。</summary>
        public static bool IsHintShown(string hintId) => ShownHints.Contains(hintId);
    }
}
