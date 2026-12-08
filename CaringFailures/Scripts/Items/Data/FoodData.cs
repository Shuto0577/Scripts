using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// 餌のデータ。
    /// 食べると満腹度が増加する。
    /// ショップで購入できる特殊効果付き餌はパラメータ変動やステータス改善効果を持つ。
    /// </summary>
    [CreateAssetMenu(menuName = "CaringFailures/Items/Food/Basic", fileName = "NewFood")]
    public class FoodData : ItemData
    {
        [Header("価格設定")]
        [SerializeField] private float _basePriceMin = 50f;
        [SerializeField] private float _basePriceMax = 200f;

        [Header("基本効果")]
        [Tooltip("食べたときの満腹度増加量")]
        [SerializeField] private float _satisfactionAmount = 50f;

        [Tooltip("食べ終わったときに食べこぼしの汚れが出る確率。1にすると必ず散らかす")]
        [Range(0f, 1f)]
        [SerializeField] private float _messChance = 0.3f;

        [Header("特殊効果（パラメータ変動）")]
        [SerializeField] private ParameterEffect[] _parameterEffects = new ParameterEffect[0];

        [Header("特殊効果（ステータス改善）")]
        [SerializeField] private StatusEffect[] _statusEffects = new StatusEffect[0];

        public float BasePriceMin => _basePriceMin;
        public float BasePriceMax => _basePriceMax;
        public float SatisfactionAmount => _satisfactionAmount;
        public float MessChance => _messChance;
        public ParameterEffect[] ParameterEffects => _parameterEffects;
        public StatusEffect[] StatusEffects => _statusEffects;

        /// <summary>餌袋は盛るたびに中身が減る（実体の FoodBagContents が残量を持つ）</summary>
        public override bool WearsOut => true;
        public override string WearLabel => "残り";

        /// <summary>
        /// 実際に回復する満腹度を計算する。既定では SatisfactionAmount に充填率（長押しで盛り付けた量の割合）
        /// を掛けるだけだが、ヘルシーフードのように「デブになる値を超えない」といった特殊な計算が必要な餌は
        /// このメソッドをオーバーライドするサブクラスを作ること。
        /// </summary>
        /// <param name="monster">食べる世話対象</param>
        /// <param name="fillRatio">容器の充填率（0.0～1.0）</param>
        public virtual float GetFullnessGain(BaseCaringTargetBehaviour monster, float fillRatio)
        {
            return _satisfactionAmount * fillRatio;
        }

        /// <summary>
        /// 満腹度・パラメータ効果・ステータス効果の適用後、食べ終わった瞬間に呼ばれる。
        /// プロテインの攻撃力上昇やジャンクフードの食べ散らかしなど、単純なパラメータ変動で
        /// 表現できない餌は、このメソッドをオーバーライドするサブクラスを作ること。
        /// </summary>
        public virtual void OnEaten(BaseCaringTargetBehaviour monster)
        {
        }
    }
}
