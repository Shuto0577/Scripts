using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using Random = UnityEngine.Random;

namespace CaringFailures
{
    /// <summary>
    /// ジャンプスケア演出を「いつ出すか」を決める。世話部屋のシーンに置き、その日の世話時間だけ働く。
    ///
    /// 日をまたぐ回数と保証日は RunProgress に預け、シーンを読み込むたびに引き継ぐ（セーブにもそのまま載る）。
    /// シーンをまたいで残さないのは、同じオブジェクトに付いた JumpscareDirector まで残ってしまい、
    /// 前の日の（破棄済みの）演出を参照し続けて「演出が無い」エラーになるため。
    ///
    /// 仕様：クリアまでの7日間で必ず1回以上出し、多すぎないよう最大3回までとする。
    /// これを満たすため、次の2つの経路で演出を要求する。
    ///   ・世話時間中の定期抽選（低確率。これが通常の出現経路）
    ///   ・一度も出ていないまま保証日を迎えた場合の強制発生
    /// これとは別に、かまちょ行動からも RequestJumpscare() が呼ばれる。
    /// 仕様の「かまちょ中はジャンプスケアが起こりやすくなる」は、定期抽選に倍率を掛けるのではなく
    /// 出現経路がもう一つ増えることで表している。
    ///
    /// 演出の中身は JumpscareDirector が持ち、ここは回数と時期だけを扱う。
    /// </summary>
    public class JumpscareScheduler : MonoBehaviour
    {
        public static JumpscareScheduler Instance { get; private set; }

        /// <summary>7日間（1周）で出す上限回数</summary>
        private const int MaxOccurrencesPerRun = 3;

        [Header("定期抽選")]
        [Tooltip("世話フェーズ開始から最初の抽選までの時間（秒）。始まってすぐ出ると準備が間に合わない")]
        [SerializeField] private float _firstCheckDelay = 45f;

        [Tooltip("抽選の間隔（秒）")]
        [SerializeField] private float _checkInterval = 40f;

        [Tooltip("抽選ごとに演出が起こる確率")]
        [SerializeField] private float _checkProbability = 0.08f;

        [Tooltip("前回の演出からこの時間（秒）が経つまでは次を出さない。立て続けに起きると演出が安くなる")]
        [SerializeField] private float _minIntervalSeconds = 90f;

        [Header("出現保証")]
        [Tooltip("一度も出ていない場合に強制発生させる時刻の範囲。世話時間に対する割合で指定する")]
        [SerializeField] private Vector2 _guaranteedTimeRange = new Vector2(0.25f, 0.75f);

        /// <summary>1周（7日間）で演出が起きた回数</summary>
        private int _totalOccurrences;

        /// <summary>
        /// 一度も演出が起きていない場合に強制発生させる日。
        /// 7日目まで待つと必ず最終日に出ることになり、周回するとすぐ読めてしまうため、
        /// 1周ごとにランダムで決める。
        /// </summary>
        private int _guaranteedDay;

        /// <summary>直近の演出が始まった時刻（Time.time）。連続発生を防ぐために使う</summary>
        private float _lastOccurrenceTime = float.NegativeInfinity;

        /// <summary>世話フェーズ中だけ動かす抽選処理の停止用</summary>
        private CancellationTokenSource _phaseCts;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                // オブジェクトごと消すと、同じオブジェクトに付いた演出の進行役まで消えてしまう
                Debug.LogError($"[JumpscareScheduler] シーンに2つ置かれているため、{name} の方は使わない。", this);
                Destroy(this);
                return;
            }
            Instance = this;

