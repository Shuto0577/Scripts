using System;
using UnityEngine;

namespace CaringFailures
{
    /// <summary>シングルトンでゲーム全体のFSMを管理する。シーンをまたいで存在する。</summary>
    public class GameStateMachine : MonoBehaviour
    {
        public static GameStateMachine Instance { get; private set; }

        public enum GameState
        {
            MainMenu,
            StagePrep,
            CaringPhase,
            DaySummary,
            Shop,
            GameOver,
            GameClear,
        }

        public GameState CurrentState { get; private set; } = GameState.MainMenu;

        /// <summary>
        /// 世話フェーズ中かどうか。世話対象のAIとパラメータ変動はこの間だけ動かす。
        /// これが無いと、部屋の電気をつける前（ステージ準備中）から世話対象が動き回り、
        /// 不満度も溜まってしまう。
        /// GameStateMachine を置いていない検証用シーンでも世話対象を動かせるよう、
        /// インスタンスが存在しない場合は世話フェーズ中として扱う。
        /// </summary>
        public static bool IsCaringPhaseActive =>
            !IsCaringSuspended && (Instance == null || Instance.CurrentState == GameState.CaringPhase);

        /// <summary>
        /// ジャンプスケアなどの演出中かどうか。
        /// 仕様上「演出中は世話時間に含めない」ため、この間は IsCaringPhaseActive を false にして
        /// 残り時間・パラメータの時間変動・世話対象のAIをまとめて止める。
        /// 検証用シーンには GameStateMachine を置かないことがあるため、インスタンスではなく静的に持つ。
        /// </summary>
        public static bool IsCaringSuspended { get; private set; }

        /// <summary>世話時間の進行を止める。必ず ResumeCaring() と対で呼ぶこと。</summary>
        public static void SuspendCaring() => IsCaringSuspended = true;

        /// <summary>止めていた世話時間の進行を再開する。ゲームオーバーで打ち切った後は再開しない。</summary>
        public static void ResumeCaring()
        {
            if (IsCaringEnded) return;
            IsCaringSuspended = false;
        }

        /// <summary>
        /// ゲームオーバー（不満度Max）で世話を打ち切ったか。
        /// 打ち切った後は、ジャンプスケアの後始末などから ResumeCaring() が呼ばれても世話時間を動かさない。
        /// シーンを切り替えるときだけ ResetForSceneChange() で元に戻す。
        /// </summary>
        public static bool IsCaringEnded { get; private set; }

        /// <summary>世話を打ち切る（世話時間・パラメータの時間変動・世話対象のAIを止め、以後再開しない）。</summary>
        public static void EndCaring()
        {
            IsCaringEnded = true;
            IsCaringSuspended = true;
        }

        /// <summary>次のシーンへ持ち込まないよう、停止・打ち切りをすべて解く。SceneFlow がシーン切り替えのときに呼ぶ。</summary>
        public static void ResetForSceneChange()
        {
            IsCaringEnded = false;
            IsCaringSuspended = false;
        }

        /// <summary>
        /// 演出中フラグを初期化する。
        /// Enter Play Mode Options でドメインリロードを切っていると静的フィールドが前回の再生から残り、
        /// 演出中のまま再生を止めた場合に世話時間が二度と進まなくなるため。
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState() => ResetForSceneChange();

        public event Action<GameState> OnStateChanged;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }

        public void ChangeState(GameState newState)
        {
            if (CurrentState == newState) return;
            Debug.Log($"[GameStateMachine] {CurrentState} → {newState}");
            CurrentState = newState;
            OnStateChanged?.Invoke(newState);
        }

        public void StartGame()         => ChangeState(GameState.StagePrep);
        public void StartCaringPhase()  => ChangeState(GameState.CaringPhase);
        public void EndDay()            => ChangeState(GameState.DaySummary);
        public void OpenShop()          => ChangeState(GameState.Shop);
        public void TriggerGameOver()   => ChangeState(GameState.GameOver);
        public void TriggerGameClear()  => ChangeState(GameState.GameClear);
        public void ReturnToMainMenu()  => ChangeState(GameState.MainMenu);
    }
}
