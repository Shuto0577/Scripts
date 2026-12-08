using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// 世話の経過時間を、勤務の時計（時:分）に置き換える。
    /// 朝は7時・昼は12時・夜は17時に始まり、どれも5時間で終わる（3つの時間帯が隙間なくつながる）。
    /// 世話の時間（StageSession.CaringDurationSeconds）全体を5時間に当てるので、世話の時間を変えても終了時刻はずれない。
    /// </summary>
    public static class ShiftClock
    {
        /// <summary>1回の勤務の長さ（分）。</summary>
        public const int ShiftLengthMinutes = 5 * 60;

        public static int StartHourOf(TimeOfDay timeOfDay) => timeOfDay switch
        {
            TimeOfDay.Morning => 7,
            TimeOfDay.Noon => 12,
            TimeOfDay.Night => 17,
            _ => 7,
        };

        /// <summary>勤務の開始時刻（0時からの分）。</summary>
        public static int StartMinutesOf(TimeOfDay timeOfDay) => StartHourOf(timeOfDay) * 60;

        /// <summary>勤務の終了時刻（0時からの分）。</summary>
        public static int EndMinutesOf(TimeOfDay timeOfDay) => StartMinutesOf(timeOfDay) + ShiftLengthMinutes;

        /// <summary>世話の進み具合（0〜1）から、今の時刻（0時からの分）を求める。</summary>
        public static int CurrentMinutesOf(TimeOfDay timeOfDay, float progress)
        {
            int elapsed = (int)(Mathf.Clamp01(progress) * ShiftLengthMinutes);
            return StartMinutesOf(timeOfDay) + elapsed;
        }

        /// <summary>0時からの分を「7:05」の形にする。</summary>
        public static string Format(int minutesOfDay) => $"{minutesOfDay / 60}:{minutesOfDay % 60:00}";
    }
}
