using System;
using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// 7日間のループを管理する。シーンをまたいで存在する。
    /// 体力の日またぎ回復は OnDayAdvanced イベントを PlayerStats が購読して行う。
    /// </summary>
    public class DayCycle : MonoBehaviour
    {
        public static DayCycle Instance { get; private set; }

        public const int TotalDays = 7;

        public int CurrentDay { get; private set; } = 1;
        public bool IsLastDay => CurrentDay >= TotalDays;

        /// <summary>日が進んだとき（新しい日数）</summary>
        public event Action<int> OnDayAdvanced;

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

        public void AdvanceDay()
        {
            CurrentDay++;
            Debug.Log($"[DayCycle] {CurrentDay}日目開始");
            OnDayAdvanced?.Invoke(CurrentDay);

            if (CurrentDay > TotalDays)
                GameStateMachine.Instance.TriggerGameClear();
        }

        public void ResetDays()
        {
            CurrentDay = 1;
            OnDayAdvanced?.Invoke(CurrentDay);
        }

        /// <summary>
        /// 「はじめから」「続きから」で日数を設定する。
        /// 日が進んだわけではないので OnDayAdvanced は出さない（出すと体力回復や価格の引き直しが走る）。
        /// </summary>
        public void RestoreDay(int day)
        {
            CurrentDay = Mathf.Clamp(day, 1, TotalDays);
            Debug.Log($"[DayCycle] {CurrentDay}日目から再開");
        }
    }
}
