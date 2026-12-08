using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Assertions;

namespace CaringFailures
{
    /// <summary>
    /// 餌の容器。餌袋を持った状態で使用ボタンを長押しすると、袋を傾けて餌を流し込める
    /// （長押しで量の調整。最大まで入れたらこれ以上入れられない）。
    /// 世話対象が食べると、盛り付けた量に応じた満腹度が回復する。
    ///
    /// このクラスは「どれだけ入っているか」という数値だけを持ち、
    /// 流し込みの粒（FoodPourEffect）と盛り上がりの見た目（FoodPileVisual）は
    /// それぞれ専用のコンポーネントへ委ねる。
    /// </summary>
    public class FoodContainer : MonoBehaviour, IItemTarget, IItemDependentPrompt
    {
        // 設置物であり動いてほしくないため、Rigidbodyを持たせない（＝Static Collider）のが基本。
        // Rigidbodyを付ける必要が出た場合は ItemPhysicsSetup の Static 区分を使う。

        [Tooltip("容器に入れられる餌の最大量")]
        [SerializeField] private float _maxAmount = 100f;

        [Tooltip("長押し時、1秒間に盛り付けられる量")]
        [SerializeField] private float _fillRatePerSecond = 50f;

        [Tooltip("単押し（長押しでない一回のインタラクト）で盛り付けられる量")]
        [SerializeField] private float _fillAmountPerTap = 10f;

        [Header("演出")]
        [Tooltip("餌が落ちてくる位置。流し込みの粒がここを狙い、山もここを中心に盛り上がる")]
        [SerializeField] private Transform _fillPoint;

        [Tooltip("盛られた餌の山の見た目")]
        [SerializeField] private FoodPileVisual _pileVisual;

        /// <summary>餌が落ちてくる位置。StillHuman が食事中に頭を伸ばす先としても使う</summary>
        public Transform FillPoint => _fillPoint;

        public FoodData CurrentFood { get; private set; }

        /// <summary>現在盛り付けられている量（0～_maxAmount）</summary>
        public float CurrentAmount { get; private set; }

        /// <summary>容器の充填率（0.0～1.0）。世話対象が食べたときの満腹度回復量に反映される。</summary>
        public float FillRatio => _maxAmount > 0f ? Mathf.Clamp01(CurrentAmount / _maxAmount) : 0f;

        public bool IsFull => CurrentAmount >= _maxAmount;

        /// <summary>餌袋に FoodPourEffect が付いていないことを一度だけ報告するためのフラグ</summary>
        private bool _warnedNoPourEffect;

        /// <summary>餌袋に FoodBagContents が付いていないことを一度だけ報告するためのフラグ</summary>
        private bool _warnedNoBagContents;

        /// <summary>
        /// シーン上に存在する容器の一覧。
        /// 世話対象は「餌の入った容器があるか」を短い間隔で何度も調べるため、
        /// そのたびに FindObjectsByType を呼ばなくて済むよう容器側で登録する。
        /// </summary>
        private static readonly List<FoodContainer> ActiveContainers = new List<FoodContainer>();

        private void Awake()
        {
            Assert.IsNotNull(_fillPoint, "[FoodContainer] 盛り付け位置が未設定のため、" +
                                         "流し込みの粒がどこへ落ちるか決められない。");
            Assert.IsNotNull(_pileVisual, "[FoodContainer] 餌の山の見た目が未設定のため、" +
                                          "盛り付けても皿の上に何も現れない。");
        }

        private void OnEnable() => ActiveContainers.Add(this);

        private void OnDisable() => ActiveContainers.Remove(this);

        /// <summary>餌が入っている容器が1つでもあるかどうか。</summary>
        public static bool HasAnyFood()
        {
            foreach (var container in ActiveContainers)
            {
                if (container.CurrentFood != null) return true;
            }
            return false;
        }

        /// <summary>指定位置に最も近い、餌が入っている容器を返します。無ければ null。</summary>
        public static FoodContainer FindNearestWithFood(Vector3 position)
        {
            FoodContainer nearest = null;
            float nearestSqrDistance = float.MaxValue;

            foreach (var container in ActiveContainers)
            {
                if (container.CurrentFood == null) continue;

                float sqrDistance = (container.transform.position - position).sqrMagnitude;
                if (sqrDistance >= nearestSqrDistance) continue;

                nearestSqrDistance = sqrDistance;
                nearest = container;
            }

            return nearest;
        }

