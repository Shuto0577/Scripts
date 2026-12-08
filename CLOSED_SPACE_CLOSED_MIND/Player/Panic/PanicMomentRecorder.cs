using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 振り返りで見せる場面の候補を、交戦中に記録する（PanicSessionLogger が付けて使う）。
    ///   検知の場面 … 各指標が焦りの兆候を検知し始めた瞬間（焦りの段階に達したかは問わない。指標ごとに確かめるため）
    ///   基準の場面 … 交戦中から無作為に選んだ瞬間（検知した場面と「焦った」の答えの割合を比べるため）
    ///   演出の場面 … 焦らせる演出（検証用）の最中に、演出の側が頼んだ瞬間（<see cref="PanicStressorLog"/>）
    /// どちらの場面にも、その瞬間にスコアが出ていた指標を残す（基準の場面と比べる分析に使う）。
    /// 候補の一覧はログと同じフォルダの「&lt;ログ名&gt;_moments.csv」に書く。
    ///
    /// 録画（<see cref="PanicFrameRecorder"/>）が止まっていれば、代わりにその瞬間の画面を1枚だけ撮る。
    /// </summary>
    public sealed class PanicMomentRecorder : MonoBehaviour
    {
        // 同じ指標が続けて検知しても、この間（秒）は次の場面にしない（同じ焦りの続きを何度も聞かないため）
        private const float SameSignalCooldown = 8f;

        // 基準の場面を選ぶ間隔（秒）。この範囲で無作為に決める
        private const float ControlIntervalMin = 5f;
        private const float ControlIntervalMax = 12f;

        // 種類ごとに残す候補の上限（1戦は数分なので、通常は届かない）
        private const int MaxMomentsPerKind = 60;

        // 録画が無い時に撮る画像の大きさ（16:9）
        private const int StillWidth = 480;
        private const int StillHeight = 270;

        private readonly List<PanicMoment> _moments = new List<PanicMoment>();
        private readonly Dictionary<string, float> _lastDetectedTime =
            new Dictionary<string, float>();

        private PanicDetector _detector;
        private PlayerStatus _playerStatus;
        private PanicFrameRecorder _frameRecorder;
        private string _listPath;
        private float _nextControlTime = float.NegativeInfinity;
        private int _detectedCount;
        private int _controlCount;

        /// <summary>記録した候補（古い順）。</summary>
        public IReadOnlyList<PanicMoment> Moments => _moments;

        /// <summary>記録を始める。frameRecorder は録画しない時は null。</summary>
        public void Begin(PanicDetector detector, PanicFrameRecorder frameRecorder, string listPath)
        {
            _detector = detector;
            _playerStatus = detector.GetComponent<PlayerStatus>();
            _frameRecorder = frameRecorder;
            _listPath = listPath;
            _detector.PanicSignalDetected += OnSignalDetected;
            PanicStressorLog.ReviewMomentRequested += OnStressorMomentRequested;
        }

        private void OnDestroy()
        {
            PanicStressorLog.ReviewMomentRequested -= OnStressorMomentRequested;
            if (_detector != null)
                _detector.PanicSignalDetected -= OnSignalDetected;

            foreach (PanicMoment moment in _moments)
            {
                if (moment.Still != null)
                    Destroy(moment.Still);
            }
        }

        private void Update()
        {
            if (!IsRecordingNow)
                return;

            // 交戦に入った最初のフレームで間隔を決める（交戦前の時間を数えないため）
            if (float.IsNegativeInfinity(_nextControlTime))
            {
                ScheduleNextControl();
                return;
            }

            if (Time.time < _nextControlTime)
                return;

            ScheduleNextControl();
            if (_controlCount < MaxMomentsPerKind)
            {
                _controlCount++;
                Add(PanicMomentKind.Control, string.Empty);
            }
        }

        // 交戦中で、倒れておらず、振り返りを開いていない間だけ記録する（倒れた後の場面は振り返っても意味が無いため）
        private bool IsRecordingNow =>
            _detector.IsInCombat && !_playerStatus.IsDead && !PanicReviewGate.IsReviewing;

        private void ScheduleNextControl() =>
            _nextControlTime =
                Time.time + UnityEngine.Random.Range(ControlIntervalMin, ControlIntervalMax);

        private void OnSignalDetected(string signalName)
        {
            if (!IsRecordingNow || _detectedCount >= MaxMomentsPerKind)
                return;
            if (
                _lastDetectedTime.TryGetValue(signalName, out float last)
                && Time.time - last < SameSignalCooldown
            )
            {
                return;
            }

            _lastDetectedTime[signalName] = Time.time;
            _detectedCount++;
            Add(PanicMomentKind.Detected, signalName);
        }

        // 焦らせる演出の最中の場面。演出の側が1回につき1つだけ頼むので、間隔や上限では絞らない
        private void OnStressorMomentRequested()
        {
            if (_detector == null || !IsRecordingNow)
                return;

            Add(PanicMomentKind.Stressor, string.Empty);
        }

        private void Add(PanicMomentKind kind, string signal)
        {
            var moment = new PanicMoment
            {
                Index = _moments.Count + 1,
                Time = Time.time,
                Kind = kind,
                Signal = signal,
                PanicScore = _detector.PanicScore,
            };
            foreach (PanicSignal active in _detector.Signals)
            {
                if (active.Score > 0f)
                    moment.ActiveSignals.Add(active.DisplayName);
            }
            _moments.Add(moment);
            AppendToList(moment);

            if (_frameRecorder == null || !_frameRecorder.IsRecording)
                StartCoroutine(CaptureStill(moment));
        }

        private IEnumerator CaptureStill(PanicMoment moment)
        {
            // 描画が終わった後でないと、その瞬間の画面を撮れない
            yield return new WaitForEndOfFrame();

            Texture2D screen = ScreenCapture.CaptureScreenshotAsTexture();
            RenderTexture previous = RenderTexture.active;
            RenderTexture temporary = RenderTexture.GetTemporary(StillWidth, StillHeight, 0);
            Graphics.Blit(screen, temporary);
            RenderTexture.active = temporary;

            var still = new Texture2D(StillWidth, StillHeight, TextureFormat.RGB24, false);
            still.ReadPixels(new Rect(0, 0, StillWidth, StillHeight), 0, 0);
            still.Apply();

            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(temporary);
            Destroy(screen);
            moment.Still = still;
        }

        // 候補を1行ずつ書き足す（強制終了でも、そこまでの候補は残るように）
        private void AppendToList(PanicMoment moment)
        {
            try
            {
                bool isNew = !File.Exists(_listPath);
                using var writer = new StreamWriter(_listPath, true, new UTF8Encoding(true));
                if (isNew)
                    writer.WriteLine("moment,time,kind,signal,active_signals,panic_score");
                writer.WriteLine(
                    string.Join(
                        ",",
                        moment.Index.ToString(CultureInfo.InvariantCulture),
                        moment.Time.ToString("0.###", CultureInfo.InvariantCulture),
                        moment.Kind.ToDisplayName(),
                        moment.Signal,
                        string.Join("/", moment.ActiveSignals),
                        moment.PanicScore.ToString("0.#", CultureInfo.InvariantCulture)
                    )
                );
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Debug.LogWarning(
                    $"[焦り度ログ] 場面の候補を書けませんでした: {_listPath}\n{e.Message}"
                );
            }
        }
    }
}
