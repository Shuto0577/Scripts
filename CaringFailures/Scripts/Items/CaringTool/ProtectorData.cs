using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// プロテクター：インベントリに入れていると装備される。被ダメージを半減する。
    /// 世話道具として直接何かにインタラクトするものではなく、所持しているだけで
    /// 効果を発揮するパッシブ装備。PlayerInventoryがスロットの中身を見て
    /// PlayerStats.EquipmentDamageReductionRateに反映する。
    /// </summary>
    [CreateAssetMenu(menuName = "CaringFailures/Items/CaringTool/Protector", fileName = "NewProtector")]
    public class ProtectorData : CaringToolData
    {
        [Tooltip("被ダメージの軽減率（0.5で半減）")]
        [SerializeField] private float _damageReductionRate = 0.5f;

        public float DamageReductionRate => _damageReductionRate;
    }
}
