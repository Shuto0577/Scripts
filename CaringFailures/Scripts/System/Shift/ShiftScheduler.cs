using System;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

namespace CaringFailures
{
    /// <summary>
    /// その日に提示するシフト候補（カレンダーの空き枠）と、プレイヤーが申請したシフトを保持する。
    /// 申請内容は世話シーンで ShiftApplier が読むため、シーンをまたいで存在する。
    ///
    /// カレンダーの枠は大半が「募集なし」で、仕様書どおり必ず3つだけが空きになる。
    /// どの枠が空くかは日ごとに引き直す（毎日同じ場所が空くと選ぶ意味が薄れるため）。
    /// </summary>
    public class ShiftScheduler : MonoBehaviour
    {
        public static ShiftScheduler Instance { get; private set; }

        /// <summary>空いているシフトの数。仕様書「選択肢を3つほど提示」に対応する。</summary>
        public const int OpenSlotCount = 3;

        /// <summary>
        /// カレンダーに並べる枠の数（横7列×縦5段）。このうち3つだけが空きになる。
        /// 画面のカレンダー（PC画面）と形を揃えるため、インスペクタでは変えられない固定値にしている。
        /// </summary>
        public const int CalendarSlotCount = 35;

        /// <summary>枠番号 → その枠のシフト内容。空いていない枠は含まれない。</summary>
        private readonly Dictionary<int, ShiftOffer> _openSlots = new Dictionary<int, ShiftOffer>();

        /// <summary>申請済みのシフト。まだ申請していなければ null。</summary>
        public ShiftOffer SelectedOffer { get; private set; }

        public bool HasSelectedShift => SelectedOffer != null;

        /// <summary>申請済みの枠番号。未申請なら -1。</summary>
        public int SelectedSlotIndex { get; private set; } = -1;

        /// <summary>セーブ用。空き枠の一覧（枠番号 → シフト内容）。</summary>
        public IReadOnlyDictionary<int, ShiftOffer> OpenSlots => _openSlots;

        /// <summary>シフトが申請されたとき。ベッドの解禁やUIの更新に使う。</summary>
        public event Action<ShiftOffer> OnShiftSelected;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }

        private void Start()
        {
            // 1日の世話が終わった時点で次のシフト候補を引き直す。
            // ここで申請済みの内容も消すので、ベッドで世話シーンへ移るまでは選び直せない。
            if (GameStateMachine.Instance != null)
                GameStateMachine.Instance.OnStateChanged += OnGameStateChanged;
        }

        private void OnDestroy()
        {
            if (GameStateMachine.Instance != null)
                GameStateMachine.Instance.OnStateChanged -= OnGameStateChanged;
        }

        private void OnGameStateChanged(GameStateMachine.GameState state)
        {
            if (state == GameStateMachine.GameState.DaySummary) PrepareNewBoard();
        }

        /// <summary>
        /// 候補がまだ引かれていなければ引く。
        /// 世話シーンを通さずショップのシーンから直接動かした場合でもシフトを選べるようにするため、
        /// シフト画面を開くときに呼ぶ。
        /// </summary>
        public void EnsureBoardPrepared()
        {
            if (_openSlots.Count == 0) PrepareNewBoard();
        }

        /// <summary>空き枠とその内容を引き直し、申請済みの内容を破棄する。</summary>
        public void PrepareNewBoard()
        {
            _openSlots.Clear();
            SelectedOffer = null;
            SelectedSlotIndex = -1;

            var offers = ShiftOfferGenerator.Generate(OpenSlotCount);

            var remainingSlots = new List<int>();
            for (int i = 0; i < CalendarSlotCount; i++) remainingSlots.Add(i);

            foreach (var offer in offers)
            {
                if (remainingSlots.Count == 0) break;
                int pick = Random.Range(0, remainingSlots.Count);
                _openSlots[remainingSlots[pick]] = offer;
                remainingSlots.RemoveAt(pick);
            }
        }

        public bool IsSlotOpen(int slotIndex) => _openSlots.ContainsKey(slotIndex);

        /// <summary>枠のシフト内容。空いていない枠なら null。</summary>
        public ShiftOffer GetOffer(int slotIndex)
        {
            _openSlots.TryGetValue(slotIndex, out var offer);
            return offer;
        }

        /// <summary>シフトを申請する。空いていない枠、または申請済みの場合は何もしない。</summary>
        public void Select(int slotIndex)
        {
            if (HasSelectedShift) return;

            var offer = GetOffer(slotIndex);
            if (offer == null) return;

            SelectedOffer = offer;
            SelectedSlotIndex = slotIndex;
            Debug.Log($"[Shift] シフト「{offer.ShiftName}」を申請した。");
            OnShiftSelected?.Invoke(offer);
        }

        /// <summary>「はじめから」で呼ぶ。候補も申請内容も持たない状態に戻す。</summary>
        public void ResetForNewRun()
        {
            _openSlots.Clear();
            SelectedOffer = null;
            SelectedSlotIndex = -1;
        }

        /// <summary>
        /// セーブの内容で候補と申請内容を置き換える。
        /// 申請済みの通知（OnShiftSelected）は出さない。再開は申請の操作ではないため。
        /// </summary>
        public void Restore(IEnumerable<KeyValuePair<int, ShiftOffer>> openSlots, int selectedSlotIndex)
        {
            ResetForNewRun();
            foreach (var pair in openSlots) _openSlots[pair.Key] = pair.Value;

            if (selectedSlotIndex >= 0 && _openSlots.TryGetValue(selectedSlotIndex, out var offer))
            {
                SelectedOffer = offer;
                SelectedSlotIndex = selectedSlotIndex;
            }
        }
    }
}
