using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// プレイの開始・再開・セーブポイントでの書き出し・終了時の削除をまとめる。
    /// 各システム（日数・所持金・所持品・シフト・プレイヤー・性格）から状態を集めて SaveData にし、
    /// 読み込み時はその逆を行う。ファイル操作そのものは SaveStorage に任せる。
    ///
    /// アイテムは ScriptableObject のアセット名で保存する。
    /// 名前から引き直す対象は、ショップの商品と初期支給品（手に入る可能性があるものはこれで全部）。
    /// </summary>
    public static class SaveCoordinator
    {
        /// <summary>この化け物のセーブがあるか。セーブは化け物ごとに1つ。</summary>
        public static bool HasSave(CaringTargetSpeciesData species) => species != null && SaveStorage.Exists(species.name);

        /// <summary>「はじめから」。この化け物のセーブと前のプレイの状態を全て捨て、1日目から始める準備をする。</summary>
        public static void StartNewRun(CaringTargetSpeciesData species)
        {
            SaveStorage.Delete(species.name);

            RunProgress.Instance.BeginNewRun(species);
            // 1日目の通知（OnDayAdvanced）を受けて、ジャンプスケアの出現状況なども新しい周回として初期化される
            DayCycle.Instance.ResetDays();
            Shop.Instance.ResetForNewRun();
            OwnedItemRegistry.Instance.ResetForNewRun();
            ShiftScheduler.Instance.ResetForNewRun();

            Debug.Log($"[Save] 「{species.DisplayName}」で新しくプレイを始める。");
        }

        /// <summary>「続きから」。この化け物のセーブを各システムへ読み込み、再開する場面を返す。</summary>
        public static bool TryRestore(CaringTargetSpeciesData species, out SavePointKind savePoint)
        {
            savePoint = default;
            if (species == null || !SaveStorage.TryRead(species.name, out var data)) return false;

            var lookup = BuildItemLookup();

            RunProgress.Instance.RestoreFrom(data);
            DayCycle.Instance.RestoreDay(data.Day);
            Shop.Instance.Restore(data.Money, ToItemPairs(data.PurchaseCounts, lookup),
                data.Prices.Select(p => lookup.TryGetValue(p.ItemId, out var item)
                        ? new KeyValuePair<ItemData, float>(item, p.Price)
                        : WarnMissing<float>(p.ItemId))
                    .Where(p => p.Key != null));
            OwnedItemRegistry.Instance.Restore(ToItemPairs(data.OwnedItems, lookup),
                (data.ItemWears ?? new List<ItemWearRecord>())
                    .Select(w => lookup.TryGetValue(w.ItemId, out var item)
                        ? new KeyValuePair<ItemData, float>(item, w.Ratio)
                        : WarnMissing<float>(w.ItemId))
                    .Where(p => p.Key != null));
            ShiftScheduler.Instance.Restore(
                data.ShiftBoard.OpenSlots.Select(s => new KeyValuePair<int, ShiftOffer>(s.SlotIndex, ToOffer(s))),
                data.ShiftBoard.SelectedSlotIndex);

            // 世話シーンを一度でも開いていれば残っている。まだ無ければ、世話シーンで生成されたときに RunProgress から読む
            if (JumpscareScheduler.Instance != null) JumpscareScheduler.Instance.SyncFromRunProgress();

            savePoint = data.SavePoint;
            Debug.Log($"[Save] {data.Day}日目（{data.SavePoint}）から再開する。");
            return true;
        }

        /// <summary>セーブポイントで呼ぶ。タイトルから始めたプレイでなければ何もしない。</summary>
        public static void Save(SavePointKind savePoint)
        {
            var progress = RunProgress.Instance;
            if (progress == null || !progress.HasActiveRun)
            {
                Debug.Log("[Save] タイトルから始めたプレイではないため、セーブしない。");
                return;
            }

            var shop = Shop.Instance;
            var scheduler = ShiftScheduler.Instance;

            var data = new SaveData
            {
                SavePoint = savePoint,
                Day = DayCycle.Instance.CurrentDay,
                SpeciesId = progress.SpeciesId,
                CareSceneName = progress.CareSceneName,
                Personalities = progress.Personalities != null
                    ? new List<PersonalityType>(progress.Personalities)
                    : new List<PersonalityType>(),
                Money = shop.CurrentMoney,
                OwnedItems = ToCountRecords(OwnedItemRegistry.Instance.OwnedCounts),
                ItemWears = OwnedItemRegistry.Instance.WearRatios
                    .Where(p => p.Key != null)
                    .Select(p => new ItemWearRecord { ItemId = p.Key.name, Ratio = p.Value })
                    .ToList(),
                PurchaseCounts = ToCountRecords(shop.PurchaseCounts),
                Prices = shop.FixedPrices
                    .Select(p => new ItemPriceRecord { ItemId = p.Key.name, Price = p.Value })
                    .ToList(),
                ShiftBoard = new ShiftBoardRecord
                {
                    OpenSlots = scheduler.OpenSlots.Select(p => ToSlotRecord(p.Key, p.Value)).ToList(),
                    SelectedSlotIndex = scheduler.SelectedSlotIndex,
                },
                Player = progress.PlayerSnapshot,
                DayRecords = new List<DayRecord>(progress.DayRecords),
                JumpscareOccurrences = progress.JumpscareOccurrences,
                JumpscareGuaranteedDay = progress.JumpscareGuaranteedDay,
            };

            SaveStorage.Write(data);
            Debug.Log($"[Save] {data.Day}日目（{savePoint}）でセーブした。");
        }

        /// <summary>
        /// クリア・ゲームオーバーが確定した瞬間に呼ぶ。
        /// 演出中に強制終了して、その日の開始からやり直せてしまうのを防ぐため、演出より先に消す。
        /// </summary>
        public static void DeleteSave()
        {
            var progress = RunProgress.Instance;
            if (progress == null || !progress.HasActiveRun) return;

            SaveStorage.Delete(progress.SpeciesId);
            Debug.Log($"[Save] プレイが終わったため「{progress.SpeciesId}」のセーブを削除した。");
        }

        private static Dictionary<string, ItemData> BuildItemLookup()
        {
            var lookup = new Dictionary<string, ItemData>();

            void Register(ItemData item)
            {
                if (item == null) return;
                if (lookup.TryGetValue(item.name, out var existing) && existing != item)
                {
                    Debug.LogError($"[Save] アイテム名「{item.name}」が重複しているため、セーブから正しく復元できない。" +
                                   "アセット名を変えて区別すること。", item);
                    return;
                }
                lookup[item.name] = item;
            }

            var catalog = Shop.Instance.Catalog;
            if (catalog != null)
            {
                foreach (var genre in catalog.Genres)
                {
                    foreach (var item in genre.Items) Register(item);
                }
            }
            foreach (var item in OwnedItemRegistry.Instance.InitialStockItems) Register(item);

            return lookup;
        }

        private static IEnumerable<KeyValuePair<ItemData, int>> ToItemPairs(
            List<ItemCountRecord> records, Dictionary<string, ItemData> lookup)
            => records
                .Select(r => lookup.TryGetValue(r.ItemId, out var item)
                    ? new KeyValuePair<ItemData, int>(item, r.Count)
                    : WarnMissing<int>(r.ItemId))
                .Where(p => p.Key != null);

        private static KeyValuePair<ItemData, T> WarnMissing<T>(string itemId)
        {
            Debug.LogWarning($"[Save] アイテム「{itemId}」がショップの商品にも初期支給品にも無いため、読み込みを飛ばした。");
            return new KeyValuePair<ItemData, T>(null, default);
        }

        private static List<ItemCountRecord> ToCountRecords(IReadOnlyDictionary<ItemData, int> counts)
            => counts
                .Where(p => p.Key != null && p.Value > 0)
                .Select(p => new ItemCountRecord { ItemId = p.Key.name, Count = p.Value })
                .ToList();

        private static ShiftSlotRecord ToSlotRecord(int slotIndex, ShiftOffer offer) => new ShiftSlotRecord
        {
            SlotIndex = slotIndex,
            ShiftName = offer.ShiftName,
            TimeOfDay = offer.ShiftTimeOfDay,
            GuaranteedStatus = offer.GuaranteedStatus,
            Tendencies = offer.Tendencies
                .Select(t => new ParameterTendencyRecord { Parameter = t.Parameter, Level = t.Level })
                .ToList(),
        };

        private static ShiftOffer ToOffer(ShiftSlotRecord record) => new ShiftOffer(
            record.ShiftName, record.TimeOfDay, record.GuaranteedStatus,
            record.Tendencies.Select(t => new ParameterTendency(t.Parameter, t.Level)).ToList());
    }
}
