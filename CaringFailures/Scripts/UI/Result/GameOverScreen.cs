using System.Threading;
using Cysharp.Threading.Tasks;
using TMPro;
using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// ゲームオーバー画面。暗転（GameOverHandler が確定時に行う）の上に、到達した日数を出す。
    /// </summary>
    public class GameOverScreen : RunEndScreen
    {
        [SerializeField] private TextMeshProUGUI _reachedDayText;

        [Tooltip("{0} に到達した日数が入る")]
        [SerializeField] private string _reachedDayFormat = "{0}日目で力尽きた";

        protected override GameStateMachine.GameState TargetState => GameStateMachine.GameState.GameOver;

        protected override UniTask PrepareAsync(CancellationToken token)
        {
            int day = DayCycle.Instance != null ? DayCycle.Instance.CurrentDay : 1;
            _reachedDayText.text = string.Format(_reachedDayFormat, day);
            return UniTask.CompletedTask;
        }
    }
}
