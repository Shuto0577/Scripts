using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 焦り度のしきい値・重みを実プレイから調整するため、各指標の値を一定間隔でCSVに記録する開発用コンポーネント。
    /// 記録・録画・振り返りは「焦り度検証用ビルド」（PanicVerificationBuild が PANIC_VERIFICATION_BUILD を付けて書き出す）
    /// でだけ動かす。エディターは遊ぶ環境（重さ・画面）が実際と違いすぎて検証にならず、ログも溜まるので、決して記録しない。
    /// 他のビルド（ボス体験用・製品版）でも記録しない。
    ///
    /// 保存先は <see cref="PanicLogLocation"/> が決める（ビルドでは実行ファイルと同じフォルダの PlayLogs）。
    /// 1回の起動ごとに CSV と情報ファイル（<see cref="PanicSessionInfo"/>）を1組。Excel で文字化けしないよう BOM 付き UTF-8 で書く。
    /// 記録中であることは画面に出さない（何を測っているかを遊ぶ人に伝えないため。表示しても遊ぶ人の役に立たない）。
    ///
    /// 行の種類（row_type 列）:
    ///   sample … 一定間隔の記録
    ///   signal … 指標が焦りの兆候を検知した瞬間（detail 列に指標名）
    ///   level  … 焦りの段階が切り替わった瞬間（detail 列に新しい段階）
    ///   pressure … ボスの追い込みが始まった・終わった瞬間（detail 列に「開始:系統」または「終了:次の状態」）
    /// ボス（TutorialBossController）がいれば、焦りへのボスの反応（追い込みの状態・次の攻撃までの時間など）も列に記録する。
    /// 最後の2列は、1フレームの時間（frame_ms）と録画のコマ数（recording_fps）。録画でゲームが重くなっていないかを後から確かめる。
    ///
    /// あわせて、戦闘中の録画（<see cref="PanicFrameRecorder"/>）、振り返る場面の候補（<see cref="PanicMomentRecorder"/>）、
    /// 1戦ごとの振り返り（<see cref="PanicFightReview"/>）を付けて動かす。
    /// </summary>
    public class PanicSessionLogger : MonoBehaviour
    {
        // 書き出しをまとめる間隔（秒）。毎行書くとディスクアクセスが増え、溜めすぎると強制終了時に失われるため
        private const float FlushInterval = 1f;

        private static readonly PanicCategory[] Categories = (PanicCategory[])
            Enum.GetValues(typeof(PanicCategory));

        [Tooltip("記録する PanicDetector。未設定ならシーンから探す")]
        [SerializeField]
        private PanicDetector _panicDetector;

        [Tooltip("焦りに応じて追い込むボス。未設定ならシーンから探す（いなければボスの列は空欄）")]
        [SerializeField]
        private TutorialBossController _boss;

        [Tooltip("1秒あたりの sample 行の記録回数")]
        [SerializeField]
        [Min(1f)]
        private float _samplesPerSecond = 10f;

        [Tooltip(
            "交戦中だけ sample 行を記録するか。false なら探索中も記録する（signal 行などは常に記録）"
        )]
        [SerializeField]
        private bool _recordOnlyInCombat = false;

        [Tooltip(
            "1戦ごとに（倒れた時・ボスを倒した時・やり直す時・終了する時）、場面の前後の録画を見せて\n"
                + "「焦っていたか」と「一番焦った場面」を答えてもらうか"
        )]
        [SerializeField]
        private bool _reviewAfterFight = true;

        [Tooltip(
            "1戦の振り返りで見せる場面の数。検知の場面と基準の場面を半々にする（答える人の負担を抑えるため少なめに）"
        )]
        [SerializeField]
        [Min(1)]
        private int _reviewMomentsPerFight = 6;

        [Tooltip("戦闘中の画面の録画（振り返りで場面の前後を見せる・後から見返す）")]
        [SerializeField]
        private PanicRecordingSettings _recording = new PanicRecordingSettings();

        private PlayerStatus _playerStatus;
        private PanicMomentRecorder _momentRecorder;
        private PanicFrameRecorder _frameRecorder;
        private PanicFightReview _fightReview;
        private PlayerInput _playerInput;
        private PanicSessionInfo _info;
        private string _infoPath;
        private StreamWriter _writer;
        private float _nextSampleTime;
        private float _nextFlushTime;

        /// <summary>記録中のファイルの絶対パス。記録していなければ null。</summary>
        public string FilePath { get; private set; }

        /// <summary>この起動で記録するか。焦り度検証用ビルドでだけ true（エディターでは決して記録しない）。</summary>
        private static bool ShouldRecord
        {
            get
            {
#if PANIC_VERIFICATION_BUILD && !UNITY_EDITOR
                return true;
#else
                return false;
#endif
            }
        }

        private void Awake()
        {
            if (!ShouldRecord)
            {
                // 焦り度検証用ビルド以外（エディター・他のビルド）ではファイルを作らない
                enabled = false;
                return;
            }

            if (_panicDetector == null)
                _panicDetector = FindAnyObjectByType<PanicDetector>(FindObjectsInactive.Exclude);

            if (_panicDetector == null)
            {
                Debug.LogError($"{name}: PanicDetector が見つからないため焦り度ログを記録しません");
                enabled = false;
                return;
            }
            _playerStatus = _panicDetector.GetComponent<PlayerStatus>();
            // 操作機器（キーボード・マウスかパッドか）の判別用。無ければ「不明」として記録する
            _playerInput = _panicDetector.GetComponent<PlayerInput>();

            if (_boss == null)
                _boss = FindAnyObjectByType<TutorialBossController>(FindObjectsInactive.Exclude);
        }

        // 記録を止める時（ゲームの終了を含む）に、情報ファイルを最終の内容で書き直す
        private void OnApplicationQuit()
        {
            FinishInfo();
        }

        private void OnEnable()
        {
            _panicDetector.PanicSignalDetected += OnSignalDetected;
            _panicDetector.PanicLevelChanged += OnLevelChanged;
        }

        private void OnDisable()
        {
            // Awake で記録しないと決めて自分を無効にした時も呼ばれる(その時は購読していない)
            if (_panicDetector == null)
                return;
            _panicDetector.PanicSignalDetected -= OnSignalDetected;
            _panicDetector.PanicLevelChanged -= OnLevelChanged;
            _writer?.Flush();
        }

        // 列見出しに指標の一覧を使うため、PanicDetector の Awake（指標一覧の生成）が済んだ後に開く。
        // ボスの追い込み判断もボスの Awake で作られるので、購読はここで行う
        private void Start()
        {
            OpenFile();

            if (_boss != null)
            {
                _boss.PanicPressure.PressureStarted += OnPressureStarted;
                _boss.PanicPressure.PressureEnded += OnPressureEnded;
            }
            PanicStressorLog.Marked += OnStressorMarked;
        }

        private void OnDestroy()
        {
            PanicStressorLog.Marked -= OnStressorMarked;
            if (_boss != null && _boss.PanicPressure != null)
            {
                _boss.PanicPressure.PressureStarted -= OnPressureStarted;
                _boss.PanicPressure.PressureEnded -= OnPressureEnded;
            }

            FinishInfo();
            _writer?.Dispose();
            _writer = null;
        }

        private void FinishInfo()
        {
            if (_info == null)
                return;

            _info.Write(_infoPath, Path.GetFileName(FilePath), isFinished: true);
        }

        private string CurrentControlScheme =>
            _playerInput != null && !string.IsNullOrEmpty(_playerInput.currentControlScheme)
                ? _playerInput.currentControlScheme
                : "不明";

        private void OnPressureStarted(PanicCategory category)
        {
            if (_writer == null)
                return;

            WriteRow("pressure", $"開始:{category.ToDisplayName()}");
        }

        private void OnPressureEnded()
        {
            if (_writer == null)
                return;

            WriteRow("pressure", $"終了:{_boss.PanicPressure.Mode.ToDisplayName()}");
        }

        // 焦らせる演出の段階（演出の前後で行動を比べるため、変わった時刻を残す）
        private void OnStressorMarked(string detail)
        {
            if (_writer == null)
                return;

            WriteRow("stressor", detail);
        }

        private void Update()
        {
            if (_writer == null)
                return;

            _info.Tick(CurrentControlScheme, Time.unscaledDeltaTime);

            if (Time.time >= _nextSampleTime)
            {
                // 一時停止明けに溜まった分をまとめて書かないよう、基準は前回予定時刻ではなく現在時刻にする
                _nextSampleTime = Time.time + 1f / _samplesPerSecond;
                if (!_recordOnlyInCombat || _panicDetector.IsInCombat)
                {
                    WriteRow("sample", string.Empty);
                }
            }

            if (Time.unscaledTime >= _nextFlushTime)
            {
                _nextFlushTime = Time.unscaledTime + FlushInterval;
                _writer.Flush();
            }
        }

        private void OnLevelChanged(PanicLevel level)
        {
            if (_writer == null)
                return;

            WriteRow("level", level.ToDisplayName());
        }

        private void OnSignalDetected(string signalName)
        {
            if (_writer == null)
                return;

            WriteRow("signal", signalName);
        }

        private void OpenFile()
        {
            string directory = PanicLogLocation.PrepareDirectory();
            if (directory == null)
            {
                Debug.LogError("[焦り度ログ] 保存できる場所が無いため記録しません");
                enabled = false;
                return;
            }

            // 遊ぶ人が送る時に目にするので、何を測っているかが分かる名前にしない
            string baseName = $"play_{DateTime.Now:yyyyMMdd_HHmmss}";
            string path = Path.Combine(directory, baseName + ".csv");

            try
            {
                _writer = new StreamWriter(path, false, new UTF8Encoding(true));
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Debug.LogError(
                    $"[焦り度ログ] ファイルを作れなかったため記録しません: {path}\n{e.Message}"
                );
                enabled = false;
                return;
            }

            FilePath = path;
            _writer.WriteLine(BuildHeader());
            Debug.Log($"[焦り度ログ] 記録を開始しました: {path}");

            PanicLogLocation.WriteGuide(directory);
            PanicSessionNotes.Set("参加者ID", PanicParticipantId.GetOrCreate(directory));
            _info = new PanicSessionInfo();
            _infoPath = Path.Combine(directory, baseName + "_info.txt");
            // 強制終了で終了時の書き込みが失われても、開始時の情報は残るよう先に一度書く
            _info.Write(_infoPath, Path.GetFileName(path), isFinished: false);

            StartRecorders(directory, baseName);
        }

        private void StartRecorders(string directory, string baseName)
        {
            if (_recording.Enabled)
            {
                _frameRecorder = gameObject.AddComponent<PanicFrameRecorder>();
                _frameRecorder.hideFlags = HideFlags.DontSave;
                _frameRecorder.Begin(_recording, _panicDetector, directory, baseName);
            }
            else
            {
                PanicSessionNotes.Set("録画", "しない設定");
            }

            _momentRecorder = gameObject.AddComponent<PanicMomentRecorder>();
            _momentRecorder.hideFlags = HideFlags.DontSave;
            _momentRecorder.Begin(
                _panicDetector,
                _frameRecorder,
                Path.Combine(directory, baseName + "_moments.csv")
            );

            if (!_reviewAfterFight)
                return;

            _fightReview = gameObject.AddComponent<PanicFightReview>();
            _fightReview.hideFlags = HideFlags.DontSave;
            _fightReview.Begin(
                _momentRecorder,
                _frameRecorder,
                _playerStatus,
                _playerInput,
                Path.Combine(directory, baseName + "_review.csv"),
                _reviewMomentsPerFight,
                reviewOnQuit: true
            );
        }

        private string BuildHeader()
        {
            var header = new StringBuilder(
                "time,row_type,detail,in_combat,enemy,enemy_attacking,enemy_distance,player_hp_ratio,panic_score,level,dominant_category"
            );
            foreach (PanicCategory category in Categories)
            {
                header.Append(',').Append(category.ToDisplayName()).Append("_焦り度");
            }
            foreach (PanicSignal signal in _panicDetector.Signals)
            {
                header.Append(',').Append(signal.DisplayName).Append("_スコア");
                header
                    .Append(',')
                    .Append(signal.DisplayName)
                    .Append('_')
                    .Append(signal.RawValueUnit);
            }
            header.Append(
                ",boss_state,boss_pressure,boss_pressure_category,pressure_remaining,breather_remaining,next_attack_in,control_scheme,frame_ms,recording_fps"
            );
            return header.ToString();
        }

        private void WriteRow(string rowType, string detail)
        {
            PanicContext context = _panicDetector.Context;
            EnemyBaseController enemy = context.EngagedEnemy;
            float hpRatio =
                _playerStatus.CurrentMaxHp > 0f
                    ? _playerStatus.CurrentHp / _playerStatus.CurrentMaxHp
                    : 0f;

            var row = new StringBuilder();
            row.Append(Format(Time.time));
            row.Append(',').Append(rowType);
            row.Append(',').Append(EscapeCell(detail));
            row.Append(',').Append(context.IsInCombat ? 1 : 0);
            row.Append(',').Append(enemy != null ? EscapeCell(enemy.name) : string.Empty);
            row.Append(',').Append(context.IsEnemyAttacking ? 1 : 0);
            row.Append(',').Append(Format(context.EnemyDistance));
            row.Append(',').Append(Format(hpRatio));
            row.Append(',').Append(Format(_panicDetector.PanicScore));
            row.Append(',').Append(_panicDetector.Level.ToDisplayName());
            row.Append(',').Append(_panicDetector.DominantCategory.ToDisplayName());
            foreach (PanicCategory category in Categories)
            {
                row.Append(',').Append(Format(_panicDetector.GetCategoryScore(category)));
            }
            foreach (PanicSignal signal in _panicDetector.Signals)
            {
                row.Append(',').Append(Format(signal.Score));
                row.Append(',').Append(Format(signal.RawValue));
            }
            AppendBossColumns(row);
            row.Append(',').Append(EscapeCell(CurrentControlScheme));
            row.Append(',').Append(Format(Time.unscaledDeltaTime * 1000f));
            row.Append(',')
                .Append(
                    Format(_frameRecorder != null ? _frameRecorder.CurrentFramesPerSecond : 0f)
                );
            _writer.WriteLine(row.ToString());
        }

        // 焦りへのボスの反応。ボスがいなければ列の数だけ空欄にする（列がずれないように）
        private void AppendBossColumns(StringBuilder row)
        {
            if (_boss == null)
            {
                row.Append(",,,,,,");
                return;
            }

            TutorialBossPanicPressure pressure = _boss.PanicPressure;
            bool isPressing = pressure.Mode == TutorialBossPressureMode.Pressing;
            row.Append(',').Append(_boss.CurrentStateName);
            row.Append(',').Append(pressure.Mode.ToDisplayName());
            row.Append(',').Append(isPressing ? pressure.Category.ToDisplayName() : string.Empty);
            row.Append(',').Append(Format(pressure.PressureRemaining));
            row.Append(',').Append(Format(pressure.BreatherRemaining));
            row.Append(',').Append(Format(_boss.TimeUntilNextAttack));
        }

        // 端末の地域設定で小数点がカンマになると列がずれるため、常に InvariantCulture で書く
        private static string Format(float value) =>
            value.ToString("0.###", CultureInfo.InvariantCulture);

        // 名前にカンマや引用符が入っても列がずれないよう、CSV の規則で囲む
        private static string EscapeCell(string value)
        {
            if (value.IndexOfAny(new[] { ',', '"', '\n', '\r' }) < 0)
                return value;
            return "\"" + value.Replace("\"", "\"\"") + "\"";
        }
    }
}
