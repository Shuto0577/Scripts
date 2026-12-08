using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// 手のアイテムを使い続けている間、そのアイテムに付いた ItemUsingParticles へ知らせる。プレイヤーのルート（PlayerInteraction と同じ物）に付ける。
    /// エフェクト自体はアイテムのプレハブが持つので、アイテムを増やしてもここは変えなくてよい（ItemUseSounds と同じ考え方）。
    /// エフェクトを付けていないアイテムでは何もしない。
    /// </summary>
    [RequireComponent(typeof(PlayerInteraction))]
    [RequireComponent(typeof(PlayerHands))]
    public class ItemUseEffects : MonoBehaviour
    {
        private PlayerInteraction _interaction;
        private PlayerHands _hand;

        /// <summary>直前に調べた手のアイテム。持ち替えたときだけ探し直し、毎フレーム子を探さないため</summary>
        private GameObject _cachedInstance;
        private ItemUsingParticles[] _cachedParticles = new ItemUsingParticles[0];

        private void Awake()
        {
            _interaction = GetComponent<PlayerInteraction>();
            _hand = GetComponent<PlayerHands>();
        }

        private void OnEnable() => _interaction.ItemUsing += OnItemUsing;

        private void OnDisable() => _interaction.ItemUsing -= OnItemUsing;

        private void OnItemUsing(ItemData item, Vector3 position)
        {
            GameObject instance = _hand.HeldInstance;
            if (instance != _cachedInstance)
            {
                _cachedInstance = instance;
                _cachedParticles = instance != null
                    ? instance.GetComponentsInChildren<ItemUsingParticles>(true)
                    : new ItemUsingParticles[0];
            }

            foreach (var particles in _cachedParticles) particles.NotifyUsing();
        }
    }
}
