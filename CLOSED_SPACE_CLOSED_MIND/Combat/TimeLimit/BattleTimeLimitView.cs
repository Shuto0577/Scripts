using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.Assertions;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 制限時間の残りを「分:秒.ミリ秒」で表示する。数え始めるまでは表示しない。
    /// 見た目（文字の形・色・大きさ・位置）は Prefab 側で決める。
    /// </summary>
    public sealed class BattleTimeLimitView : MonoBehaviour
    {
        [SerializeField]
        private BattleTimeLimit _timeLimit;

        [Tooltip("残り時間を出す文字")]
        [SerializeField]
        private TMP_Text _text;

        [Tooltip("数え始めるまで隠しておく表示のまとまり")]
        [SerializeField]
        private GameObject _root;

        private void Awake()
        {
            Assert.IsNotNull(_timeLimit, $"{name}: 制限時間（_timeLimit）が未設定です");
            Assert.IsNotNull(_text, $"{name}: 文字（_text）が未設定です");
            Assert.IsNotNull(_root, $"{name}: 表示のまとまり（_root）が未設定です");
            _root.SetActive(false);
        }

        private void LateUpdate()
        {
            if (!_timeLimit.HasStarted)
                return;

            if (!_root.activeSelf)
                _root.SetActive(true);
            _text.SetText(Format(_timeLimit.Remaining));
        }

        /// <summary>残り時間（秒）を「分:秒.ミリ秒」（例: 02:59.481）にする。</summary>
        public static string Format(float remainingSeconds)
        {
            int totalMilliseconds = Mathf.Max(0, Mathf.FloorToInt(remainingSeconds * 1000f));
            int minutes = totalMilliseconds / 60000;
            int seconds = totalMilliseconds / 1000 % 60;
            int milliseconds = totalMilliseconds % 1000;
            return string.Format(
                CultureInfo.InvariantCulture,
                "{0:00}:{1:00}.{2:000}",
                minutes,
                seconds,
                milliseconds
            );
        }
    }
}
