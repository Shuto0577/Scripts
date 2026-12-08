using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.Assertions;
using UnityEngine.UI;

namespace CaringFailures
{
    /// <summary>
    /// 次のシフトを決める画面。カレンダー状に枠を並べ、空いている3つだけを選べるようにする。
    /// 枠を選ぶとシフト内容を表示し、申請ボタンで次のシフトが確定する。
    ///
    /// 空き枠の抽選と申請内容の保持は ShiftScheduler が持つ。ここは表示だけを行う。
    /// </summary>
    public class ShiftScreenUI : MonoBehaviour
    {
        [Header("カレンダー")]
        [SerializeField] private Transform _calendarContent;
        [SerializeField] private ShiftSlotButton _slotPrefab;

        [Header("詳細")]
        [SerializeField] private ShiftDetailPanel _detailPanel;

        [Tooltip("申請済みかどうかなどの案内")]
        [SerializeField] private TMP_Text _statusText;

        private readonly List<ShiftSlotButton> _slots = new List<ShiftSlotButton>();

        /// <summary>詳細を表示している枠。申請済みの枠とは別（申請前の下見のため）。</summary>
        private int _focusedSlotIndex = -1;

        private int _appliedSlotIndex = -1;

        private void Awake()
        {
            Assert.IsNotNull(_slotPrefab, "[シフト] 枠のプレハブが未設定。");
            Assert.IsNotNull(_detailPanel, "[シフト] 詳細パネルが未設定。");
        }

        /// <summary>
        /// 画面を開いたときにキー操作の起点として選ぶもの。申請済みならその枠、まだなら最初の空き枠。
        /// どちらも無ければ null（呼び出し側で別のものを選ぶ）。
        /// </summary>
        public Selectable DefaultSelection
        {
            get
            {
                if (_appliedSlotIndex >= 0 && _appliedSlotIndex < _slots.Count) return _slots[_appliedSlotIndex].Button;
                foreach (var slot in _slots)
                {
                    if (slot.Button.interactable) return slot.Button;
                }
                return null;
            }
        }

        public void SetVisible(bool visible)
        {
            gameObject.SetActive(visible);
            if (!visible) return;

            var scheduler = ShiftScheduler.Instance;
            if (scheduler == null)
            {
                Debug.LogError("[シフト] ShiftScheduler が存在しないためシフトを選べない。" +
                               "ゲーム開始時のシーンに ShiftScheduler を配置すること。", this);
                return;
            }

            scheduler.EnsureBoardPrepared();
            BuildCalendar(scheduler);
            RefreshSlotStates();

            // 申請済みで開き直した場合は、そのシフトの内容をそのまま出す
            if (_appliedSlotIndex >= 0) Focus(_appliedSlotIndex);
            else _detailPanel.Clear();

            UpdateStatusText();
        }

        /// <summary>
        /// 枠を作り直す。日が変わると空き枠の位置も内容も変わるため、開くたびに作り直す。
        /// </summary>
        private void BuildCalendar(ShiftScheduler scheduler)
        {
            foreach (var slot in _slots) Destroy(slot.gameObject);
            _slots.Clear();

            _focusedSlotIndex = -1;
            _appliedSlotIndex = FindAppliedSlot(scheduler);

            for (int i = 0; i < ShiftScheduler.CalendarSlotCount; i++)
            {
                var slot = Instantiate(_slotPrefab, _calendarContent);
                slot.Setup(i, scheduler.IsSlotOpen(i), OnSlotPressed);
                _slots.Add(slot);
            }
        }

        /// <summary>
        /// 申請済みのシフトがどの枠だったかを探す。
        /// ShiftScheduler は申請内容だけを持ち、枠番号までは覚えていないため。
        /// </summary>
        private static int FindAppliedSlot(ShiftScheduler scheduler)
        {
            if (!scheduler.HasSelectedShift) return -1;

            for (int i = 0; i < ShiftScheduler.CalendarSlotCount; i++)
            {
                if (scheduler.GetOffer(i) == scheduler.SelectedOffer) return i;
            }
            return -1;
        }

        /// <summary>
        /// 枠を押したら内容を出し、まだ申請していなければ申請ボタンへ選択を移す。
        /// 枠に選択を残すと、キー操作で申請ボタンまでどう移ればよいか分からないため。
        /// </summary>
        private void OnSlotPressed(int slotIndex)
        {
            Focus(slotIndex);

            var applyButton = _detailPanel.ApplyButton;
            if (applyButton.gameObject.activeInHierarchy && applyButton.interactable)
                UINavigationHelper.Instance?.ForceSelectAsync(applyButton.gameObject, this.GetCancellationTokenOnDestroy()).Forget();
        }

        private void Focus(int slotIndex)
        {
            var scheduler = ShiftScheduler.Instance;
            var offer = scheduler != null ? scheduler.GetOffer(slotIndex) : null;
            if (offer == null) return;

            _focusedSlotIndex = slotIndex;
            RefreshSlotStates();

            bool canApply = !scheduler.HasSelectedShift;
            _detailPanel.Show(offer, canApply, () => Apply(slotIndex));
        }

        private void Apply(int slotIndex)
        {
            var scheduler = ShiftScheduler.Instance;
            if (scheduler == null || scheduler.HasSelectedShift) return;

            scheduler.Select(slotIndex);
            _appliedSlotIndex = slotIndex;

            RefreshSlotStates();
            _detailPanel.Show(scheduler.GetOffer(slotIndex), false, null);
            UpdateStatusText();

            // 決めたことがはっきり分かるよう、押した枠とボタンを弾ませ、画面にも知らせる
            _slots[slotIndex].PlayAppliedFeedback();
            _detailPanel.PlayAppliedFeedback();
            // 申請ボタンは押せなくなるので、選択を申請した枠へ戻してキー操作を続けられるようにする
            UINavigationHelper.Instance?.ForceSelectAsync(_slots[slotIndex].Button.gameObject, this.GetCancellationTokenOnDestroy()).Forget();
            ScreenToast.Show($"「{scheduler.SelectedOffer.ShiftName}」を申請した。ベッドで眠ると勤務が始まる", ScreenToast.Kind.Info);
        }

        private void RefreshSlotStates()
        {
            var scheduler = ShiftScheduler.Instance;
            if (scheduler == null) return;

            for (int i = 0; i < _slots.Count; i++)
            {
                ShiftSlotButton.SlotState state;

                if (i == _appliedSlotIndex) state = ShiftSlotButton.SlotState.Applied;
                else if (!scheduler.IsSlotOpen(i)) state = ShiftSlotButton.SlotState.Closed;
                else if (i == _focusedSlotIndex) state = ShiftSlotButton.SlotState.Selected;
                else state = ShiftSlotButton.SlotState.Open;

                _slots[i].SetState(state);
            }
        }

        private void UpdateStatusText()
        {
            if (_statusText == null) return;

            var scheduler = ShiftScheduler.Instance;
            _statusText.text = scheduler != null && scheduler.HasSelectedShift
                ? $"「{scheduler.SelectedOffer.ShiftName}」を申請済み。ベッドで眠ると次のシフトが始まります。"
                : "空いているシフトを選び、申請してください。申請するまでベッドでは眠れません。";
        }
    }
}
