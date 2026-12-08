using TMPro;
using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// 世話シーンの HUD に、勤務の時計（今の時刻 / 終了時刻）と日数（今日 / 全日数）を出す。
    /// 照明を点けるまで（世話の時間が始まるまで）は開始時刻で止めておく。
    /// 文字の書き換えは表示が変わったときだけにする（毎フレーム文字列を作らないため）。
    /// </summary>
    public class ShiftProgressView : MonoBehaviour
    {
        [Tooltip("世話の残り時間を持つ StageSession（シーンの物）")]
        [SerializeField] private StageSession _stageSession;
        [Tooltip("勤務の時計を出す文字")]
        [SerializeField] private TMP_Text _clockText;
        [Tooltip("日数を出す文字")]
        [SerializeField] private TMP_Text _dayText;

        private int _shownMinutes = -1;
        private TimeOfDay _shownTimeOfDay;

        private void Start()
        {
            if (_stageSession == null || _clockText == null || _dayText == null)
            {
                Debug.LogError("[ShiftProgressView] StageSession・時計の文字・日数の文字のどれかが未設定のため、勤務時間と日数を表示しない。", this);
                enabled = false;
                return;
            }

            int day = DayCycle.Instance != null ? DayCycle.Instance.CurrentDay : 1;
            _dayText.text = $"{day} / {DayCycle.TotalDays} 日目";
        }

        private void Update()
        {
            // 時間帯は ShiftApplier がシフトの内容で上書きするため、毎回読む（Start の順番に頼らない）
            var timeOfDay = RoomEnvironment.Instance != null ? RoomEnvironment.Instance.CurrentTimeOfDay : TimeOfDay.Morning;
            int minutes = ShiftClock.CurrentMinutesOf(timeOfDay, GetProgress());
            if (minutes == _shownMinutes && timeOfDay == _shownTimeOfDay) return;

            _shownMinutes = minutes;
            _shownTimeOfDay = timeOfDay;
            _clockText.text = $"{ShiftClock.Format(minutes)} / {ShiftClock.Format(ShiftClock.EndMinutesOf(timeOfDay))}";
        }

        /// <summary>世話の進み具合（0〜1）。始まる前は0、出口が開いた後は1。</summary>
        private float GetProgress()
        {
            if (_stageSession.IsExitReady) return 1f;
            if (!_stageSession.IsCaringActive) return 0f;
            return 1f - _stageSession.RemainingTime / StageSession.CaringDurationSeconds;
        }
    }
}
