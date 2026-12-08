using UnityEngine;
using UnityEngine.SceneManagement;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 焦り度検証用ビルドで遊ぶ順番（例：TBoss → TBoss → クラゲ → クラゲ）を持ち、1戦が終わって振り返りが済むたびに
    /// 次の戦闘のシーンを読む。最後の戦闘が終わったらゲームを閉じる。
    /// 遊ぶ人にやり直しやボスの切り替えを任せると、戦う回数や順番がばらつくため、決めた順番どおりに自動で進める。
    /// 起動用のシーン（<see cref="PanicVerificationBoot"/>）が <see cref="Start"/> で始める。
    /// </summary>
    public static class PanicVerificationFlow
    {
        private static string[] _sceneSequence;
        private static int _index;

        /// <summary>決めた順番で進めている最中か。この間は、手動でのシーンの切り替えを受け付けない。</summary>
        public static bool IsRunning => _sceneSequence != null;

        // ドメインリロードを切った再生でも、前回の状態が残らないようにする
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetState()
        {
            PanicReviewGate.FightFinished -= OnFightFinished;
            _sceneSequence = null;
            _index = 0;
        }

        /// <summary>遊ぶ順番のシーン名を受け取り、最初の戦闘のシーンを読む。</summary>
        public static void Start(string[] sceneSequence)
        {
            _sceneSequence = sceneSequence;
            _index = 0;
            PanicReviewGate.FightFinished -= OnFightFinished;
            PanicReviewGate.FightFinished += OnFightFinished;
            SceneManager.LoadScene(_sceneSequence[0]);
        }

        private static void OnFightFinished()
        {
            _index++;
            if (_index < _sceneSequence.Length)
            {
                SceneManager.LoadScene(_sceneSequence[_index]);
                return;
            }

            // 全部の戦闘が終わった。振り返りは済んでいるので、終了時の振り返りは出ずにそのまま閉じる
            ResetState();
            Application.Quit();
        }
    }
}
