using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// 薬のデータ。
    /// 世話対象への投薬で使用する。
    /// パラメータ変動やステータス改善効果を持つ。
    /// 価格は購入回数に応じて上昇する。
    /// </summary>
    [CreateAssetMenu(menuName = "CaringFailures/Items/Medicine/Basic", fileName = "NewMedicine")]
    public class MedicineData : ItemData
    {
        [Header("価格設定（購入回数で上昇）")]
        [SerializeField] private float _basePrice = 150f;
        [SerializeField] private float _priceIncreasePerPurchase = 30f;
        [SerializeField] private float _discountMin = 0f;
        [SerializeField] private float _discountMax = 80f;

        [Header("パラメータ効果")]
        [SerializeField] private ParameterEffect[] _parameterEffects = new ParameterEffect[0];

        [Header("ステータス効果")]
        [SerializeField] private StatusEffect[] _statusEffects = new StatusEffect[0];

        [Header("Special Effects（複合効果が必要な薬用。EmotionModifierMedicine・AllStatusRemoverMedicine等をアサインする）")]
        [SerializeField] private MedicineEffect[] _specialEffects = new MedicineEffect[0];

        public float BasePrice => _basePrice;
        public float PriceIncreasePerPurchase => _priceIncreasePerPurchase;
        public float DiscountMin => _discountMin;
        public float DiscountMax => _discountMax;
        public ParameterEffect[] ParameterEffects => _parameterEffects;
        public StatusEffect[] StatusEffects => _statusEffects;
        public MedicineEffect[] SpecialEffects => _specialEffects;
    }
}
