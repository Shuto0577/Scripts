using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// 致死ダメージを受けたとき体力1で耐える復活効果。
    /// 1ステージ中に1度だけ有効。
    /// </summary>
    [CreateAssetMenu(menuName = "CaringFailures/Items/Supplement/Revival", fileName = "Revival")]
    public class RevivalEffect : SupplementEffect
    {
        public override void Apply(PlayerStats stats)
        {
            stats.SetRevival(true);
            Debug.Log("[Supplement] 復活効果をセット（致死ダメージを1度だけ体力1で耐える）");
        }
    }
}
