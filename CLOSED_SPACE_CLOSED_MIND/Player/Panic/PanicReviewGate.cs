using System;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 1戦ごとの振り返り（<see cref="PanicFightReview"/>）を、シーンを離れる側から待たせるための窓口。
    /// やり直し・ボスの切り替えのようにシーンを読み直す処理は、先に <see cref="RunBeforeLeaving"/> を通す
    /// （読み直すと記録が閉じ、その戦闘を振り返れなくなるため）。
    /// 記録していないシーンでは、そのまま進める。
    /// </summary>
    public static class PanicReviewGate
    {
        private static PanicFightReview _current;

        /// <summary>振り返りを開いている間 true。この間はゲームが止まっているので、他の操作を受け付けない。</summary>
        public static bool IsReviewing { get; internal set; }

        /// <summary>
        /// 1戦が終わり、その振り返りも済んだ時（振り返る場面が無ければ戦闘が終わった時）に知らせる。
        /// 検証用ビルドで、次の戦闘へ自動で進むために使う。
        /// </summary>
        public static event Action FightFinished;

        internal static void NotifyFightFinished() => FightFinished?.Invoke();

        /// <summary>
        /// シーンを離れる前に呼ぶ。答えていない振り返りがあれば先に出し、終わってから proceed を呼ぶ。
        /// 無ければすぐに proceed を呼ぶ。
        /// </summary>
        public static void RunBeforeLeaving(Action proceed)
        {
            if (IsReviewing)
                return;

            if (_current != null && _current.HasPendingReview)
                _current.Open(proceed);
            else
                proceed();
        }

        internal static void Register(PanicFightReview review) => _current = review;

        internal static void Unregister(PanicFightReview review)
        {
            if (_current != review)
                return;
            _current = null;
            IsReviewing = false;
        }
    }
}
