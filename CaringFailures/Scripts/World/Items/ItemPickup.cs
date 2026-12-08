using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// 床や部屋に置かれたオブジェクトをインベントリに回収する共通処理。
    /// 世話道具・餌・薬・遊び道具・サプリメントのいずれもインベントリに入れられるため、
    /// 置かれている物はアイテム種別によらずこの処理で回収する。
    ///
    /// 実体（GameObject）はここではDestroyしない。PlayerHandsが
    /// 「アイテムのGripPointへ手を伸ばす→掴む→手元へ引き寄せる」という演出を行い、
    /// 演出完了後に実体を保持したままインベントリへ登録する。
    /// これにより耐久度など実体側が持つランタイム状態がリセットされない。
    ///
    /// 手を添える位置はアイテムプレハブの ItemGripPoints が唯一の定義元であり、
    /// 回収処理側からは渡さない。
    /// </summary>
    public static class ItemPickup
    {
        /// <summary>
        /// worldObject を itemData として回収する演出を開始する。
        /// </summary>
        /// <returns>演出を開始できた場合は true</returns>
        public static bool TryPickUp(GameObject worldObject, ItemData itemData, PlayerInteraction interactor)
        {
            if (itemData == null)
            {
                Debug.LogWarning($"[ItemPickup] {worldObject.name} に ItemData が設定されていないため回収できない。", worldObject);
                return false;
            }

            var inventory = interactor != null ? interactor.GetComponent<PlayerInventory>() : null;
            var hand = interactor != null ? interactor.GetComponent<PlayerHands>() : null;
            if (inventory == null || hand == null)
            {
                Debug.LogWarning("[ItemPickup] PlayerInventory / PlayerHands が見つからない。", worldObject);
                return false;
            }

            if (!inventory.HasFreeSlot())
            {
                Debug.Log($"[ItemPickup] インベントリがいっぱいで {itemData.ItemName} を回収できない。");
                return false;
            }

            bool started = hand.BeginPickUp(worldObject, itemData, inventory);
            if (started)
                Debug.Log($"[ItemPickup] {itemData.ItemName} を拾う動作を開始した。");
            return started;
        }
    }
}
