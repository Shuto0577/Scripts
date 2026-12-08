using UnityEngine;
using Cysharp.Threading.Tasks;
using System.Threading;

namespace CaringFailures
{
    public enum Season { Spring, Summer, Autumn, Winter }
    public enum Weather { Sunny, Cloudy, Rainy }
    public enum TimeOfDay { Morning, Noon, Night }

    public class RoomEnvironment : MonoBehaviour
    {
        public static RoomEnvironment Instance { get; private set; }

        /// <summary>部屋の汚れ量の表示上の上限</summary>
        private const float MaxDirtLevel = 100f;

        /// <summary>モップで拭くシミ（埃・食べこぼし・排泄の飛び散り）の汚れ量</summary>
        private float _stainDirt;

        /// <summary>ゴミ袋などで拾う物（ゴミ・排泄物・破片）の汚れ量</summary>
        private float _garbageDirt;

        /// <summary>
        /// 部屋の汚れ量（0～100）。シミと、ゴミ・排泄物・破片の合計。
        /// 内訳を別々に持つのは、世話対象の種類によって嫌うものが違う（StillHuman はゴミ・排泄物だけを嫌う）ため。
        /// </summary>
        public float RoomDirtLevel => Mathf.Min(MaxDirtLevel, _stainDirt + _garbageDirt);

        /// <summary>部屋に落ちているゴミ・排泄物・破片の量（0～100）。シミは含まない。</summary>
        public float RoomGarbageLevel => Mathf.Min(MaxDirtLevel, _garbageDirt);

        [Tooltip("現在の部屋の温度")]
        public float RoomTemperature { get; private set; } = 25f;

        [Header("AC Settings")]
        [Tooltip("エアコンがONかどうか")]
        public bool IsACOn { get; private set; } = false;
        [Tooltip("エアコンの設定温度")]
        public float TargetTemperature { get; private set; } = 25f;
        [Tooltip("設定温度の下限（℃）。スイッチでこれより下げられない")]
        [SerializeField] private float _minTargetTemperature = 16f;
        [Tooltip("設定温度の上限（℃）。スイッチでこれより上げられない")]
        [SerializeField] private float _maxTargetTemperature = 30f;
        [Header("室温の変わり方（外気との熱のやり取りとエアコンの力）")]
        [SerializeField] private RoomHeatModel _heat = new RoomHeatModel();

        [Tooltip("外気温が、天気の変化などで決まった値に追いつくまでの時間（秒）。約6割追いつく時間。" +
                 "0に近いほど天気が変わった瞬間に切り替わる")]
        [SerializeField, Min(0.1f)] private float _outdoorChangeSeconds = 20f;

        /// <summary>今の外気温（℃）。季節・時間帯・天気で決まる値へなめらかに近づく</summary>
        public float OutdoorTemperature { get; private set; }

        [Header("World Conditions")]
        [Tooltip("現在の季節")]
        public Season CurrentSeason;
        [Tooltip("現在の時間帯")]
        public TimeOfDay CurrentTimeOfDay;
        [Tooltip("現在の天候")]
        public Weather CurrentWeather;

        private CancellationTokenSource _weatherCts;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        private void OnDestroy()
        {
            StopWeatherCycle();
        }

        private void Start()
        {
            Season randomSeason = (Season)Random.Range(0, 4);
            InitSeason(randomSeason);

            // シフト選択を通らずに始めた場合（世話部屋から直接再生など）も天気を移り変わらせる
            if (_weatherCts == null) StartWeatherCycle();
        }

        public void InitSeason(Season season)
        {
            CurrentSeason = season;
            StartShiftAtOutdoorTemperature();
            Debug.Log($"[RoomEnvironment] 季節が {season} に設定されました。外気温: {OutdoorTemperature:0.0}度");
        }

        public void SetTimeOfDay(TimeOfDay timeOfDay)
        {
            CurrentTimeOfDay = timeOfDay;
            StartShiftAtOutdoorTemperature();
            Debug.Log($"[RoomEnvironment] 時間帯が {timeOfDay} に設定されました。外気温: {OutdoorTemperature:0.0}度");

            StartWeatherCycle();
        }

        /// <summary>
        /// 外気温を今の条件の値にそろえ、室温も外気温から始める。
        /// シフトの始まりは、エアコンを切って閉め切っていた部屋に入るところから始まる扱い。
        /// </summary>
        private void StartShiftAtOutdoorTemperature()
        {
            OutdoorTemperature = CalculateAmbientTemperature();
            RoomTemperature = OutdoorTemperature;
        }

