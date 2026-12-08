using UnityEngine;
using UnityEngine.Serialization;

namespace CaringFailures
{
    /// <summary>
    /// 世話対象の種類依存設定 ScriptableObject。
    /// 「種類（生物的種類）」による特性を定義する。個体差（性格）とは別概念。
    /// 例：StillHuman は暖かめが好き、汚れた部屋が嫌い。
    /// </summary>
    [CreateAssetMenu(menuName = "CaringFailures/CaringTarget/SpeciesData", fileName = "NewSpeciesData")]
    public class CaringTargetSpeciesData : ScriptableObject
    {
        [Header("紹介（タイトルの化け物選択で表示）")]
        [SerializeField] private string _displayName;
        [SerializeField, TextArea(3, 8)] private string _birthStory;
        [SerializeField, TextArea(3, 8)] private string _preferences;
        [Tooltip("各ステータスが付与されたときの行動傾向")]
        [SerializeField, TextArea(5, 15)] private string _statusBehaviours;

        [Header("ドンナキーモチ")]
        [Tooltip("ドンナキーモチの画面に出すドット絵とセリフ")]
        [SerializeField] private DonnaKiMochiProfile _donnaKiMochiProfile;

        [Header("世話シーン")]
        [Tooltip("この化け物を世話するシーン名。ビルド設定に登録しておくこと")]
        [SerializeField] private string _careRoomSceneName = "CareRoom";

        [Header("温度設定")]
        [Tooltip("好みの温度範囲（最低値）")]
        [SerializeField] private float _preferredTemperatureMin = 20f;
        [Tooltip("好みの温度範囲（最高値）")]
        [SerializeField] private float _preferredTemperatureMax = 30f;
        [Tooltip("好みの温度範囲外での不満度上昇速度（/秒）")]
        [SerializeField] private float _temperatureDissatisfactionRate = 1f;

        [Header("部屋の清潔感設定")]
        [Tooltip("部屋に落ちているゴミ・排泄物・破片を嫌うか（true ならそれらがある間は怒が上昇）。" +
                 "モップで拭くシミ（埃・食べこぼし）は含まない")]
        [FormerlySerializedAs("_dislikesRoomDirt")]
        [SerializeField] private bool _dislikesRoomGarbage = true;
        [Tooltip("部屋のゴミ・排泄物による怒り上昇速度（/秒）")]
        [FormerlySerializedAs("_roomDirtAngerRate")]
        [SerializeField] private float _roomGarbageAngerRate = 1f;
        [Tooltip("これを超えるゴミ・排泄物があると不快に感じる（RoomEnvironment.RoomGarbageLevel は 0～100）")]
        [FormerlySerializedAs("_roomDirtTolerance")]
        [SerializeField] private float _roomGarbageTolerance = 10f;
        [Tooltip("床のシミやゴミ（ゴミ・破片・排泄物）に触れている間の、清潔度の減少速度（/秒）")]
        [SerializeField, Min(0f)] private float _dirtContactCleanlinessLossRate = 5f;
        [Tooltip("排泄1回で下がる清潔度")]
        [SerializeField, Min(0f)] private float _excreteCleanlinessLoss = 50f;
        [Tooltip("排泄・食べこぼしをした場所からこの半径（m）の内側にいる間は、自分が出した汚れ・ゴミで清潔度が下がらない。" +
                 "範囲から一度出れば猶予は終わる。0なら猶予なし")]
        [SerializeField, Min(0f)] private float _ownMessGraceRadius = 1f;

        [Header("餌付け")]
        [Tooltip("容器いっぱいの餌を食べたときに上がる喜。盛った量（充填率）に比例する。" +
                 "ジャンクフードの「喜+30」はこれに上乗せされる")]
        [SerializeField, Min(0f)] private float _mealJoyGain = 20f;

        [Header("ステータス発動閾値（Max=500）")]
        [Tooltip("喜の値がこれ以上でハイテンション付与")]
        [SerializeField] private float _highTensionThreshold = 350f;
        [Tooltip("怒の値がこれ以上で噴火付与")]
        [SerializeField] private float _eruptionThreshold = 350f;
        [Tooltip("哀の値がこれ以上でメランコリー付与")]
        [SerializeField] private float _melancholyThreshold = 350f;
        [Tooltip("楽の値がこれ以上でルンルン付与")]
        [SerializeField] private float _cheerfulThreshold = 350f;
        [Tooltip("満腹度がこれ以下で空腹付与")]
        [SerializeField] private float _hungryThreshold = 100f;
        [Tooltip("清潔度がこれ以下で不潔付与")]
        [SerializeField] private float _dirtyThreshold = 100f;
        [Tooltip("満腹度がこれ以上でデブ付与")]
        [SerializeField] private float _fatThreshold = 450f;
        [Tooltip("不満度がこれ以上で暴走危機付与")]
        [SerializeField] private float _rampageCrisisThreshold = 400f;

