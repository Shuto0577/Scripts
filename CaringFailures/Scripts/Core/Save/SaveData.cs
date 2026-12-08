using System;
using System.Collections.Generic;

namespace CaringFailures
{
    /// <summary>どの場面で書き出したセーブか。続きから再開するときの行き先になる。</summary>
    public enum SavePointKind
    {
        /// <summary>世話シーンに入った直後（その日の準備前）。</summary>
        CareRoomStart,

        /// <summary>自室シーンに入った直後（買い物前）。</summary>
        MyRoomStart,
    }

    /// <summary>
    /// セーブファイルに書き出す内容。JsonUtility で直列化するため、
    /// Dictionary や ScriptableObject の参照は持たず、文字列ID と List で表す。
    /// </summary>
    [Serializable]
    public class SaveData
    {
        /// <summary>形式を変えたときに古いセーブを見分けるための番号。</summary>
        public const int CurrentVersion = 1;

        public int Version = CurrentVersion;
        public SavePointKind SavePoint;
        public int Day;

        public string SpeciesId;
        public string CareSceneName;
        public List<PersonalityType> Personalities = new List<PersonalityType>();

        public float Money;
        public List<ItemCountRecord> OwnedItems = new List<ItemCountRecord>();
        public List<ItemCountRecord> PurchaseCounts = new List<ItemCountRecord>();

        /// <summary>
        /// 耐久度・残量の残りの割合（新品でない物だけ）。この項目が無い古いセーブは、全部新品として読む。
        /// </summary>
        public List<ItemWearRecord> ItemWears = new List<ItemWearRecord>();
        public List<ItemPriceRecord> Prices = new List<ItemPriceRecord>();

        public ShiftBoardRecord ShiftBoard = new ShiftBoardRecord();
        public PlayerStatsSnapshot Player;
        public List<DayRecord> DayRecords = new List<DayRecord>();

        /// <summary>
        /// ジャンプスケアの出現状況。7日間で1～3回という制限を、再開をまたいでも守るため保存する。
        /// </summary>
        public int JumpscareOccurrences;
        public int JumpscareGuaranteedDay;
    }

    [Serializable]
    public class ItemCountRecord
    {
        public string ItemId;
        public int Count;
    }

    [Serializable]
    public class ItemWearRecord
    {
        public string ItemId;
        /// <summary>残りの割合（0～1）</summary>
        public float Ratio;
    }

    [Serializable]
    public class ItemPriceRecord
    {
        public string ItemId;
        public float Price;
    }

    /// <summary>1日分の勤務結果。クリア時のリザルトに並べる。</summary>
    [Serializable]
    public class DayRecord
    {
        public int Day;
        public float Pay;
        public float Dissatisfaction;
    }

    /// <summary>
    /// 日をまたいで持ち越すプレイヤーの状態。
    /// スタミナの現在値は持ち越さない（シーンに入るたびに満タンから始める）。
    /// </summary>
    [Serializable]
    public class PlayerStatsSnapshot
    {
        /// <summary>この値を記録した日。これより後の日に復元するときは、日またぎの回復を足す。</summary>
        public int CapturedDay;

        public float MaxHealth;
        public float CurrentHealth;
        public float MaxStamina;
        public float PettingTimeMultiplier;
        public float DamageReductionRate;
        public float StaminaDrainMultiplier;
        /// <summary>ダッシュの速さへの倍率（PlayerLocomotion.SprintSpeedMultiplier）。既存のセーブを読めるよう名前は変えない</summary>
        public float MoveSpeedMultiplier;
        public bool HasRevival;
    }

    /// <summary>
    /// シフト候補の掲示板と申請内容。
    /// 自室でセーブし直すたびに候補が引き直されると、再開を繰り返して良い候補を選び放題になるため保存する。
    /// </summary>
    [Serializable]
    public class ShiftBoardRecord
    {
        public List<ShiftSlotRecord> OpenSlots = new List<ShiftSlotRecord>();

        /// <summary>申請済みの枠番号。未申請なら -1。</summary>
        public int SelectedSlotIndex = -1;
    }

    [Serializable]
    public class ShiftSlotRecord
    {
        public int SlotIndex;
        public string ShiftName;
        public TimeOfDay TimeOfDay;
        public StatusType GuaranteedStatus;
        public List<ParameterTendencyRecord> Tendencies = new List<ParameterTendencyRecord>();
    }

    [Serializable]
    public class ParameterTendencyRecord
    {
        public ParameterType Parameter;
        public TendencyLevel Level;
    }
}
