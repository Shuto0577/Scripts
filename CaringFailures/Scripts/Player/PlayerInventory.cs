using System;
using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// プレイヤーのインベントリ（3スロット）。
    /// 世話道具・餌・薬・遊び道具・サプリメントのいずれも入れられる。
    /// 薬とサプリメントは使い切りで、使用した時点で ConsumeSelected によりスロットごと空になる。
    /// 枠が3つしかないことによる持ち替えの手間は、意図したレベルデザインである。
    ///
    /// 各スロットは ItemData（種類データ）に加えて、実体（GameObject）も保持する。
    /// 実体はワールドから拾った物、または（初期支給品のように）拾わずに追加された場合は
    /// ここで自動生成して非活性状態で保持する。いずれの場合もDestroyされないため、
    /// 耐久度など実体側のランタイム状態は保持され続ける
    /// （拾う/捨てるの実際の演出・実体の親替えは PlayerHands が担当する）。
    /// </summary>
    [RequireComponent(typeof(PlayerInputReceiver))]
    public class PlayerInventory : MonoBehaviour
    {
        public const int SlotCount = 3;

        private ItemData[] _slots = new ItemData[SlotCount];
        private GameObject[] _slotInstances = new GameObject[SlotCount];
        private int _selectedIndex = 0;

        public event Action<int> OnSlotChanged;
        public event Action<int, ItemData> OnSlotItemChanged;
        public event Action<ItemData> OnItemDropped;

        public int SelectedIndex => _selectedIndex;
        public ItemData SelectedItem => _slots[_selectedIndex];

        [Header("ドロップ設定")]
        [Tooltip("PlayerHands が無い場合のフォールバックとして、床に置く際に" +
                 "プレイヤー前方どれだけ離れた位置に生成するか")]
        [SerializeField] private float _dropDistance = 1.2f;

        private PlayerInputReceiver _input;
        private PlayerHands _hand;
        private bool _prevPreviousInput;
        private bool _prevNextInput;
        private bool _prevDropInput;
        private int _slotSwitchCount;

        private PlayerStats _stats;

        private void Awake()
        {
            _input = GetComponent<PlayerInputReceiver>();
            _stats = GetComponent<PlayerStats>();
            _hand = GetComponent<PlayerHands>();
        }

        private void Update()
        {
            HandleSlotSwitch();
            HandleDrop();
        }

        private void HandleSlotSwitch()
        {
            bool previousPressed = _input.slotPrevious;
            bool nextPressed = _input.slotNext;

            // 押した瞬間（立ち上がり）を判定してから、先に前回状態を確定させる。
            // SelectSlot 内のイベント通知先（UI等）で例外が発生しても、
            // エッジ検出の状態がズレて以降の入力を受け付けなくなることを防ぐ。
            bool previousEdge = previousPressed && !_prevPreviousInput;
            bool nextEdge = nextPressed && !_prevNextInput;
            _prevPreviousInput = previousPressed;
            _prevNextInput = nextPressed;

            // 拾う/捨てる演出中はスロット切替を受け付けない
            if (_hand != null && _hand.IsBusy) return;

            if (previousEdge) SelectSlot(_selectedIndex - 1);
            if (nextEdge) SelectSlot(_selectedIndex + 1);
        }

        /// <summary>
        /// スロットを選択する。範囲外の値は 0..SlotCount-1（3スロット）に巡回させる。
        /// 例：-1 → 2、3 → 0
        /// </summary>
        public void SelectSlot(int index)
        {
            _selectedIndex = ((index % SlotCount) + SlotCount) % SlotCount;
            _slotSwitchCount++;

            // ログは毎回一意な内容にする（Console の Collapse で新しい行が
            // 増えなくなり「ログが出ていない」ように見えるのを防ぐため）。
            Debug.Log($"[Inventory] 切替#{_slotSwitchCount} スロット {_selectedIndex}/{SlotCount - 1} " +
                      $"= {(SelectedItem != null ? SelectedItem.ItemName : "空")} (frame {Time.frameCount})");

            OnSlotChanged?.Invoke(_selectedIndex);
        }

        private void HandleDrop()
        {
            bool pressed = _input.drop;
            bool edge = pressed && !_prevDropInput;
            _prevDropInput = pressed;

            // 拾う/捨てる演出中は新たなドロップ入力を受け付けない
            if (edge && (_hand == null || !_hand.IsBusy))
                DropSelected();
        }

        private void DropSelected()
        {
            var item = _slots[_selectedIndex];
            if (item == null) return;

            int index = _selectedIndex;
            var instance = _slotInstances[index];

            if (instance == null)
            {
                Debug.LogWarning($"[Inventory] {item.ItemName} は実体を保持していないため、そのまま手放す（何も設置されない）。", this);
                FinalizeDrop(index, item);
                return;
            }

            if (_hand == null)
            {
                // PlayerHands が無い場合の簡易フォールバック
                instance.transform.SetParent(null, true);
                instance.transform.position = transform.position + transform.forward * _dropDistance;
                instance.transform.rotation = Quaternion.identity;
                instance.SetActive(true);
                ItemPhysicsSetup.RestoreAfterCarry(instance); // 格納時に止めた物理を戻す
                FinalizeDrop(index, item);
                return;
            }

            bool started = _hand.BeginDrop(instance, item, () => FinalizeDrop(index, item));
            if (!started)
                Debug.LogWarning("[Inventory] Drop演出を開始できなかった（演出中の可能性）。", this);
        }

        private void FinalizeDrop(int index, ItemData item)
        {
            _slots[index] = null;
            _slotInstances[index] = null;
            OnSlotItemChanged?.Invoke(index, null);
            OnItemDropped?.Invoke(item);
            RefreshEquipmentEffects();
            Debug.Log($"[Inventory] {item.ItemName} を床に置いた。");
        }

        public bool HasFreeSlot()
        {
            for (int i = 0; i < SlotCount; i++)
                if (_slots[i] == null) return true;
            return false;
        }

        /// <summary>
        /// 指定スロットが保持している実体（GameObject）を取得する。無ければnull。
        /// </summary>
        public GameObject GetSlotInstance(int slotIndex)
        {
            if (slotIndex < 0 || slotIndex >= SlotCount) return null;
            return _slotInstances[slotIndex];
        }

        /// <summary>
        /// 拾ったアイテムを空きスロットへ追加し、そのスロットを選択状態にする
        /// （拾った直後にそのまま手に持ちたいという想定のため）。
        /// アイテムはワールドから拾う以外に手に入らないため、実体は必ず呼び出し側が渡す。
        /// </summary>
        public bool TryAddItemAndSelect(ItemData item, GameObject worldInstance)
        {
            if (item == null) return false;

            for (int i = 0; i < SlotCount; i++)
            {
                if (_slots[i] != null) continue;

                _slots[i] = item;
                _slotInstances[i] = worldInstance;
                OnSlotItemChanged?.Invoke(i, item);
                Debug.Log($"[Inventory] スロット{i} に {item.ItemName} を追加。");
                RefreshEquipmentEffects();

                SelectSlot(i);
                return true;
            }

            if (worldInstance != null) Destroy(worldInstance); // 空きがなかった場合、余分な実体は破棄
            return false;
        }

        public void ConsumeSelected()
        {
            if (_slots[_selectedIndex] == null) return;

            // 使い切った分は所持数から減らす。減らさないと翌日の世話部屋にまた並んでしまう
            // （餌袋・薬・サプリメントは買い直しが前提のため）
            OwnedItemRegistry.Instance?.Consume(_slots[_selectedIndex]);

            if (_slotInstances[_selectedIndex] != null)
                Destroy(_slotInstances[_selectedIndex]); // 消費されたアイテムなので実体も破棄する

            _slots[_selectedIndex] = null;
            _slotInstances[_selectedIndex] = null;
            OnSlotItemChanged?.Invoke(_selectedIndex, null);
            RefreshEquipmentEffects();
        }

        public ItemData GetItem(int slotIndex)
        {
            if (slotIndex < 0 || slotIndex >= SlotCount) return null;
            return _slots[slotIndex];
        }

        /// <summary>
        /// プロテクター等、インベントリに入っているだけで効果を発揮するパッシブ装備の効果を再計算する。
        /// スロットの中身が変わるたび（追加・消費・ドロップ）に呼び出す。
        /// </summary>
        private void RefreshEquipmentEffects()
        {
            if (_stats == null) return;

            float reduction = 0f;
            foreach (var slot in _slots)
            {
                if (slot is ProtectorData protector)
                    reduction += protector.DamageReductionRate;
            }
            _stats.EquipmentDamageReductionRate = reduction;
        }
    }
}