        [Header("パラメータ自然変動速度（/秒）")]
        [Tooltip("喜の自然減少速度")]
        [SerializeField] private float _joyDecayRate = 2f;
        [Tooltip("怒の自然減少速度")]
        [SerializeField] private float _angerDecayRate = 1.5f;
        [Tooltip("哀の自然上昇速度（放置で増加）")]
        [SerializeField] private float _sorrowIncreaseRate = 1f;
        [Tooltip("楽の自然減少速度")]
        [SerializeField] private float _funDecayRate = 2f;
        [Tooltip("満腹度の自然減少速度")]
        [SerializeField] private float _fullnessDecayRate = 1f;
        [Tooltip("不満度の自然減少速度（上昇条件がなければ緩やかに減少）")]
        [SerializeField] private float _dissatisfactionDecayRate = 0.5f;

        [Header("喜怒哀楽による不満度の増減（その感情がMaxのときの /秒）")]
        [Tooltip("怒がMaxのときの、不満度の上昇速度。怒が下の「上げ始める値」を超えた分に比例する")]
        [SerializeField, Min(0f)] private float _angerDissatisfactionRate = 3f;
        [Tooltip("怒がこの値を超えると不満度を上げ始める。これ以下の怒では不満度は動かない")]
        [SerializeField, Range(0f, 450f)] private float _angerPressureStart = 150f;
        [Tooltip("哀がMaxのときの、不満度の上昇速度。哀が下の「上げ始める値」を超えた分に比例する")]
        [SerializeField, Min(0f)] private float _sorrowDissatisfactionRate = 5f;
        [Tooltip("哀がこの値を超えると不満度を上げ始める。これ以下の哀では不満度は動かない")]
        [SerializeField, Range(0f, 450f)] private float _sorrowPressureStart = 150f;
        [Tooltip("喜がMaxのときの、不満度の減少速度（喜の値に比例）")]
        [SerializeField, Min(0f)] private float _joyDissatisfactionRelief = 1f;
        [Tooltip("楽がMaxのときの、不満度の減少速度（楽の値に比例）")]
        [SerializeField, Min(0f)] private float _funDissatisfactionRelief = 0.8f;

        [Header("不満度の上昇につられて上がる怒（上がった不満度 × 最小～最大の間の抽選値）")]
        [Tooltip("喜怒哀楽が原因の不満度上昇では上がらない（怒と不満度が互いを押し上げ続けないため）")]
        [SerializeField, Min(0f)] private float _angerPerDissatisfactionRiseMin = 0.25f;
        [SerializeField, Min(0f)] private float _angerPerDissatisfactionRiseMax = 0.75f;

        public string DisplayName => string.IsNullOrEmpty(_displayName) ? name : _displayName;
        public string BirthStory => _birthStory;
        public string Preferences => _preferences;
        public string StatusBehaviours => _statusBehaviours;
        public string CareRoomSceneName => _careRoomSceneName;
        public DonnaKiMochiProfile DonnaKiMochiProfile => _donnaKiMochiProfile;

