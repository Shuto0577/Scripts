using UnityEngine;
using UnityEngine.Assertions;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 制限時間を数えている間、ブザー（1回分の音）を鳴らし続ける。残りが少ない段階ほど間隔を短くする（段階は Inspector で決める）。
    /// 画面全体の音として鳴らす（GameAudio.PlaySe の位置なしは、SoundCue の立体音の設定に関係なく 2D で鳴らす）。
    /// 時間切れの後・数えるのをやめた後（敵を倒した・倒れた）は鳴らさない。
    /// </summary>
    public sealed class BattleTimeLimitBuzzer : MonoBehaviour
    {
        [SerializeField]
        private BattleTimeLimit _timeLimit;

        [Tooltip("ブザー1回分の音")]
        [SerializeField]
        private SoundCue _buzzer;

        [Tooltip(
            "残り時間ごとの鳴らす間隔。残り時間がその秒数以下の段階のうち、一番残りが少ない段階の間隔で鳴らす"
        )]
        [SerializeField]
        private BuzzerStage[] _stages =
        {
            new BuzzerStage(180f, 4f),
            new BuzzerStage(60f, 3f),
            new BuzzerStage(30f, 2.2f),
            new BuzzerStage(10f, 1.65f),
        };

        private BuzzerSchedule _schedule;

        private void Awake()
        {
            Assert.IsNotNull(_timeLimit, $"{name}: 制限時間（_timeLimit）が未設定です");
            _schedule = new BuzzerSchedule(_stages);
        }

        private void Update()
        {
            if (!_timeLimit.IsRunning)
                return;

            if (_schedule.ShouldRing(_timeLimit.Remaining))
            {
                GameAudio.PlaySe(_buzzer, this);
            }
        }
    }
}
