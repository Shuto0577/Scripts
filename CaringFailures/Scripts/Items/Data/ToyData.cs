using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// 遊び道具のデータ。
    ///
    /// 遊び道具の数値はすべてここに集約する（価格・耐久度・遊び時間・遊び方の配分・パラメータ効果）。
    /// 道具の Behaviour 側は「いつ効果を出すか」というロジックだけを持ち、効果量を自前で持たない。
    /// 同じ効果の設定場所が2か所に分かれると、どちらが効いているのか分からなくなるため。
    /// Behaviour に残してよい数値は、破片の飛ぶ勢いのような「パラメータに影響しない見た目の調整値」だけ。
    ///
    /// 効果が始まる条件（見つめられている間・音楽が鳴っている間など）は道具ごとに違うので、
    /// その判断だけは各 Behaviour が行い、ここの Apply〜 メソッドを呼ぶ。
    /// </summary>
    [CreateAssetMenu(menuName = "CaringFailures/Items/Toy", fileName = "NewToy")]
    public class ToyData : ItemData
    {
        [Header("価格設定")]
        [SerializeField] private float _basePriceMin = 100f;
        [SerializeField] private float _basePriceMax = 400f;

        [Header("耐久度")]
        [Tooltip("化け物の攻撃力がそのまま引かれ、0以下で破壊される。0なら無限耐久。" +
                 "壊れる道具の耐久度はここが唯一の定義元（BreakableObject 側には持たせない）")]
        [SerializeField] private int _durability = 0;

        [Header("化け物の遊び方")]
        [Tooltip("化け物が自律的にこの道具で遊ぼうとする確率（0.0〜1.0）。高いほど選ばれやすく壊れやすい")]
        [SerializeField] private float _autonomousPlayProbability = 0.3f;

        [Tooltip("一度遊び始めてから遊び続ける時間の最小値（秒）")]
        [SerializeField] private float _playDurationMin = 8f;

        [Tooltip("遊び続ける時間の最大値（秒）")]
        [SerializeField] private float _playDurationMax = 16f;

        [Tooltip("遊び時間中、一拍ごとにどの遊び方を選ぶかの配分。重みの比で抽選する。" +
                 "未設定だと叩くだけになる")]
        [SerializeField] private ToyPlayActionWeight[] _playActions = new ToyPlayActionWeight[0];

        [Header("効果：殴られた1回ごと")]
        [Tooltip("サンドバッグ・ボールのように、叩かれることで効果が出る道具で使う")]
        [SerializeField] private ParameterEffect[] _onStrikeEffects = new ParameterEffect[0];

        [Header("効果：効いている間の毎秒量")]
        [Tooltip("効き始める条件は道具ごとに違う（人形＝見つめられている間、ラジカセ＝鳴っている間、" +
                 "レーザーポインター＝化け物が反応している間）。使わない道具は空のままでよい")]
        [SerializeField] private ParameterEffect[] _continuousEffects = new ParameterEffect[0];

        [Header("効果：噴火状態の化け物への追加（毎秒量）")]
        [Tooltip("ラジカセの騒音のように、噴火中の化け物には逆効果になる道具で使う。" +
                 "使わない道具は空のままでよい")]
        [SerializeField] private ParameterEffect[] _eruptionExtraEffects = new ParameterEffect[0];

        [Header("効果：一定間隔ごとに、この中から1つだけ抽選して適用")]
        [Tooltip("テレビのように、見つめ続けていると時々ランダムな変化が起きる道具で使う。" +
                 "使わない道具は空のままでよい")]
        [SerializeField] private ParameterEffect[] _intervalEffects = new ParameterEffect[0];

        [Tooltip("上の抽選を行う間隔（秒）")]
        [SerializeField] private float _intervalEffectSeconds = 5f;

        public float BasePriceMin => _basePriceMin;
        public float BasePriceMax => _basePriceMax;
        public int Durability => _durability;
        public override bool WearsOut => _durability > 0;
        public float AutonomousPlayProbability => _autonomousPlayProbability;
        public float IntervalEffectSeconds => _intervalEffectSeconds;

        /// <summary>遊び続ける時間を、設定された最小〜最大の範囲で抽選する。</summary>
        public float PickPlayDuration() => Random.Range(_playDurationMin, _playDurationMax);

        /// <summary>
        /// 次の遊び方を重み付きで抽選する。
        /// 配分が未設定の道具は、叩くだけの道具として扱う。
        /// </summary>
        public ToyPlayAction PickPlayAction() => ToyPlayActionWeight.Pick(_playActions);

        /// <summary>殴られた1回ぶんの効果を適用する。</summary>
        public void ApplyStrikeEffects(BaseCaringTargetBehaviour target)
            => ApplyAsPlayEffects(target, _onStrikeEffects, 1f);

        /// <summary>効いている間の効果を、経過時間ぶん適用する。</summary>
        public void ApplyContinuousEffects(BaseCaringTargetBehaviour target, float deltaTime)
            => ApplyAsPlayEffects(target, _continuousEffects, deltaTime);

        /// <summary>
        /// 一定間隔ごとの効果を1つだけ抽選して適用する。候補が空なら何も起きない。
        /// </summary>
        public void ApplyRandomIntervalEffect(BaseCaringTargetBehaviour target)
        {
            if (_intervalEffects.Length == 0) return;

            var effect = _intervalEffects[Random.Range(0, _intervalEffects.Length)];
            target.ApplyPlayEffect(effect.targetParameter, effect.amount);
        }

        /// <summary>
        /// 噴火状態の化け物への追加効果を、経過時間ぶん適用する。
        /// 遊びの効果ではなく騒音によるストレスのため、遊び補正（メランコリー・遊び好き）は掛けない。
        /// </summary>
        public void ApplyEruptionExtraEffects(BaseCaringTargetBehaviour target, float deltaTime)
        {
            foreach (var effect in _eruptionExtraEffects)
                target.Parameters.AddParameter(effect.targetParameter, effect.amount * deltaTime, ParameterChangeCause.Play);
        }

        /// <summary>
        /// 遊びの効果として適用する。
        /// メランコリーによる減衰と「遊び好き」性格の増幅を必ず通すため、
        /// Parameters へ直接書かず ApplyPlayEffect を経由する。
        /// </summary>
        private static void ApplyAsPlayEffects(BaseCaringTargetBehaviour target, ParameterEffect[] effects, float scale)
        {
            foreach (var effect in effects)
                target.ApplyPlayEffect(effect.targetParameter, effect.amount * scale);
        }
    }
}
