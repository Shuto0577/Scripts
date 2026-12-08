using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.Assertions;
using UnityEngine.UI;

namespace CaringFailures
{
    /// <summary>
    /// ドンナキーモチの画面の表示だけを受け持つ（いつ何を出すかは DonnaKiMochiDevice が決める）。
    ///
    /// 画面は3つの状態を切り替える：
    ///   ・Scan      … 一度もスキャンしていない
    ///   ・Scanning… … スキャン中
    ///   ・結果      … 左下に化け物のドット絵、そこから出る吹き出しにセリフとパラメータ
    ///
    /// ドット絵は今は静止画1枚だが、後でアニメーションにする予定がある。
    /// 差し替えるときはこのクラス（_portrait の扱い）だけを変えればよいよう、表示をここへ閉じ込めている。
    /// </summary>
    public class DonnaKiMochiScreenView : MonoBehaviour
    {
        [Header("案内（Scan / Scanning…）")]
        [Tooltip("結果を出していない間に表示する文字")]
        [SerializeField] private TMP_Text _messageText;

        [SerializeField] private string _idleMessage = "Scan";
        [SerializeField] private string _scanningMessage = "Scanning…";

        [Header("結果")]
        [Tooltip("結果の表示一式（ドット絵・吹き出し）の親。結果を出していない間は非表示にする")]
        [SerializeField] private GameObject _resultRoot;

        [Tooltip("左下に出す化け物のドット絵")]
        [SerializeField] private Image _portrait;

        [Tooltip("吹き出しのセリフ（ステータス）")]
        [SerializeField] private TMP_Text _linesText;

        [Tooltip("吹き出しのパラメータ（数字）")]
        [SerializeField] private TMP_Text _parametersText;

        [Tooltip("パラメータを1行にいくつ並べるか。「清潔度 300/500」のように長いので、既定は1行に1つ")]
        [SerializeField, Min(1)] private int _parametersPerRow = 1;

        private readonly StringBuilder _builder = new StringBuilder();

        private void Awake()
        {
            Assert.IsNotNull(_messageText, "[DonnaKiMochiScreenView] 案内の文字（Message Text）が未設定。");
            Assert.IsNotNull(_resultRoot, "[DonnaKiMochiScreenView] 結果の親（Result Root）が未設定。");
            Assert.IsNotNull(_portrait, "[DonnaKiMochiScreenView] ドット絵の Image（Portrait）が未設定。");
            Assert.IsNotNull(_linesText, "[DonnaKiMochiScreenView] セリフの文字（Lines Text）が未設定。");
            Assert.IsNotNull(_parametersText, "[DonnaKiMochiScreenView] パラメータの文字（Parameters Text）が未設定。");
        }

        public void ShowIdle() => ShowMessage(_idleMessage);

        public void ShowScanning() => ShowMessage(_scanningMessage);

        public void ShowResult(DonnaKiMochiScanResult result)
        {
            _messageText.gameObject.SetActive(false);
            _resultRoot.SetActive(true);

            // 絵が未設定の Image は白い四角になるため、絵が無い間は消しておく
            _portrait.sprite = result.Portrait;
            _portrait.enabled = result.Portrait != null;
            if (result.Portrait == null)
            {
                Debug.LogWarning("[DonnaKiMochiScreenView] 化け物のドット絵が未設定（DonnaKiMochiProfile の Portrait）。", this);
            }

            _linesText.text = string.Join("\n", result.Lines);
            _parametersText.text = FormatParameters(result);
        }

        private void ShowMessage(string message)
        {
            _resultRoot.SetActive(false);
            _messageText.gameObject.SetActive(true);
            _messageText.text = message;
        }

        /// <summary>
        /// 「喜 72/500」のように、名前・値・Max値の組を1行に _parametersPerRow 個ずつ並べる。
        /// Max値が無いと、その数字が高いのか低いのか分からないため必ず添える。
        /// </summary>
        private string FormatParameters(DonnaKiMochiScanResult result)
        {
            _builder.Clear();
            var types = DonnaKiMochiScanResult.DisplayedParameters;
            int max = Mathf.RoundToInt(result.MaxValue);
            for (int i = 0; i < types.Length; i++)
            {
                if (i > 0) _builder.Append(i % _parametersPerRow == 0 ? "\n" : "  ");
                _builder.Append(GameTermLabels.Of(types[i]))
                        .Append(' ')
                        .Append(Mathf.RoundToInt(result.ParameterValues[i]))
                        .Append('/')
                        .Append(max);
            }
            return _builder.ToString();
        }
    }
}
