using System.Collections.Generic;
using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// 1回のプレイ（タイトルから始めてクリアかゲームオーバーまで）の中で、シーンをまたいで持ち越す情報を保持する。
    /// シーンごとに作り直されるもの（世話対象・プレイヤー）の状態を、次のシーンへ受け渡す役を担う。
    ///
    /// ファイルへの書き出しは SaveCoordinator が行う。ここはメモリ上の保持だけを担当する。
    /// </summary>
    public class RunProgress : MonoBehaviour
    {
        public static RunProgress Instance { get; private set; }

        /// <summary>タイトルから始めたプレイの途中かどうか。検証用に世話シーンを直接再生した場合は false。</summary>
        public bool HasActiveRun { get; private set; }

        /// <summary>世話する化け物の識別子（SpeciesData のアセット名）。</summary>
        public string SpeciesId { get; private set; }

        /// <summary>世話する化け物の世話シーン名。</summary>
        public string CareSceneName { get; private set; }

        /// <summary>抽選済みの性格。まだ抽選していなければ null。</summary>
        public IReadOnlyList<PersonalityType> Personalities => _personalities;

        /// <summary>直前のシーンでのプレイヤーの状態。まだ記録が無ければ null。</summary>
        public PlayerStatsSnapshot PlayerSnapshot { get; private set; }

        public IReadOnlyList<DayRecord> DayRecords => _dayRecords;

        /// <summary>このプレイでジャンプスケアが起きた回数。</summary>
        public int JumpscareOccurrences { get; private set; }

        /// <summary>ジャンプスケアの出現を保証する日。まだ決めていなければ 0。</summary>
        public int JumpscareGuaranteedDay { get; private set; }

        private List<PersonalityType> _personalities;
        private readonly List<DayRecord> _dayRecords = new List<DayRecord>();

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

        /// <summary>「はじめから」で選んだ化け物でプレイを始める。</summary>
        public void BeginNewRun(CaringTargetSpeciesData species)
        {
            Clear();
            HasActiveRun = true;
            SpeciesId = species.name;
            CareSceneName = species.CareRoomSceneName;
        }

        /// <summary>「続きから」でセーブの内容を読み込む。</summary>
        public void RestoreFrom(SaveData data)
        {
            Clear();
            HasActiveRun = true;
            SpeciesId = data.SpeciesId;
            CareSceneName = data.CareSceneName;
            _personalities = data.Personalities != null && data.Personalities.Count > 0
                ? new List<PersonalityType>(data.Personalities)
                : null;
            // JsonUtility は null のクラスを「全部 0 の値」として書き出すため、最大体力 0 のものは記録が無かったとみなす。
            // そのまま使うと、体力 0・移動速度 0 のプレイヤーになってしまう
            PlayerSnapshot = data.Player != null && data.Player.MaxHealth > 0f ? data.Player : null;
            if (data.DayRecords != null) _dayRecords.AddRange(data.DayRecords);
            JumpscareOccurrences = data.JumpscareOccurrences;
            JumpscareGuaranteedDay = data.JumpscareGuaranteedDay;
        }

        /// <summary>プレイの終了（クリア・ゲームオーバー・タイトルへ戻る）で呼ぶ。</summary>
        public void Clear()
        {
            HasActiveRun = false;
            SpeciesId = null;
            CareSceneName = null;
            _personalities = null;
            PlayerSnapshot = null;
            _dayRecords.Clear();
            JumpscareOccurrences = 0;
            JumpscareGuaranteedDay = 0;
        }

        public void StoreJumpscareState(int occurrences, int guaranteedDay)
        {
            JumpscareOccurrences = occurrences;
            JumpscareGuaranteedDay = guaranteedDay;
        }

        public void StorePersonalities(IEnumerable<PersonalityType> personalities)
            => _personalities = new List<PersonalityType>(personalities);

        public void StorePlayerSnapshot(PlayerStatsSnapshot snapshot) => PlayerSnapshot = snapshot;

        /// <summary>1日の勤務結果を記録する。同じ日を記録し直した場合は上書きする。</summary>
        public void RecordDay(DayRecord record)
        {
            _dayRecords.RemoveAll(r => r.Day == record.Day);
            _dayRecords.Add(record);
        }
    }
}
