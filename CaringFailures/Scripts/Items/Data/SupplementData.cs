using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// サプリメントのデータ。
    /// プレイヤー自身の強化・回復に使用する使い切りアイテム。
    /// インベントリに入れて持ち運び、使いたい場面で使用ボタンを押す
    /// （投薬と違い対象が自分自身なので、視線先に何も無くても使える）。
    /// 効果は SupplementEffect のサブクラス（ScriptableObject）で定義する。
    /// 新しい効果を追加するときは SupplementEffect を継承した SO を作るだけでよい。
    /// 価格は購入回数に応じて上昇する。
    /// </summary>
    [CreateAssetMenu(menuName = "CaringFailures/Items/Supplement/Basic", fileName = "NewSupplement")]
    public class SupplementData : ItemData
    {
        [Header("価格設定（購入回数で上昇）")]
        [SerializeField] private float _basePrice = 200f;
        [SerializeField] private float _priceIncreasePerPurchase = 50f;
        [SerializeField] private float _discountMin = 0f;
        [SerializeField] private float _discountMax = 100f;

        [Header("効果リスト（SupplementEffect SO をアサインする）")]
        [SerializeField] private SupplementEffect[] _effects = new SupplementEffect[0];

        [Tooltip("効果が出たときの音（パワーアップ音）。飲む音は上の「使ったときの音」に入れる")]
        [SerializeField] private SoundCue _effectSound;

        [Tooltip("効果が出たときにプレイヤーの周りに出すエフェクト（無ければ空でよい）。" +
                 "プレイヤーの足元（ルートの位置）に付けて出し、プレイヤーと一緒に動く。Looping はオフにすること")]
        [SerializeField] private ParticleSystem _effectParticles;

        public float BasePrice => _basePrice;
        public float PriceIncreasePerPurchase => _priceIncreasePerPurchase;
        public float DiscountMin => _discountMin;
        public float DiscountMax => _discountMax;
        public SupplementEffect[] Effects => _effects;

        /// <summary>
        /// プレイヤーにすべての効果を適用する。
        /// </summary>
        public void ApplyAllEffects(PlayerStats stats)
        {
            foreach (var effect in _effects)
            {
                if (effect != null)
                    effect.Apply(stats);
            }
        }

        /// <summary>
        /// 使用ボタンで自分自身に使う。効果を適用し、インベントリから消費する。
        /// </summary>
        public override bool TryUseOnSelf(PlayerInteraction interactor)
        {
            var stats = interactor.GetComponent<PlayerStats>();
            if (stats == null)
            {
                Debug.LogError($"[Supplement] {ItemName} を使おうとしたが、プレイヤーに PlayerStats が無い。",
                    interactor);
                return false;
            }

            ApplyAllEffects(stats);
            // 飲む音は ItemData の「使ったときの音」が鳴らす。こちらは効いたことを知らせる音
            if (_effectSound != null) WorldSoundPlayer.Play(_effectSound, interactor.transform.position, this);
            if (_effectParticles != null) WorldEffectPlayer.PlayAttached(_effectParticles, interactor.transform, this);

            // 使い切りなので、効果を適用したスロットをそのまま空にする
            interactor.GetComponent<PlayerInventory>()?.ConsumeSelected();

            Debug.Log($"[Supplement] {ItemName} を使用した。");
            return true;
        }
    }
}
