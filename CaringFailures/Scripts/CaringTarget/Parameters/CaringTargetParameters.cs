using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace CaringFailures
{
    [RequireComponent(typeof(CaringTargetStatus))]
    [RequireComponent(typeof(CaringTargetPersonality))]
    public class CaringTargetParameters : MonoBehaviour

    {
        /// <summary>環境（温度・部屋の汚れ）への反応を処理する間隔（秒）。設定値は「/秒」で扱う。</summary>
        private const float EnvironmentCheckIntervalSeconds = 1f;

        /// <summary>
        /// 喜怒哀楽による不満度の増減を掛ける間隔（秒）。設定値は「/秒」で扱う。
        /// 反対向きの自然変化を止めておく時間（CounterFactorWindowSeconds）より短くしておくこと。
        /// </summary>
        private const float EmotionPressureIntervalSeconds = 1f;

        /// <summary>
        /// 汚れ・ゴミに触れているかを調べる間隔（秒）。環境の間隔（1秒）だと、
        /// 歩きながらシミやゴミを踏んで通り過ぎたときに取りこぼすため短くしている。
        /// </summary>
        private const float DirtContactCheckIntervalSeconds = 0.25f;

        /// <summary>
        /// 原因のある変動があってから、反対向きの自然変化を止めておく時間（秒）。
        /// 環境やステータス効果は1秒ごとに掛かるため、その間隔より少しだけ長くして、次の回まで途切れないようにする。
        /// </summary>
        private const float CounterFactorWindowSeconds = 1.1f;

        /// <summary>パラメータごとに、原因のある変動で最後に増えた／減った時刻（Time.time）。</summary>
        private readonly Dictionary<ParameterType, float> _lastRiseTime = new Dictionary<ParameterType, float>();
        private readonly Dictionary<ParameterType, float> _lastFallTime = new Dictionary<ParameterType, float>();

        [SerializeField] private CaringTargetSpeciesData _speciesData;
        public CaringTargetSpeciesData SpeciesData => _speciesData;

        private CaringTargetStatus _statusController;
        private CaringTargetPersonality _personality;
        private CaringTargetDirtContactSensor _dirtContact;
        private CaringTargetMessEmitter _messEmitter;
        private readonly Dictionary<ParameterType, float> _parameters = new Dictionary<ParameterType, float>();

        public const float MaxValue = 500f;
        public const float MinValue = 0f;

        public event Action<ParameterType, float> OnParameterChanged;

        /// <summary>
        /// 原因のある変動・自然変動で値が動いたとき（パラメータ, 実際に動いた量, 原因）。
        /// 上限・下限で止まったぶんは含まない。SetParameter による直接設定では呼ばれない。
        /// </summary>
        public event Action<ParameterType, float, ParameterChangeCause> OnParameterChangedByCause;

        /// <summary>
        /// 不満度がMaxに達したとき。ゲームオーバーではない。
        /// 化け物がプレイヤーを追って捕まえ、殺しに来るきっかけとして使う（ゲームオーバーは体力0で確定する）。
        /// </summary>
        public event Action OnDissatisfactionMaxed;

        private void Awake()
        {
            _statusController = GetComponent<CaringTargetStatus>();
            _personality = GetComponent<CaringTargetPersonality>();
            _dirtContact = new CaringTargetDirtContactSensor(GetComponent<UnityEngine.AI.NavMeshAgent>());

            // 汚れを出さない世話対象（MessEmitter を持たない種類）もあるため、無ければ猶予は使わないだけでよい
            TryGetComponent(out _messEmitter);
            InitializeParameters();
        }

        private void OnEnable()
        {
            if (_messEmitter != null) _messEmitter.MessMade += OnOwnMessMade;

            RunNaturalFluctuationAsync(this.GetCancellationTokenOnDestroy()).Forget();
            RunThresholdCheckAsync(this.GetCancellationTokenOnDestroy()).Forget();
            RunEnvironmentEffectsAsync(this.GetCancellationTokenOnDestroy()).Forget();
            RunDirtContactAsync(this.GetCancellationTokenOnDestroy()).Forget();
            RunEmotionPressureAsync(this.GetCancellationTokenOnDestroy()).Forget();
        }

        private void OnDisable()
        {
            if (_messEmitter != null) _messEmitter.MessMade -= OnOwnMessMade;
        }

        private void OnOwnMessMade(Vector3 position)
        {
            _dirtContact.BeginOwnMessGrace(position, _speciesData.OwnMessGraceRadius);
        }

        private void InitializeParameters()
        {
            _parameters[ParameterType.Joy] = 250f;
            _parameters[ParameterType.Anger] = 0f;
            _parameters[ParameterType.Sorrow] = 0f;
            _parameters[ParameterType.Fun] = 250f;
            _parameters[ParameterType.Cleanliness] = 500f;
            // デブ（既定450以上）の状態で始まらず、放っておくと世話時間の途中で空腹（既定100以下）になる量
            _parameters[ParameterType.Fullness] = 350f;
            _parameters[ParameterType.Dissatisfaction] = 0f;
        }

        public float GetParameter(ParameterType type)
        {
            return _parameters.TryGetValue(type, out float val) ? val : 0f;
        }

        /// <summary>
        /// 指定パラメータを最大値にする（L.O.V.E.・マカ等「Maxにする」効果用）。
        /// MaxValue を直接参照するため、将来 Max 値が世話対象の種類ごとに変動する設計に
        /// 変わった場合も、この呼び出し側を書き換える必要はない。
        /// </summary>
        public void SetParameterToMax(ParameterType type, ParameterChangeCause cause)
            => SetParameterWithCause(type, MaxValue, cause);

        /// <summary>
        /// 撫でる・遊ぶ・環境・ステータス効果など、原因のある変動を加える。
        /// 変動した向きを記録し、同じパラメータの反対向きの自然変化をしばらく止める（AddNaturalDrift 参照）。
        /// 不満度が上がったときは、つられて怒も上がる（RaiseAngerByDissatisfaction 参照）。
        /// </summary>
        public void AddParameter(ParameterType type, float amount, ParameterChangeCause cause)
        {
            if (!TryScaleAmount(type, ref amount)) return;

            ApplyCausedChange(type, GetParameter(type) + amount, cause);
        }

        /// <summary>
        /// 原因のある変動として、指定した値へ合わせる（鎮静剤の「怒を0にする」、ST-Remover の「閾値から25離す」等）。
        /// AddParameter と違い性格による倍率は掛けない。掛けると短気の怒の減少が半分になる等、狙った値にならないため。
        /// 原因の記録・反対向きの自然変化の停止・不満度につられた怒の上昇は AddParameter と同じく行う。
        /// </summary>
        public void SetParameterWithCause(ParameterType type, float value, ParameterChangeCause cause)
        {
            if (!CanChange(type, value - GetParameter(type))) return;

            ApplyCausedChange(type, value, cause);
        }

        private void ApplyCausedChange(ParameterType type, float value, ParameterChangeCause cause)
        {
            float amount = value - GetParameter(type);
            if (amount > 0f) _lastRiseTime[type] = Time.time;
            else if (amount < 0f) _lastFallTime[type] = Time.time;

            float applied = ApplyValue(type, value);
            ReportChange(type, applied, cause);

            if (type == ParameterType.Dissatisfaction && applied > 0f && !IsEmotionPressure(cause))
                RaiseAngerByDissatisfaction(applied);
        }

        /// <summary>
        /// 仕様「怒：不満度上昇でランダム値上昇」。上がった不満度に、種族ごとの範囲で抽選した倍率を掛けて怒へ足す。
        /// 喜怒哀楽が原因の上昇は除く。含めると怒→不満度→怒…と互いを押し上げ続けて止まらなくなるため。
        ///
        /// この怒は、怒の自然減少を止めない（AddParameter を通さない）。
        /// 止めると、空腹・不潔などで不満度が少しずつ上がり続ける間は怒が一切下がらず、
        /// 噴火したまま近づけない → 洗えない・撫でられない → さらに不満度が上がる、と抜け出せなくなるため。
        /// </summary>
        private void RaiseAngerByDissatisfaction(float dissatisfactionRise)
        {
            if (_speciesData == null) return;

            float amount = dissatisfactionRise * UnityEngine.Random.Range(
                _speciesData.AngerPerDissatisfactionRiseMin, _speciesData.AngerPerDissatisfactionRiseMax);
            if (!TryScaleAmount(ParameterType.Anger, ref amount)) return;

            ReportChange(ParameterType.Anger,
                ApplyValue(ParameterType.Anger, GetParameter(ParameterType.Anger) + amount),
                ParameterChangeCause.DissatisfactionRise);
        }

        private static bool IsEmotionPressure(ParameterChangeCause cause)
            => cause == ParameterChangeCause.AngerPressure || cause == ParameterChangeCause.SorrowPressure;

        private void ReportChange(ParameterType type, float applied, ParameterChangeCause cause)
        {
            if (applied != 0f) OnParameterChangedByCause?.Invoke(type, applied, cause);
        }

        /// <summary>
        /// 時間経過による自然な増減を加える。反対向きに動かす原因がかかっている間は加えない。
        ///
        /// 両方を同時に掛けると打ち消し合い、原因があっても値がほとんど動かなくなる
        /// （例：部屋が汚れて怒りが毎秒 +1 されても、自然減少の -1.5 に負けて一切上がらない）。
        /// 仕様書の「不満度は上昇条件がなければ徐々に減少」「哀は撫でる・遊ぶをしないと上昇し続ける」の通り、
        /// 自然変化は反対向きの原因が無いときだけ働くものとして扱う。
        /// </summary>
        public void AddNaturalDrift(ParameterType type, float amount, ParameterChangeCause cause)
        {
            if (amount < 0f && IsRecent(_lastRiseTime, type)) return;
            if (amount > 0f && IsRecent(_lastFallTime, type)) return;
            if (!TryScaleAmount(type, ref amount)) return;

            ReportChange(type, ApplyValue(type, GetParameter(type) + amount), cause);
        }

        /// <summary>
        /// 変動を受け付けるか判定し、性格による倍率を掛ける（撫でる・遊ぶ・投薬・自然変動すべてに共通適用）。
        /// </summary>
        private bool TryScaleAmount(ParameterType type, ref float amount)
        {
            if (!CanChange(type, amount)) return false;

            if (amount != 0f) amount *= _personality.GetParameterMultiplier(type, amount > 0f);
            return true;
        }

        /// <summary>この向きの変動を受け付けるか（倍率は掛けない）。</summary>
        private bool CanChange(ParameterType type, float amount)
        {
            if (type == ParameterType.PlayerHealth) return false;

            // 居眠り中は、不満度の上昇を無視する
            if (type == ParameterType.Dissatisfaction && amount > 0f && _statusController.HasStatus(StatusType.Napping))
                return false;

            return true;
        }

        private static bool IsRecent(Dictionary<ParameterType, float> lastTimes, ParameterType type)
            => lastTimes.TryGetValue(type, out float time) && Time.time - time < CounterFactorWindowSeconds;

        /// <summary>
        /// 指定パラメータを特定の値にする。
        /// AddParameter と違い「変動量」ではなく「結果の値」を与えるため、
        /// 性格による増減の倍率は掛からない（意図した値にそのまま合わせるための入口）。
        /// デバッグでの状態再現や、シフト開始時の初期値設定に使う。
        /// </summary>
        public void SetParameter(ParameterType type, float value)
        {
            if (type == ParameterType.PlayerHealth) return;

            ApplyValue(type, value);
        }

        /// <summary>
        /// 不満度をMaxのまま動かなくする。不満度Maxで化け物がプレイヤーを追い始めたら、
        /// もう引き返せないので、薬などで下げられないようにする。
        /// </summary>
        public void LockDissatisfactionAtMax()
        {
            ApplyValue(ParameterType.Dissatisfaction, MaxValue);
            _isDissatisfactionLocked = true;
        }

        private bool _isDissatisfactionLocked;

        /// <returns>実際に動いた量（上限・下限で止まったぶんは含まない）</returns>
        private float ApplyValue(ParameterType type, float value)
        {
            if (type == ParameterType.Dissatisfaction && _isDissatisfactionLocked) return 0f;

            float current = GetParameter(type);
            float next = Mathf.Clamp(value, MinValue, MaxValue);

            if (Mathf.Approximately(current, next)) return 0f;

            _parameters[type] = next;
            OnParameterChanged?.Invoke(type, next);

            if (type == ParameterType.Dissatisfaction && next >= MaxValue)
                OnDissatisfactionMaxed?.Invoke();

            return next - current;
        }

        private async UniTaskVoid RunNaturalFluctuationAsync(CancellationToken ct)
        {
            while (!ct.IsCancellationRequested)
            {
                await UniTask.Yield(PlayerLoopTiming.Update, ct);
                if (!GameStateMachine.IsCaringPhaseActive) continue;
                if (_speciesData == null) continue;

                float dt = Time.deltaTime;
                const ParameterChangeCause cause = ParameterChangeCause.TimePassage;
                AddNaturalDrift(ParameterType.Joy, -_speciesData.JoyDecayRate * dt, cause);
                AddNaturalDrift(ParameterType.Anger, -_speciesData.AngerDecayRate * dt, cause);
                AddNaturalDrift(ParameterType.Sorrow, _speciesData.SorrowIncreaseRate * dt, cause);
                AddNaturalDrift(ParameterType.Fun, -_speciesData.FunDecayRate * dt, cause);
                AddNaturalDrift(ParameterType.Fullness, -_speciesData.FullnessDecayRate * dt, cause);

                // 不満度の自然減少。ルンルンや居眠り中は減少速度を上げる（世話対象の種類ごとの実装側で加算）
                AddNaturalDrift(ParameterType.Dissatisfaction, -_speciesData.DissatisfactionDecayRate * dt, cause);
            }
        }

        private async UniTaskVoid RunThresholdCheckAsync(CancellationToken ct)
        {
            while (!ct.IsCancellationRequested)
            {
                await UniTask.Yield(PlayerLoopTiming.Update, ct);
                if (!GameStateMachine.IsCaringPhaseActive) continue;
                if (_speciesData == null) continue;

                // 喜怒哀楽は排他的に付与する（優先度：怒 > 哀 > 喜 > 楽）
                // 上位ステータスが付与された場合、下位ステータスを強制解除する
                UpdateExclusiveEmotionStatuses();

                UpdateStatusByThreshold(ParameterType.Fullness, _speciesData.HungryThreshold, StatusType.Hungry, false);
                UpdateStatusByThreshold(ParameterType.Cleanliness, _speciesData.DirtyThreshold, StatusType.Dirty, false);

                UpdateStatusByThreshold(ParameterType.Fullness, _speciesData.FatThreshold, StatusType.Fat, true);
                UpdateStatusByThreshold(ParameterType.Dissatisfaction, _speciesData.RampageCrisisThreshold, StatusType.RampageCrisis, true);
            }
        }

        /// <summary>
        /// 部屋の環境（温度・汚れ）に対する反応を一定間隔で処理する。
        /// 何度を好むか・汚れを嫌うかは種族データが持つため、この処理自体は
        /// 世話対象の種類によらず共通。
        /// </summary>
        private async UniTaskVoid RunEnvironmentEffectsAsync(CancellationToken ct)
        {
            while (!ct.IsCancellationRequested)
            {
                await UniTask.Delay(TimeSpan.FromSeconds(EnvironmentCheckIntervalSeconds), cancellationToken: ct);
                if (!GameStateMachine.IsCaringPhaseActive) continue;
                if (_speciesData == null || RoomEnvironment.Instance == null) continue;

                float temperature = RoomEnvironment.Instance.RoomTemperature;
                if (temperature < _speciesData.PreferredTemperatureMin || temperature > _speciesData.PreferredTemperatureMax)
                {
                    AddParameter(ParameterType.Dissatisfaction, _speciesData.TemperatureDissatisfactionRate,
                        ParameterChangeCause.RoomTemperature);
                }

                // 仕様「部屋のゴミや排泄物はない方が好み。あると怒が徐々に上昇する」。モップで拭くシミは含めない
                if (_speciesData.DislikesRoomGarbage &&
                    RoomEnvironment.Instance.RoomGarbageLevel > _speciesData.RoomGarbageTolerance)
                {
                    AddParameter(ParameterType.Anger, _speciesData.RoomGarbageAngerRate, ParameterChangeCause.RoomGarbage);
                }
            }
        }

        /// <summary>
        /// 喜怒哀楽の値に応じて不満度を増減させる。
        /// 怒・哀は「上げ始める値」を超えた分に比例して不満度を上げ、喜・楽は値に比例して下げる。
        /// 量は「その感情がMaxのときの /秒」。
        /// 世話（撫でる・遊ぶ・掃除など）で感情を動かすことが、負け条件である不満度まで届くようにするため。
        ///
        /// 怒・哀に上げ始める値を設けるのは、少しでも怒・哀があると不満度が上がり続け、
        /// その間は不満度の自然減少も止まって、世話をしていても下がる時間が無くなるため。
        /// </summary>
        private async UniTaskVoid RunEmotionPressureAsync(CancellationToken ct)
        {
            while (!ct.IsCancellationRequested)
            {
                await UniTask.Delay(TimeSpan.FromSeconds(EmotionPressureIntervalSeconds), cancellationToken: ct);
                if (!GameStateMachine.IsCaringPhaseActive) continue;
                if (_speciesData == null) continue;

                AddEmotionPressure(ParameterType.Anger, _speciesData.AngerDissatisfactionRate,
                    _speciesData.AngerPressureStart, ParameterChangeCause.AngerPressure);
                AddEmotionPressure(ParameterType.Sorrow, _speciesData.SorrowDissatisfactionRate,
                    _speciesData.SorrowPressureStart, ParameterChangeCause.SorrowPressure);
                AddEmotionPressure(ParameterType.Joy, -_speciesData.JoyDissatisfactionRelief,
                    MinValue, ParameterChangeCause.JoyRelief);
                AddEmotionPressure(ParameterType.Fun, -_speciesData.FunDissatisfactionRelief,
                    MinValue, ParameterChangeCause.FunRelief);
            }
        }

        /// <param name="ratePerSecondAtMax">その感情がMaxのときの不満度の変化（/秒）。減らす感情は負の値</param>
        /// <param name="startValue">感情がこの値を超えた分だけ効かせる。この値以下では不満度を動かさない</param>
        private void AddEmotionPressure(ParameterType emotion, float ratePerSecondAtMax, float startValue,
            ParameterChangeCause cause)
        {
            float ratio = Mathf.Clamp01((GetParameter(emotion) - startValue) / (MaxValue - startValue));
            float amount = ratePerSecondAtMax * ratio * EmotionPressureIntervalSeconds;
            if (amount != 0f) AddParameter(ParameterType.Dissatisfaction, amount, cause);
        }

        /// <summary>
        /// 部屋の汚れやゴミに触れている間、清潔度を下げる（仕様：清潔度は部屋の汚れやゴミに触れることで減少）。
        /// 部屋が汚れているだけでは下がらない。不潔は世話対象自体の汚れであり、触れて体に付いたぶんだけ下がる。
        /// </summary>
        private async UniTaskVoid RunDirtContactAsync(CancellationToken ct)
        {
            while (!ct.IsCancellationRequested)
            {
                await UniTask.Delay(TimeSpan.FromSeconds(DirtContactCheckIntervalSeconds), cancellationToken: ct);
                if (!GameStateMachine.IsCaringPhaseActive) continue;
                if (_speciesData == null) continue;
                if (!_dirtContact.IsTouchingDirtOrGarbage()) continue;

                AddParameter(ParameterType.Cleanliness,
                    -_speciesData.DirtContactCleanlinessLossRate * DirtContactCheckIntervalSeconds,
                    ParameterChangeCause.DirtContact);
            }
        }

        /// <summary>
        /// 喜怒哀楽の感情ステータスを排他的に付与・解除します。
        /// 優先度：怒（Eruption）＞ 哀（Melancholy）＞ 喜（HighTension）＞ 楽（Cheerful）
        /// 上位ステータスが付与されている間は、下位ステータスを強制解除します。
        /// </summary>
        private void UpdateExclusiveEmotionStatuses()
        {
            bool meetsEruption   = GetParameter(ParameterType.Anger) >= _speciesData.EruptionThreshold;
            bool meetsMelancholy = GetParameter(ParameterType.Sorrow) >= _speciesData.MelancholyThreshold;
            bool meetsHighTension= GetParameter(ParameterType.Joy) >= _speciesData.HighTensionThreshold;
            bool meetsCheerful   = GetParameter(ParameterType.Fun) >= _speciesData.CheerfulThreshold;

            // 噴火（最優先）
            if (meetsEruption)
            {
                if (!_statusController.HasStatus(StatusType.Eruption))   _statusController.AddStatus(StatusType.Eruption);
                if (_statusController.HasStatus(StatusType.Melancholy))  _statusController.RemoveStatus(StatusType.Melancholy);
                if (_statusController.HasStatus(StatusType.HighTension)) _statusController.RemoveStatus(StatusType.HighTension);
                if (_statusController.HasStatus(StatusType.Cheerful))    _statusController.RemoveStatus(StatusType.Cheerful);
                return;
            }
            if (_statusController.HasStatus(StatusType.Eruption)) _statusController.RemoveStatus(StatusType.Eruption);

            // メランコリー（2位）
            if (meetsMelancholy)
            {
                if (!_statusController.HasStatus(StatusType.Melancholy))  _statusController.AddStatus(StatusType.Melancholy);
                if (_statusController.HasStatus(StatusType.HighTension)) _statusController.RemoveStatus(StatusType.HighTension);
                if (_statusController.HasStatus(StatusType.Cheerful))    _statusController.RemoveStatus(StatusType.Cheerful);
                return;
            }
            if (_statusController.HasStatus(StatusType.Melancholy)) _statusController.RemoveStatus(StatusType.Melancholy);

            // ハイテンション（3位）
            if (meetsHighTension)
            {
                if (!_statusController.HasStatus(StatusType.HighTension)) _statusController.AddStatus(StatusType.HighTension);
                if (_statusController.HasStatus(StatusType.Cheerful))     _statusController.RemoveStatus(StatusType.Cheerful);
                return;
            }
            if (_statusController.HasStatus(StatusType.HighTension)) _statusController.RemoveStatus(StatusType.HighTension);

            // ルンルン（最低位）
            if (meetsCheerful)
            {
                if (!_statusController.HasStatus(StatusType.Cheerful)) _statusController.AddStatus(StatusType.Cheerful);
            }
            else
            {
                if (_statusController.HasStatus(StatusType.Cheerful)) _statusController.RemoveStatus(StatusType.Cheerful);
            }
        }

        private void UpdateStatusByThreshold(ParameterType paramType, float threshold, StatusType status, bool checkAbove)
        {
            float val = GetParameter(paramType);
            bool meetsCondition = checkAbove ? (val >= threshold) : (val <= threshold);

            if (meetsCondition && !_statusController.HasStatus(status))
                _statusController.AddStatus(status);
            else if (!meetsCondition && _statusController.HasStatus(status))
                _statusController.RemoveStatus(status);
        }
    }
}
