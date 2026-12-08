using System.Collections.Generic;
using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// ゲームの一時停止（時間・音・プレイヤー操作の停止）と、今ポーズを開けるかの判定を担当する。
    /// メニューの表示は PauseMenuController が行う。プレイヤー操作の停止は PlayerControlLock に任せる。
    ///
    /// ポーズを開けないのは次の間：
    /// ・タイトル、死亡演出、リザルトの表示中（ゲームの状態で判定）
    /// ・シーンの読み込み中
    /// ・PC画面・救急箱など、ポーズと同じキーで閉じる画面を開いている間（AddBlocker で登録してもらう）
    /// 死亡やクリアの確定後にポーズからタイトルへ戻れると、結果を無かったことにできてしまうため。
    /// </summary>
    public static class GamePause
    {
        public static bool IsPaused { get; private set; }

        private static readonly HashSet<object> _blockers = new HashSet<object>();

        /// <summary>PlayerControlLock に渡す、ポーズによる停止の目印。</summary>
        private static readonly object PauseLockOwner = new object();

        private static float _timeScaleBeforePause = 1f;

        /// <summary>ドメインリロードを切っている場合に、前回の再生の状態が残らないようにする。</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            IsPaused = false;
            _blockers.Clear();
        }

        /// <summary>ポーズを開けなくする理由を登録する。必ず RemoveBlocker と対で呼ぶこと。</summary>
        public static void AddBlocker(object blocker) => _blockers.Add(blocker);

        public static void RemoveBlocker(object blocker) => _blockers.Remove(blocker);

        public static bool CanPause
        {
            get
            {
                if (IsPaused || _blockers.Count > 0) return false;
                if (SceneFlow.Instance != null && SceneFlow.Instance.IsLoading) return false;

                var stateMachine = GameStateMachine.Instance;
                if (stateMachine == null) return false;

                switch (stateMachine.CurrentState)
                {
                    case GameStateMachine.GameState.StagePrep:
                    case GameStateMachine.GameState.CaringPhase:
                    case GameStateMachine.GameState.Shop:
                        return true;
                    default:
                        return false;
                }
            }
        }

        public static bool TryPause()
        {
            if (!CanPause) return false;

            IsPaused = true;

            _timeScaleBeforePause = Time.timeScale;
            Time.timeScale = 0f;
            AudioListener.pause = true;
            PlayerControlLock.Acquire(PauseLockOwner);

            Debug.Log("[GamePause] 一時停止した。");
            return true;
        }

        public static void Resume()
        {
            if (!IsPaused) return;

            IsPaused = false;

            Time.timeScale = _timeScaleBeforePause;
            AudioListener.pause = false;
            PlayerControlLock.Release(PauseLockOwner);

            Debug.Log("[GamePause] 再開した。");
        }

        /// <summary>
        /// ポーズ中にシーンを移る（タイトルへ戻る）ときに呼ぶ。
        /// 元の時間の流れには戻さず、次のシーンを通常の状態で始めさせる。
        /// </summary>
        public static void ClearForSceneChange() => IsPaused = false;
    }
}
