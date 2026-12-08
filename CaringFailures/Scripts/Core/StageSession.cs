using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// 1ステージ（1日）を管理する。
    /// LightSwitch が OnLightTurnedOn を発火したとき StartCaringPhase() を呼ぶ。
    /// 日給 = 1000 - 不満度の値（最低0）。
    /// </summary>
    public class StageSession : MonoBehaviour
    {
        /// <summary>1日の世話時間（秒）。演出などで止まるため、実時間とは一致しない。</summary>
        public const float CaringDurationSeconds = 300f;
        private const float BasePay = 1000f;

        public bool IsCaringActive { get; private set; }
        public bool IsExitReady { get; private set; }
        public float RemainingTime { get; private set; }

        public event Action OnCaringStarted;
        public event Action OnExitReady;
        public event Action<float> OnTimeUpdated;

        private CancellationTokenSource _cts;

        public void StartCaringPhase()
        {
            if (IsCaringActive) return;

            IsCaringActive = true;
            IsExitReady = false;
            GameStateMachine.Instance.StartCaringPhase();
            OnCaringStarted?.Invoke();
            Debug.Log("[StageSession] 世話フェーズ開始。");

            _cts = new CancellationTokenSource();
            RunCaringTimerAsync(_cts.Token).Forget();
        }

        [Tooltip("1日の集計表示UIへの参照")]
        [SerializeField] private DaySummaryUI _daySummaryUI;

        public void ExitStage()
        {
            if (!IsExitReady) return;

            // 不満度Maxのゲームオーバーが始まった後は退勤させない。
            // 出口が開いた後に不満度Maxになると、追われている最中に退勤して日給と自室のセーブを得られてしまう
            if (GameStateMachine.IsCaringEnded) return;

            // 退勤は1日に1回だけ。出口が開いたままだと、押すたびに日給が加算されてしまう
            IsExitReady = false;

            float dissatisfaction = GetCurrentDissatisfaction();
            // 日給計算: 基本給1000 - 不満度（×1）。最低0G（仕様書準拠）
            float pay = Mathf.Max(0f, BasePay - dissatisfaction);
            Debug.Log($"[StageSession] ステージ終了。不満度={dissatisfaction:F0} 日給={pay:F0}円");

            // 所持金加算（ゲームロジックはここで完結させる）
            if (Shop.Instance != null)
                Shop.Instance.AddMoney(pay);

            int day = DayCycle.Instance != null ? DayCycle.Instance.CurrentDay : 1;
            RunProgress.Instance?.RecordDay(new DayRecord { Day = day, Pay = pay, Dissatisfaction = dissatisfaction });

            IsCaringActive = false;

            // 最終日は自室へ寄らずにリザルトへ進む
            if (DayCycle.Instance != null && DayCycle.Instance.IsLastDay)
            {
                CompleteLastDay();
                return;
            }

            // UIへは計算済みの値を渡す（UIは表示のみ担当）
            _daySummaryUI?.ShowSummary(pay, dissatisfaction);

            GameStateMachine.Instance.EndDay();
        }

        /// <summary>
        /// 7日間を乗り越えた。リザルトの表示は GameClearResultScreen が行う。
        /// リザルト中に強制終了して最終日をやり直せないよう、先にセーブを消す。
        /// </summary>
        private void CompleteLastDay()
        {
            Debug.Log("[StageSession] 最終日の勤務を終えた。ゲームクリア。");
            SaveCoordinator.DeleteSave();
            WorldFreeze.Freeze();
            GameStateMachine.Instance.TriggerGameClear();
        }

        private void OnDestroy()
        {
            _cts?.Cancel();
            _cts?.Dispose();
        }

        private async UniTaskVoid RunCaringTimerAsync(CancellationToken ct)
        {
            RemainingTime = CaringDurationSeconds;

            while (RemainingTime > 0f)
            {
                await UniTask.Yield(PlayerLoopTiming.Update, ct);
                if (ct.IsCancellationRequested) return;

                // ジャンプスケア等の演出中は世話時間に含めない
                if (!GameStateMachine.IsCaringPhaseActive) continue;

                RemainingTime = Mathf.Max(0f, RemainingTime - Time.deltaTime);
                OnTimeUpdated?.Invoke(RemainingTime);
            }

            Debug.Log("[StageSession] 5分経過。出口が開いた。");
            OpenExit();
        }

        private void OpenExit()
        {
            IsExitReady = true;
            OnExitReady?.Invoke();
        }

        /// <summary>
        /// デバッグ用。残りの世話時間を飛ばして出口を開ける（5分待たずに退勤の流れを確認するため）。
        /// まだ照明を点けていなければ、世話フェーズを始めてから飛ばす。
        /// </summary>
        public void DebugFinishCaringTime()
        {
            if (!IsCaringActive) StartCaringPhase();
            if (IsExitReady) return;

            _cts?.Cancel();
            RemainingTime = 0f;
            OnTimeUpdated?.Invoke(RemainingTime);
            Debug.Log("[StageSession] デバッグ：世話時間を飛ばして出口を開けた。");
            OpenExit();
        }

        /// <summary>デバッグ用。世話時間を飛ばし、そのまま出口から退勤したことにする。</summary>
        public void DebugCompleteDay()
        {
            DebugFinishCaringTime();
            ExitStage();
        }

        private float GetCurrentDissatisfaction()
        {
            var targetParams = FindAnyObjectByType<CaringTargetParameters>();
            if (targetParams != null)
            {
                return targetParams.GetParameter(ParameterType.Dissatisfaction);
            }
            return 0f;
        }
    }
}
