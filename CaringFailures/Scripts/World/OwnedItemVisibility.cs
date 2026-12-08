using UnityEngine;
using UnityEngine.Assertions;

namespace CaringFailures
{
    /// <summary>
    /// 所持しているアイテムだけを表示するためのコンポーネント。
    ///
    /// 世話シーンには購入対象のアイテムをあらかじめ全て配置しておき、
    /// 持っていない物をこのコンポーネントが非表示にする。
    /// 同じアイテムを複数持っていれば、置いてある数の分だけ表示される。
    ///
    /// 壊れる道具（ボール・ラジカセ・空気清浄機など）は、壊れた時点で所持数を減らす。
    /// 減らさないと壊しても翌日また並んでしまい、耐久度の意味が無くなる。
    ///
    /// 耐久度・餌袋の残量は、減るたびに OwnedItemRegistry へ預け、シーンを読み込んだら預けた分だけ減らした状態から始める。
    /// 実物はシーンごとに作り直されるため、こうしないと毎日新品に戻ってしまう。
    /// </summary>
    [DisallowMultipleComponent]
    public class OwnedItemVisibility : MonoBehaviour
    {
        [Tooltip("このオブジェクトが表す購入対象アイテム")]
        [SerializeField] private ItemData _item;

        [Tooltip("所持数に関係なく常に表示し、壊れても所持数を減らさない。" +
                 "モップ・スポンジ・ゴミ袋のような無くならない支給品だけに使うこと。" +
                 "家畜用飼料やボールのように使い切り・壊れる支給品は、これを使わず " +
                 "OwnedItemRegistry の「初期支給品」に登録する")]
        [SerializeField] private bool _alwaysAvailable = false;

        private BreakableObject _breakable;
        private FoodBagContents _bag;

        private void Awake()
        {
            Assert.IsTrue(_alwaysAvailable || _item != null,
                $"[所持品] {name} に対応する ItemData が未設定のため、表示可否を判定できない。");
        }

        private void Start()
        {
            if (_alwaysAvailable) return;

            if (OwnedItemRegistry.Instance == null)
            {
                Debug.LogError("[所持品] OwnedItemRegistry が存在しないため、所持判定ができない。" +
                               "最初に読み込まれるシーンに OwnedItemRegistry を配置すること。", this);
                return;
            }

            if (!OwnedItemRegistry.Instance.TryClaim(_item))
            {
                gameObject.SetActive(false);
                return;
            }

            // 壊れたら買い直しになるので、壊れた通知を受けて所持数を減らす
            _breakable = GetComponent<BreakableObject>();
            if (_breakable != null)
            {
                _breakable.OnBroken += HandleBroken;
                _breakable.HealthChanged += StoreWear;
            }

            _bag = GetComponent<FoodBagContents>();
            if (_bag != null) _bag.RemainingChanged += StoreWear;

            RestoreWear();
        }

        private void OnDestroy()
        {
            if (_breakable != null)
            {
                _breakable.OnBroken -= HandleBroken;
                _breakable.HealthChanged -= StoreWear;
            }
            if (_bag != null) _bag.RemainingChanged -= StoreWear;
        }

        /// <summary>前日までに減った耐久度・残量を、この実物へ戻す。</summary>
        private void RestoreWear()
        {
            float ratio = OwnedItemRegistry.Instance.GetWearRatio(_item);
            if (ratio >= 1f) return;

            if (_breakable != null) _breakable.SetHealthRatio(ratio);
            if (_bag != null) _bag.SetRemainingRatio(ratio);
        }

        /// <summary>減った耐久度・残量を翌日へ引き継ぐために預ける。</summary>
        private void StoreWear()
        {
            var registry = OwnedItemRegistry.Instance;
            if (registry == null) return;

            if (_breakable != null) registry.SetWearRatio(_item, _breakable.HealthRatio);
            else if (_bag != null) registry.SetWearRatio(_item, _bag.RemainingRatio);
        }

        private void HandleBroken()
        {
            Debug.Log($"[所持品] {name} が壊れたため、{_item.ItemName} の所持数を減らす。", this);
            OwnedItemRegistry.Instance?.Consume(_item);
        }
    }
}