        public float PreferredTemperatureMin => _preferredTemperatureMin;
        public float PreferredTemperatureMax => _preferredTemperatureMax;
        public float TemperatureDissatisfactionRate => _temperatureDissatisfactionRate;
        public bool DislikesRoomGarbage => _dislikesRoomGarbage;
        public float RoomGarbageAngerRate => _roomGarbageAngerRate;
        public float RoomGarbageTolerance => _roomGarbageTolerance;
        public float DirtContactCleanlinessLossRate => _dirtContactCleanlinessLossRate;
        public float ExcreteCleanlinessLoss => _excreteCleanlinessLoss;
        public float OwnMessGraceRadius => _ownMessGraceRadius;
        public float MealJoyGain => _mealJoyGain;
        public float HighTensionThreshold => _highTensionThreshold;
        public float EruptionThreshold => _eruptionThreshold;
        public float MelancholyThreshold => _melancholyThreshold;
        public float CheerfulThreshold => _cheerfulThreshold;
        public float HungryThreshold => _hungryThreshold;
        public float DirtyThreshold => _dirtyThreshold;
        public float FatThreshold => _fatThreshold;
        public float RampageCrisisThreshold => _rampageCrisisThreshold;
        public float JoyDecayRate => _joyDecayRate;
        public float AngerDecayRate => _angerDecayRate;
        public float SorrowIncreaseRate => _sorrowIncreaseRate;
        public float FunDecayRate => _funDecayRate;
        public float FullnessDecayRate => _fullnessDecayRate;
        public float DissatisfactionDecayRate => _dissatisfactionDecayRate;
        public float AngerDissatisfactionRate => _angerDissatisfactionRate;
        public float AngerPressureStart => _angerPressureStart;
        public float SorrowPressureStart => _sorrowPressureStart;
        public float SorrowDissatisfactionRate => _sorrowDissatisfactionRate;
        public float JoyDissatisfactionRelief => _joyDissatisfactionRelief;
        public float FunDissatisfactionRelief => _funDissatisfactionRelief;
        public float AngerPerDissatisfactionRiseMin => _angerPerDissatisfactionRiseMin;
        public float AngerPerDissatisfactionRiseMax => Mathf.Max(_angerPerDissatisfactionRiseMin, _angerPerDissatisfactionRiseMax);

        /// <summary>
        /// パラメータ起因のステータス（喜怒哀楽＋空腹・不潔・デブ・暴走危機）について、
        /// 対応するパラメータ・閾値・上限/下限の判定方向を解決する。
        /// 閾値の実体はここ（種族データ）が単一の管理場所であり、
        /// ST-Remover（AllStatusRemoverMedicine）等はこれを参照するだけで良い。
        /// </summary>
        /// <param name="status">対象ステータス</param>
        /// <param name="param">対応するパラメータ（解決できた場合）</param>
        /// <param name="threshold">ステータス付与条件の閾値（解決できた場合）</param>
        /// <param name="isUpperThreshold">true: 閾値以上で付与（上限型）。false: 閾値以下で付与（下限型）。</param>
        /// <returns>パラメータ起因のステータスとして解決できたかどうか</returns>
        public bool TryGetParameterThreshold(StatusType status, out ParameterType param, out float threshold, out bool isUpperThreshold)
        {
            if (!TryGetDrivingParameter(status, out param, out isUpperThreshold))
            {
                threshold = 0f;
                return false;
            }

            threshold = status switch
            {
                StatusType.HighTension => _highTensionThreshold,
                StatusType.Eruption => _eruptionThreshold,
                StatusType.Melancholy => _melancholyThreshold,
                StatusType.Cheerful => _cheerfulThreshold,
                StatusType.Hungry => _hungryThreshold,
                StatusType.Dirty => _dirtyThreshold,
                StatusType.Fat => _fatThreshold,
                StatusType.RampageCrisis => _rampageCrisisThreshold,
                _ => throw new System.ArgumentOutOfRangeException(nameof(status), status, "しきい値の無いステータス"),
            };
            return true;
        }

        /// <summary>
        /// ステータスがどのパラメータで決まるかの対応関係。
        /// 閾値は世話対象の種類ごとに違うが、この対応関係自体は共通なので静的に持つ。
        /// シフトの抽選のように、種族データを持たない場所からも使えるようにするため。
        /// </summary>
        /// <param name="isUpperThreshold">true: 閾値以上で付与（上限型）。false: 閾値以下で付与（下限型）。</param>
        public static bool TryGetDrivingParameter(StatusType status, out ParameterType param, out bool isUpperThreshold)
        {
            switch (status)
            {
                case StatusType.HighTension:
                    param = ParameterType.Joy; isUpperThreshold = true; return true;
                case StatusType.Eruption:
                    param = ParameterType.Anger; isUpperThreshold = true; return true;
                case StatusType.Melancholy:
                    param = ParameterType.Sorrow; isUpperThreshold = true; return true;
                case StatusType.Cheerful:
                    param = ParameterType.Fun; isUpperThreshold = true; return true;
                case StatusType.Hungry:
                    param = ParameterType.Fullness; isUpperThreshold = false; return true;
                case StatusType.Dirty:
                    param = ParameterType.Cleanliness; isUpperThreshold = false; return true;
                case StatusType.Fat:
                    param = ParameterType.Fullness; isUpperThreshold = true; return true;
                case StatusType.RampageCrisis:
                    param = ParameterType.Dissatisfaction; isUpperThreshold = true; return true;
                default:
                    param = default;
                    isUpperThreshold = false;
                    return false;
            }
        }
    }
}