        public bool CanInteract(ItemData selectedItem)
        {
            if (selectedItem is not FoodData food) return false;
            // 空の容器には新しい餌を入れられる。同じ餌なら満杯になるまで追加できる。
            if (CurrentFood == null) return true;
            return CurrentFood == food && !IsFull;
        }

        public void OnInteract(PlayerInteraction interactor)
        {
            // 単押し：少量だけ盛り付ける
            AddFood(interactor, _fillAmountPerTap);
        }

        public void OnInteractHold(PlayerInteraction interactor)
        {
            // 長押し：時間に応じて量を調整しながら盛り付ける
            AddFood(interactor, _fillRatePerSecond * Time.deltaTime);
        }

        /// <summary>
        /// 餌袋から取り出した量だけ容器へ移す。
        /// 容器の空き・袋の残量の両方で頭打ちになるため、入れすぎによる溢れも、
        /// 袋に入っていない量の盛り付けも起きない。
        /// </summary>
        private void AddFood(PlayerInteraction interactor, float amount)
        {
            if (interactor == null) return;

            var item = interactor.GetSelectedItem() as FoodData;
            if (item == null) return;
            if (CurrentFood != null && CurrentFood != item) return; // 別の餌が既に入っている

            float room = _maxAmount - CurrentAmount;
            if (room <= 0f) return;

            var bag = interactor.GetHeldItemComponent<FoodBagContents>();
            if (bag == null)
            {
                if (_warnedNoBagContents) return;
                _warnedNoBagContents = true;
                Debug.LogError($"[FoodContainer] {item.ItemName} の実体に FoodBagContents が無いため、" +
                               "袋の残量を引けず盛り付けできない。餌のプレハブに付けること。", this);
                return;
            }

            float taken = bag.Take(Mathf.Min(amount, room));
            if (taken <= 0f) return;

            if (CurrentFood == null) CurrentFood = item;

            float previous = CurrentAmount;
            CurrentAmount += taken;

            _pileVisual.SetFillRatio(FillRatio);
            PlayPourEffect(interactor);

            if (CurrentAmount >= _maxAmount && previous < _maxAmount)
                Debug.Log($"[FoodContainer] {item.ItemName} で満杯になった。これ以上入れられない。", this);

            // 使い切った袋は手元から無くなる（完全購入制のため、次はショップで買い直す）
            if (bag.IsEmpty)
            {
                Debug.Log($"[FoodContainer] {item.ItemName} を使い切った。", this);
                interactor.GetComponent<PlayerInventory>()?.ConsumeSelected();
            }
        }

        private void PlayPourEffect(PlayerInteraction interactor)
        {
            var pourEffect = interactor.GetHeldItemComponent<FoodPourEffect>();
            if (pourEffect != null)
            {
                pourEffect.NotifyPouring(_fillPoint.position);
                return;
            }

            // 毎フレーム呼ばれる場所なので、報告は一度だけにする
            if (_warnedNoPourEffect) return;
            _warnedNoPourEffect = true;
            Debug.LogWarning("[FoodContainer] 餌袋のプレハブに FoodPourEffect が無いため、" +
                             "流し込みの粒が出ない（盛り付け自体は成立している）。", this);
        }

        /// <summary>
        /// 世話対象が餌を食べた際に呼び出し、容器を空にします。
        /// </summary>
        public void ConsumeFood()
        {
            CurrentFood = null;
            CurrentAmount = 0f;
            _pileVisual.PlayConsumed();
        }

        public string GetInteractPrompt() => GetInteractPrompt(null);

        /// <summary>入れようとしている餌の名前と、今の量を出す。満杯のときは入れられないので案内自体が出ない。</summary>
        public string GetInteractPrompt(ItemData selectedItem)
        {
            if (CurrentFood == null)
            {
                string foodName = selectedItem is FoodData food ? food.ItemName : "餌";
                return $"{foodName}を入れる（長押しで量を調整）";
            }
            if (IsFull) return $"（{CurrentFood.ItemName}: 満杯）";
            return $"{CurrentFood.ItemName}を足す（{Mathf.RoundToInt(CurrentAmount)}/{Mathf.RoundToInt(_maxAmount)}・長押し）";
        }
    }
}