            StartNewRun();
        }

        private void Start()
        {
            if (GameStateMachine.Instance != null)
                GameStateMachine.Instance.OnStateChanged += HandleGameStateChanged;

            if (DayCycle.Instance != null)
                DayCycle.Instance.OnDayAdvanced += HandleDayAdvanced;

            // GameStateMachine を置いていない検証用シーンでは、その場で抽選を始める
            if (GameStateMachine.Instance == null) BeginCaringPhase();
        }

        private void OnDestroy()
        {
            if (GameStateMachine.Instance != null)
                GameStateMachine.Instance.OnStateChanged -= HandleGameStateChanged;

            if (DayCycle.Instance != null)
                DayCycle.Instance.OnDayAdvanced -= HandleDayAdvanced;

            EndCaringPhase();

            if (Instance == this) Instance = null;
        }

        /// <summary>
        /// 回数制限を確認したうえで演出を要求します。かまちょ行動などから呼びます。
        /// スケジューラを置いていない検証用シーンでも演出を確認できるよう、
        /// インスタンスが無い場合は回数を数えずそのまま再生します。
        /// </summary>
        /// <returns>演出を開始できた場合は true</returns>
        public static bool RequestJumpscare()
        {
            if (Instance != null) return Instance.TryOccur();

            return JumpscareDirector.Instance != null && JumpscareDirector.Instance.TryPlay();
        }

        /// <summary>
        /// 1周（7日間）ぶんの出現状況を用意します。
        /// 2日目以降や「続きから」で再開したプレイでは、RunProgress に預けた出現状況を引き継ぎます。
        /// 引き継がないと、世話部屋を読み込むたびに回数が 0 に戻り、上限の3回を超えて出てしまうためです。
        /// </summary>
        private void StartNewRun()
        {
            _lastOccurrenceTime = float.NegativeInfinity;

            var progress = RunProgress.Instance;
            if (progress != null && progress.HasActiveRun && progress.JumpscareGuaranteedDay > 0)
            {
                SyncFromRunProgress();
                return;
            }

            _totalOccurrences = 0;
            _guaranteedDay = Random.Range(1, DayCycle.TotalDays + 1);
            StoreToRunProgress();

            Debug.Log($"[JumpscareScheduler] 今回の周回では {_guaranteedDay} 日目までに必ず1回発生させる。");
        }

        /// <summary>セーブから読み込んだ出現状況に合わせます。「続きから」で再開したときに呼びます。</summary>
        public void SyncFromRunProgress()
        {
            var progress = RunProgress.Instance;
            if (progress == null || !progress.HasActiveRun) return;

            _totalOccurrences = progress.JumpscareOccurrences;
            _guaranteedDay = progress.JumpscareGuaranteedDay;
            Debug.Log($"[JumpscareScheduler] 出現状況を引き継いだ（{_totalOccurrences}/{MaxOccurrencesPerRun} 回、保証日 {_guaranteedDay} 日目）。");
        }

        private void StoreToRunProgress()
        {
            var progress = RunProgress.Instance;
            if (progress == null || !progress.HasActiveRun) return;
            progress.StoreJumpscareState(_totalOccurrences, _guaranteedDay);
        }

        private void HandleDayAdvanced(int day)
        {
            // ResetDays() でのみ1日目が通知される。新しい周回の開始とみなす。
            if (day == 1) StartNewRun();
        }

        private void HandleGameStateChanged(GameStateMachine.GameState state)
        {
            if (state == GameStateMachine.GameState.CaringPhase) BeginCaringPhase();
            else EndCaringPhase();
        }

        private void BeginCaringPhase()
        {
            EndCaringPhase();

            _phaseCts = new CancellationTokenSource();
            RunPeriodicCheckAsync(_phaseCts.Token).Forget();

            if (ShouldGuaranteeToday()) RunGuaranteedOccurrenceAsync(_phaseCts.Token).Forget();
        }

        private void EndCaringPhase()
        {
            _phaseCts?.Cancel();
            _phaseCts?.Dispose();
            _phaseCts = null;
        }

        /// <summary>
        /// 今日が「まだ一度も出ていないので必ず出す日」かどうか。
        /// 保証日に何らかの理由で出せなかった場合に備え、それ以降の日もすべて対象にする。
        /// </summary>
        private bool ShouldGuaranteeToday()
        {
            if (_totalOccurrences > 0) return false;

            int currentDay = DayCycle.Instance != null ? DayCycle.Instance.CurrentDay : 1;
            return currentDay >= _guaranteedDay;
        }

        /// <summary>世話時間中、一定間隔で低確率の抽選を行います。</summary>
        private async UniTaskVoid RunPeriodicCheckAsync(CancellationToken ct)
        {
            float waitSeconds = _firstCheckDelay;

            while (!ct.IsCancellationRequested)
            {
                await UniTask.Delay(TimeSpan.FromSeconds(waitSeconds), cancellationToken: ct);
                if (ct.IsCancellationRequested) return;

                waitSeconds = _checkInterval;

                if (Random.value < _checkProbability)
                {
                    await WaitUntilCaringTargetFreeAsync(ct);
                    TryOccur();
                }
            }
        }

        /// <summary>
        /// 世話対象が割り込めない行動（攻撃・掴み・喜びの舞など）を終えるまで待ちます。
        /// 抽選に当たった瞬間に行動中だからといって捨てると、出現の機会が理由なく減ってしまうため、
        /// 行動の終わりまで持ち越します。
        /// </summary>
        private static async UniTask WaitUntilCaringTargetFreeAsync(CancellationToken ct)
        {
            await UniTask.WaitUntil(
                () => JumpscareDirector.Instance == null || !JumpscareDirector.Instance.IsCaringTargetBusy,
                cancellationToken: ct);
        }

        /// <summary>
        /// 世話時間中のランダムな時刻に、一度だけ強制的に演出を起こします。
        /// その時刻までに定期抽選で出ていれば何もしません。
        /// </summary>
        private async UniTaskVoid RunGuaranteedOccurrenceAsync(CancellationToken ct)
        {
            float ratio = Random.Range(_guaranteedTimeRange.x, _guaranteedTimeRange.y);
            float delay = StageSession.CaringDurationSeconds * ratio;

            await UniTask.Delay(TimeSpan.FromSeconds(delay), cancellationToken: ct);
            if (ct.IsCancellationRequested) return;

            // 1回しか試さないため、行動の途中で弾かれるとその日は出なくなる。終わるまで待ってから出す
            await WaitUntilCaringTargetFreeAsync(ct);

            if (_totalOccurrences > 0) return;

            Debug.Log("[JumpscareScheduler] 出現保証によりジャンプスケアを発生させる。");
            TryOccur(ignoreMinInterval: true);
        }

        /// <summary>
        /// 回数と間隔を確認して演出を要求します。
        /// </summary>
        /// <param name="ignoreMinInterval">出現保証のように、前回からの間隔を無視して必ず出したい場合に true</param>
        private bool TryOccur(bool ignoreMinInterval = false)
        {
            if (_totalOccurrences >= MaxOccurrencesPerRun) return false;
            if (!ignoreMinInterval && Time.time - _lastOccurrenceTime < _minIntervalSeconds) return false;

            if (JumpscareDirector.Instance == null)
            {
                Debug.LogError("[JumpscareScheduler] JumpscareDirector がシーンに無いため、ジャンプスケアを再生できない。");
                return false;
            }

            if (!JumpscareDirector.Instance.TryPlay()) return false;

            _totalOccurrences++;
            _lastOccurrenceTime = Time.time;
            StoreToRunProgress();
            Debug.Log($"[JumpscareScheduler] ジャンプスケア発生（今回の周回で {_totalOccurrences}/{MaxOccurrencesPerRun} 回目）。");
            return true;
        }
    }
}