        public float MinTargetTemperature => _minTargetTemperature;
        public float MaxTargetTemperature => _maxTargetTemperature;

        /// <summary>設定温度を変える（上限・下限に収める）。エアコンのON/OFFは変えない。</summary>
        public void SetTargetTemperature(float targetTemp)
        {
            TargetTemperature = Mathf.Clamp(targetTemp, _minTargetTemperature, _maxTargetTemperature);
            Debug.Log($"[RoomEnvironment] 設定温度を {TargetTemperature}度 に変更しました。");
        }

        public void SetACPower(bool isOn)
        {
            IsACOn = isOn;
            Debug.Log($"[RoomEnvironment] エアコンを{(isOn ? "ON" : "OFF")}にしました。");
        }

        /// <summary>
        /// モップで拭くシミの汚れ量を足す。空気清浄機の効果（埃が出にくくなる）は埃の発生間隔の側で掛かるため、
        /// ここでは量を割り引かない。割り引くと、拭いたときに足したより多く引かれて見た目と食い違う。
        /// </summary>
        public void AddDirt(float amount)
        {
            _stainDirt = Mathf.Max(0f, _stainDirt + amount);
        }

        public void CleanDirt(float amount)
        {
            _stainDirt = Mathf.Max(0f, _stainDirt - amount);
        }

        /// <summary>
        /// ゴミ袋で回収する物（食べこぼし・排泄物・壊れた物や地団太の破片）が部屋に出たとき。
        /// どれも出現時に AddGarbage を通るので、ここで知らせる（チュートリアルの説明に使う）。
        /// </summary>
        public event System.Action GarbageAdded;

        /// <summary>ゴミ・排泄物・破片の汚れ量を足す。拾ったときは同じ量を CleanGarbage で引くこと。</summary>
        public void AddGarbage(float amount)
        {
            _garbageDirt = Mathf.Max(0f, _garbageDirt + amount);
            GarbageAdded?.Invoke();
        }

        public void CleanGarbage(float amount)
        {
            _garbageDirt = Mathf.Max(0f, _garbageDirt - amount);
        }

        private void Update()
        {
            UpdateRoomTemperature();
        }

        private void UpdateRoomTemperature()
        {
            float dt = Time.deltaTime;

            // 天気が変わった瞬間に外気温が跳ばないよう、決まった値へ指数的に近づける
            float outdoorTarget = CalculateAmbientTemperature();
            OutdoorTemperature += (outdoorTarget - OutdoorTemperature) * (1f - Mathf.Exp(-dt / _outdoorChangeSeconds));

            RoomTemperature = _heat.Step(RoomTemperature, OutdoorTemperature, IsACOn, TargetTemperature, dt);
        }

        private float CalculateAmbientTemperature()
        {
            float temp = 20f; 
            switch (CurrentSeason)
            {
                case Season.Spring: temp += 2f; break;
                case Season.Summer: temp += 15f; break;
                case Season.Autumn: temp += 0f; break;
                case Season.Winter: temp -= 10f; break;
            }

            switch (CurrentTimeOfDay)
            {
                case TimeOfDay.Morning: temp -= 2f; break;
                case TimeOfDay.Noon: temp += 3f; break;
                case TimeOfDay.Night: temp -= 5f; break;
            }

            switch (CurrentWeather)
            {
                case Weather.Sunny: temp += 2f; break;
                case Weather.Cloudy: temp -= 1f; break;
                case Weather.Rainy: temp -= 3f; break;
            }

            return temp;
        }

        private void StartWeatherCycle()
        {
            StopWeatherCycle();
            _weatherCts = new CancellationTokenSource();
            WeatherCycleLoopAsync(_weatherCts.Token).Forget();
        }

        private void StopWeatherCycle()
        {
            if (_weatherCts != null)
            {
                _weatherCts.Cancel();
                _weatherCts.Dispose();
                _weatherCts = null;
            }
        }

        private async UniTaskVoid WeatherCycleLoopAsync(CancellationToken ct)
        {
            while (!ct.IsCancellationRequested)
            {
                CurrentWeather = (Weather)Random.Range(0, 3);
                Debug.Log($"[RoomEnvironment] 天候が {CurrentWeather} に変化しました。外気温はこれから {CalculateAmbientTemperature():0.0}度 へ向かう（今 {OutdoorTemperature:0.0}度）");

                await UniTask.Delay(System.TimeSpan.FromSeconds(60f), cancellationToken: ct);
            }
        }
    }
}
