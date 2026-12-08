using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// 床に置かれた手持ちアイテム（モップ・スポンジ・ゴミ袋・餌等）を回収できるようにする
    /// コンポーネント。回収ボタンを押すと拾う演出（PlayerHands）が始まり、
    /// 完了後にインベントリへ追加される。実体はDestroyされない。
    ///
    /// 金のモップ・アロマモップ・銀のスポンジ・手袋スポンジ等の特殊効果付き道具も、
    /// これをそのまま使ってよい（_itemData に該当アセットを割り当てるだけ）。
    /// 特殊効果は CaringToolData.OnCleaned() / OnUsedOnTarget() のオーバーライドとして
    /// 各データクラス側に実装されており、使用時に TrashObject.CleanUp() や
    /// StillHumanInteractable.ApplyCaringTool() から多態的に呼ばれる。
    /// つまり回収処理はアイテム種別に依存しないため、道具ごとに専用クラスは不要。
    ///
    /// 部屋に置いて効果を発揮する物（空気清浄機・ノレンバ・ラジカセ・テレビ・サンドバッグ等）は
    /// 効果や耐久度の処理があるため、BaseCaringToolBehaviour / BaseToyBehaviour を継承した
    /// 専用クラス側で IPickupable を実装している。
    /// </summary>
    public class WorldItemPickup : MonoBehaviour, IPickupable
    {
        [Tooltip("回収した際にインベントリへ入るアイテムデータ")]
        [SerializeField] private ItemData _itemData;

        public ItemData ItemData => _itemData;

        public bool TryPickUp(PlayerInteraction interactor)
            => ItemPickup.TryPickUp(gameObject, _itemData, interactor);

        public string GetPickUpPrompt()
            => _itemData != null ? $"{_itemData.ItemName}を回収する" : "回収する";
    }
}
