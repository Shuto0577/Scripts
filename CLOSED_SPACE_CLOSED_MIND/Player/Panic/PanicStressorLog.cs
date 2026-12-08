using System;
using UnityEngine;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 焦らせる演出（検証用シーンだけに置く）が、焦り度の記録へ出来事を伝える入口。
    /// 演出の側がログの仕組みを知らず、ログの側も演出の仕組みを知らなくて済むよう、静的なイベントでつなぐ。
    /// 記録しないビルドやエディターでは、誰も購読しないので何も起きない。
    /// </summary>
    public static class PanicStressorLog
    {
        /// <summary>演出の段階が変わった（CSV の stressor 行に書く内容）。</summary>
        public static event Action<string> Marked;

        /// <summary>今の瞬間を、振り返りで必ず見せる場面にしてほしい（演出の最中の場面）。</summary>
        public static event Action ReviewMomentRequested;

        // ドメインリロードを切った再生でも、前回の購読が残らないようにする
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetState()
        {
            Marked = null;
            ReviewMomentRequested = null;
        }

        /// <summary>演出の段階が変わったことを記録へ伝える。</summary>
        public static void Mark(string detail) => Marked?.Invoke(detail);

        /// <summary>今の瞬間を、振り返りの場面に加えるよう伝える。</summary>
        public static void RequestReviewMoment() => ReviewMomentRequested?.Invoke();
    }
}
