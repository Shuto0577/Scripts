using UnityEngine;
using UnityEngine.Assertions;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 制限時間が切れたら、爆発によるゲームオーバーの演出を始める。
    /// </summary>
    public sealed class TimeLimitGameOver : MonoBehaviour
    {
        [SerializeField]
        private BattleTimeLimit _timeLimit;

        [SerializeField]
        private ExplosionGameOverSequence _gameOver;

        private void Awake()
        {
            Assert.IsNotNull(_timeLimit, $"{name}: 制限時間（_timeLimit）が未設定です");
            Assert.IsNotNull(_gameOver, $"{name}: ゲームオーバーの演出（_gameOver）が未設定です");
        }

        private void OnEnable() => _timeLimit.Expired += _gameOver.Play;

        private void OnDisable() => _timeLimit.Expired -= _gameOver.Play;
    }
}
