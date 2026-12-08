using System;
using UnityEngine;
using UnityEngine.Assertions;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 戦闘全体の制限時間を数える。戦闘エリアの戦闘が始まった時（<see cref="BattleEncounter.BattleStarted"/>）から数え、
    /// 0 になったら <see cref="Expired"/> を出す。敵を全員倒した時（BattleEnded）とプレイヤーが倒れた時は数えるのをやめる。
    /// 表示・ブザー・時間切れの演出は、それぞれ別の部品がこれを見て行う。
    /// </summary>
    public sealed class BattleTimeLimit : MonoBehaviour
    {
        [Tooltip("制限時間を数える戦闘エリア")]
        [SerializeField]
        private BattleEncounter _arena;

        [Tooltip("制限時間（秒）")]
        [SerializeField]
        [Min(1f)]
        private float _limitSeconds = 180f;

        private TimeLimitCountdown _countdown;
        private PlayerStatus _playerStatus;

        /// <summary>数え始めた。</summary>
        public event Action Started;

        /// <summary>時間切れになった（1回だけ）。</summary>
        public event Action Expired;

        /// <summary>残り時間（秒）。</summary>
        public float Remaining => _countdown.Remaining;

        /// <summary>数えている最中か。</summary>
        public bool IsRunning => _countdown.IsRunning;

        /// <summary>数え始めたことがあるか（表示を出すかの判断に使う）。</summary>
        public bool HasStarted { get; private set; }

        private void Awake()
        {
            Assert.IsNotNull(_arena, $"{name}: 戦闘エリア（_arena）が未設定です");
            _countdown = new TimeLimitCountdown(_limitSeconds);
        }

        private void OnEnable()
        {
            _arena.BattleStarted += OnBattleStarted;
            _arena.BattleEnded += OnBattleEnded;
        }

        private void OnDisable()
        {
            _arena.BattleStarted -= OnBattleStarted;
            _arena.BattleEnded -= OnBattleEnded;
            if (_playerStatus != null)
                _playerStatus.Died -= OnPlayerDied;
        }

        private void Update()
        {
            if (_countdown.Tick(Time.deltaTime))
            {
                Expired?.Invoke();
            }
        }

        private void OnBattleStarted()
        {
            PlayerController player = PlayerRegistry.Current;
            if (player != null && player.TryGetComponent(out _playerStatus))
                _playerStatus.Died += OnPlayerDied;
            else
                Debug.LogError($"{name}: プレイヤーが見つからないため、倒れた時に止められません");

            HasStarted = true;
            _countdown.Start();
            Started?.Invoke();
        }

        private void OnBattleEnded() => _countdown.Stop();

        private void OnPlayerDied() => _countdown.Stop();
    }
}
