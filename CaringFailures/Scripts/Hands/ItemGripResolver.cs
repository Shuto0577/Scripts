using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// アイテムから右手・左手が掴む GripPoint（ItemGripPoints）を解決し、片手持ちか両手持ちかを決める。
    /// </summary>
    public static class ItemGripResolver
    {
        /// <summary>
        /// 右手は必須、左手は両手持ち指定のときだけ使う。
        /// 未設定なら原因が分かるログを出したうえで、右手はアイテム原点・左手は無し（片手持ち）として続行する。
        /// </summary>
        /// <param name="leftHandAvailable">左手のRigが使えるか。使えなければ両手持ち指定でも片手持ちにする</param>
        /// <param name="forceTwoHanded">ItemData を持たない物（資料の紙など）を両手で持つときに true</param>
        /// <param name="logContext">左手のRigが無いときのログの出し先</param>
        /// <param name="leftGrip">左手が掴む先。片手持ちなら null</param>
        public static void Resolve(GameObject instance, ItemData data, bool leftHandAvailable, bool forceTwoHanded,
            Object logContext, out Transform rightGrip, out Transform leftGrip)
        {
            string displayName = data != null ? data.ItemName : instance.name;

            rightGrip = ItemGripPoints.RightHandOf(instance);
            if (rightGrip == null)
            {
                Debug.LogError($"[ItemGripResolver] {instance.name} に ItemGripPoints の Right Hand が無い。" +
                               "プレハブに ItemGripPoints を付け、右手を添える子Transformを Right Hand へ割り当てること。" +
                               "暫定的にアイテム原点を掴む。", instance);
                rightGrip = instance.transform;
            }

            leftGrip = null;
            if (!forceTwoHanded && (data == null || data.GripMode != ItemGripMode.TwoHanded)) return;

            if (!leftHandAvailable)
            {
                Debug.LogError($"[ItemGripResolver] {displayName} は両手持ち指定だが、" +
                               "左手Rigが未設定のため片手持ちとして扱う。", logContext);
                return;
            }

            leftGrip = ItemGripPoints.LeftHandOf(instance);
            if (leftGrip == null)
            {
                Debug.LogError($"[ItemGripResolver] {displayName} は両手持ち（TwoHanded）指定だが、" +
                               "プレハブの ItemGripPoints に Left Hand が無いため片手持ちとして扱う。", instance);
            }
        }
    }
}
