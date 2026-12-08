using System.Collections.Generic;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CaringFailures
{
    /// <summary>
    /// 部屋のモニターに、天気・季節（アイコン）・時間帯・外気温・室温・エアコンの設定温度を表示する。
    /// 値は RoomEnvironment が持っており、ここは表示だけを受け持つ。
    /// 変わった項目だけ書き換え、天気・季節と設定温度が変わったときは弾ませて変化に気付けるようにする。
    /// </summary>
    public class RoomEnvironmentMonitorUI : MonoBehaviour

    {
        [Header("表示先")]
        [SerializeField] private Image _weatherIcon;
        [SerializeField] private TextMeshProUGUI _weatherText;
        [SerializeField] private Image _seasonIcon;
        [SerializeField] private TextMeshProUGUI _seasonText;
        [SerializeField] private TextMeshProUGUI _timeOfDayText;
        [SerializeField] private TextMeshProUGUI _outdoorTemperatureText;
        [SerializeField] private TextMeshProUGUI _roomTemperatureText;
        [SerializeField] private TextMeshProUGUI _targetTemperatureText;

        [Header("天気のアイコン")]
        [SerializeField] private Sprite _sunnyIcon;
        [SerializeField] private Sprite _cloudyIcon;
        [SerializeField] private Sprite _rainyIcon;

        [Header("季節のアイコン")]
        [SerializeField] private Sprite _springIcon;
        [SerializeField] private Sprite _summerIcon;
        [SerializeField] private Sprite _autumnIcon;
        [SerializeField] private Sprite _winterIcon;

        [Header("外気温の色（寒いほど青、暑いほど橙）")]
        [SerializeField] private Color _coldColor = new Color(0.45f, 0.75f, 1f, 1f);
        [SerializeField] private Color _mildColor = new Color(0.91f, 0.93f, 0.95f, 1f);
        [SerializeField] private Color _hotColor = new Color(1f, 0.6f, 0.3f, 1f);
        [Tooltip("この温度（℃）以下は寒い色")]
        [SerializeField] private float _coldTemperature = 10f;
        [Tooltip("この温度（℃）で中間の色")]
        [SerializeField] private float _mildTemperature = 20f;
        [Tooltip("この温度（℃）以上は暑い色")]
        [SerializeField] private float _hotTemperature = 30f;

        [Header("設定温度の色")]
        [Tooltip("エアコン ON のときの設定温度の文字色")]
        [SerializeField] private Color _acOnColor = new Color(0.45f, 0.85f, 1f, 1f);
        [Tooltip("エアコン OFF のときの「OFF」の文字色")]
        [SerializeField] private Color _acOffColor = new Color(1f, 0.45f, 0.4f, 1f);

        [Header("変化したときの弾み")]
        [SerializeField] private float _punchScale = 0.15f;
        [SerializeField] private float _punchDuration = 0.35f;

        /// <summary>温度は小数1桁で表示するため、10倍した整数で変化を判定する。</summary>
        private const float TemperatureDisplayResolution = 10f;

        private RoomEnvironment _environment;
        private bool _hasShownOnce;
        private Weather _shownWeather;
        private Season _shownSeason;
        private TimeOfDay _shownTimeOfDay;
        private int _shownOutdoorTemperatureTenths;
        private int _shownRoomTemperatureTenths;
        private bool _shownACOn;
        private float _shownTargetTemperature;

        private void Start()
        {
            _environment = RoomEnvironment.Instance;
            if (_environment == null)
            {

                Debug.LogError("[RoomEnvironmentMonitorUI] RoomEnvironment がシーンに無いため、モニターに何も表示できない。", this);
                enabled = false;
                return;
            }

            string missing = MissingDisplays();
            if (missing.Length > 0)
            {

                Debug.LogError($"[RoomEnvironmentMonitorUI] 表示先（{missing}）が未設定のため表示できない。" +
                               "インスペクタで表示先の参照を割り当てること。", this);
                enabled = false;
                return;
            }

            Refresh();
        }

        private void Update()
        {
            Refresh();
        }

        private void Refresh()
        {
            bool isFirst = !_hasShownOnce;
            _hasShownOnce = true;

            if (isFirst || _environment.CurrentWeather != _shownWeather)
            {
                _shownWeather = _environment.CurrentWeather;
                _weatherIcon.sprite = IconOf(_shownWeather);
                _weatherText.text = GameTermLabels.Of(_shownWeather);
                if (!isFirst) Punch(_weatherIcon.rectTransform);
            }

            if (isFirst || _environment.CurrentSeason != _shownSeason)
            {
                _shownSeason = _environment.CurrentSeason;
                _seasonIcon.sprite = IconOf(_shownSeason);
                _seasonText.text = GameTermLabels.Of(_shownSeason);
                if (!isFirst) Punch(_seasonIcon.rectTransform);
            }

            if (isFirst || _environment.CurrentTimeOfDay != _shownTimeOfDay)
            {
                _shownTimeOfDay = _environment.CurrentTimeOfDay;
                _timeOfDayText.text = GameTermLabels.Of(_shownTimeOfDay);
            }

            int outdoorTenths = ToTenths(_environment.OutdoorTemperature);
            if (isFirst || outdoorTenths != _shownOutdoorTemperatureTenths)
            {
                _shownOutdoorTemperatureTenths = outdoorTenths;
                _outdoorTemperatureText.text = FormatTenths(outdoorTenths);
                _outdoorTemperatureText.color = OutdoorColorOf(_environment.OutdoorTemperature);
            }

            int roomTenths = ToTenths(_environment.RoomTemperature);
            if (isFirst || roomTenths != _shownRoomTemperatureTenths)
            {
                _shownRoomTemperatureTenths = roomTenths;
                _roomTemperatureText.text = FormatTenths(roomTenths);
            }

            if (isFirst || _environment.IsACOn != _shownACOn
                        || !Mathf.Approximately(_environment.TargetTemperature, _shownTargetTemperature))
            {
                _shownACOn = _environment.IsACOn;
                _shownTargetTemperature = _environment.TargetTemperature;
                _targetTemperatureText.text = _shownACOn ? $"{_shownTargetTemperature:0}℃" : "OFF";
                _targetTemperatureText.color = _shownACOn ? _acOnColor : _acOffColor;
                if (!isFirst) Punch(_targetTemperatureText.rectTransform);
            }
        }

        private string MissingDisplays()
        {
            var missing = new List<string>();
            if (_weatherIcon == null) missing.Add("天気アイコン");
            if (_weatherText == null) missing.Add("天気");
            if (_seasonIcon == null) missing.Add("季節アイコン");
            if (_seasonText == null) missing.Add("季節");
            if (_timeOfDayText == null) missing.Add("時間帯");
            if (_outdoorTemperatureText == null) missing.Add("外気温");
            if (_roomTemperatureText == null) missing.Add("室温");
            if (_targetTemperatureText == null) missing.Add("設定温度");
            return string.Join("・", missing);
        }

        private static int ToTenths(float temperature) => Mathf.RoundToInt(temperature * TemperatureDisplayResolution);

        private static string FormatTenths(int tenths) => $"{tenths / TemperatureDisplayResolution:0.0}℃";

        /// <summary>寒い色→中間の色→暑い色へ、温度に応じてなめらかに変える。</summary>
        private Color OutdoorColorOf(float temperature)
        {
            if (temperature <= _mildTemperature)
                return Color.Lerp(_coldColor, _mildColor, Mathf.InverseLerp(_coldTemperature, _mildTemperature, temperature));
            return Color.Lerp(_mildColor, _hotColor, Mathf.InverseLerp(_mildTemperature, _hotTemperature, temperature));
        }

        private Sprite IconOf(Weather weather) => weather switch
        {
            Weather.Cloudy => _cloudyIcon,
            Weather.Rainy => _rainyIcon,
            _ => _sunnyIcon,
        };

        private Sprite IconOf(Season season) => season switch
        {
            Season.Summer => _summerIcon,
            Season.Autumn => _autumnIcon,
            Season.Winter => _winterIcon,
            _ => _springIcon,
        };

        private void Punch(RectTransform target)
        {
            target.DOKill(true);
            target.DOPunchScale(Vector3.one * _punchScale, _punchDuration, 6, 0.5f).SetLink(target.gameObject);
        }
    }
}
