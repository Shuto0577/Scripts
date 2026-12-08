using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Rendering;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 戦闘中の画面を、小さな連番の JPEG として残す（PanicSessionLogger が付けて使う）。
    /// 振り返りで場面の前後を短い動画として見せるのと、集めた後に1本の動画にまとめて見返すために使う。
    /// 画像はログと同じフォルダの「&lt;ログ名&gt;_frames」に、コマの一覧（時刻）は同じフォルダの frames.csv に書く。
    ///
    /// ゲームの動きを重くしないための作り:
    ///   - 描画の終わった画面を GPU で縮小し、描画を止めずに受け取る（AsyncGPUReadback）
    ///   - JPEG への変換と書き込みは別スレッド（<see cref="PanicFrameWriter"/>）
    ///   - 前のコマの処理が溜まっていれば、そのコマは撮らない
    ///   - 重い状態が続いたら、コマを半分 → 停止の順に落とす（<see cref="PanicRecordingLoadGuard"/>）
    /// 交戦中で、振り返りを開いていない間だけ撮る。
    /// </summary>
    public sealed class PanicFrameRecorder : MonoBehaviour
    {
        private const string NoteKey = "録画";

        // 受け取り待ち（GPU からの読み出し中）のコマの上限
        private const int MaxReadbacksInFlight = 2;

        // コマの一覧をファイルへ書き出す間隔（秒）
        private const float FlushInterval = 1f;

        private readonly List<PanicRecordedFrame> _frames = new List<PanicRecordedFrame>();
        private readonly WaitForEndOfFrame _endOfFrame = new WaitForEndOfFrame();

        private PanicRecordingSettings _settings;
        private PanicDetector _detector;
        private PlayerStatus _playerStatus;
        private PanicRecordingLoadGuard _loadGuard;
        private PanicFrameWriter _writer;
        private StreamWriter _listWriter;
        private string _directory;
        private RenderTexture _screenTexture;
        private RenderTexture _smallTexture;
        private int _readbacksInFlight;
        private int _frameNumber;
        private int _skippedCount;
        private float _nextCaptureTime;
        private float _nextFlushTime;
        private string _history;

        /// <summary>撮ったコマ（古い順）。</summary>
        public IReadOnlyList<PanicRecordedFrame> Frames => _frames;

        /// <summary>画像を書いているフォルダ。</summary>
        public string FramesDirectory => _directory;

        /// <summary>今の1秒あたりのコマ数（止めていれば 0）。</summary>
        public float CurrentFramesPerSecond =>
            _loadGuard == null ? 0f : _settings.FramesPerSecond * _loadGuard.RateScale;

        /// <summary>今も撮っているか（重さで止めていない）。</summary>
        public bool IsRecording => _writer != null && !_loadGuard.IsStopped;

        /// <summary>録画を始める。directory はログのフォルダ、baseName はログのファイル名（拡張子なし）。</summary>
        public void Begin(
            PanicRecordingSettings settings,
            PanicDetector detector,
            string directory,
            string baseName
        )
        {
            _settings = settings;
            _detector = detector;
            _playerStatus = detector.GetComponent<PlayerStatus>();
            _loadGuard = new PanicRecordingLoadGuard(
                settings.SlowFrameSeconds,
                settings.SlowSecondsBeforeStepDown
            );
            _directory = Path.Combine(directory, baseName + "_frames");

            try
            {
                Directory.CreateDirectory(_directory);
                _listWriter = new StreamWriter(
                    Path.Combine(_directory, "frames.csv"),
                    false,
                    new UTF8Encoding(true)
                );
                _listWriter.WriteLine("frame,time,file,frames_per_second");
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Debug.LogWarning(
                    $"[焦り度ログ] 録画の保存先を作れないため録画しません: {e.Message}"
                );
                PanicSessionNotes.Set(NoteKey, "保存先を作れず録画なし");
                enabled = false;
                return;
            }

            Vector2Int size = settings.Size;
            _writer = new PanicFrameWriter(size.x, size.y, settings.MaxPendingFrames);
            _smallTexture = new RenderTexture(size.x, size.y, 0, RenderTextureFormat.ARGB32);
            _history = $"{settings.FramesPerSecond:0.#}コマ/秒";
            PanicSessionNotes.Set(NoteKey, _history);
            StartCoroutine(CaptureLoop());
        }

        /// <summary>from から to（Time.time）までのコマを、古い順に返す。</summary>
        public List<PanicRecordedFrame> GetFrames(float from, float to)
        {
            var result = new List<PanicRecordedFrame>();
            foreach (PanicRecordedFrame frame in _frames)
            {
                if (frame.Time > to)
                    break;
                if (frame.Time >= from)
                    result.Add(frame);
            }
            return result;
        }

        private void Update()
        {
            if (_listWriter != null && Time.unscaledTime >= _nextFlushTime)
            {
                _nextFlushTime = Time.unscaledTime + FlushInterval;
                _listWriter.Flush();
                // 情報ファイル（*_info.txt）に、どれだけ撮りこぼしたかも残す
                PanicSessionNotes.Set(
                    NoteKey,
                    $"{_history}（撮らなかったコマ {_skippedCount}・書けなかったコマ {_writer.FailedCount}）"
                );
            }

            if (!IsCapturingNow())
                return;

            if (_loadGuard.Tick(Time.unscaledDeltaTime))
                OnLoadLevelChanged();
        }

        private void OnDestroy()
        {
            StopAllCoroutines();
            _writer?.Dispose();
            _writer = null;
            _listWriter?.Dispose();
            _listWriter = null;
            if (_screenTexture != null)
                Destroy(_screenTexture);
            if (_smallTexture != null)
                Destroy(_smallTexture);
        }

        // 交戦中・倒れていない・録画を止めていない・振り返りでゲームを止めていない時だけ撮る
        private bool IsCapturingNow() =>
            _writer != null
            && !_loadGuard.IsStopped
            && _detector.IsInCombat
            && !_playerStatus.IsDead
            && !PanicReviewGate.IsReviewing
            && Time.timeScale > 0f;

        private void OnLoadLevelChanged()
        {
            string change = _loadGuard.IsStopped ? "停止" : $"{CurrentFramesPerSecond:0.#}コマ/秒";
            _history += $" → {change}（{Time.time:F0}秒の時点、重い状態が続いたため）";
            Debug.LogWarning($"[焦り度ログ] 動きが重いため、録画を{change}にしました");
        }

        private IEnumerator CaptureLoop()
        {
            while (true)
            {
                // 描画が終わった後でないと、その瞬間の画面を撮れない
                yield return _endOfFrame;
                if (!IsCapturingNow() || Time.time < _nextCaptureTime)
                    continue;

                _nextCaptureTime = Time.time + 1f / CurrentFramesPerSecond;
                if (_readbacksInFlight >= MaxReadbacksInFlight)
                {
                    _skippedCount++;
                    continue;
                }
                Capture();
            }
        }

        private void Capture()
        {
            EnsureScreenTexture();
            ScreenCapture.CaptureScreenshotIntoRenderTexture(_screenTexture);

            // DirectX など OpenGL 以外では、撮った画面が上下逆になる（Unity の仕様）ので、縮小する時に戻す
            if (SystemInfo.graphicsUVStartsAtTop)
                Graphics.Blit(
                    _screenTexture,
                    _smallTexture,
                    new Vector2(1f, -1f),
                    new Vector2(0f, 1f)
                );
            else
                Graphics.Blit(_screenTexture, _smallTexture);

            float time = Time.time;
            int frameNumber = ++_frameNumber;
            float framesPerSecond = CurrentFramesPerSecond;
            _readbacksInFlight++;
            AsyncGPUReadback.Request(
                _smallTexture,
                0,
                TextureFormat.RGBA32,
                request => OnReadback(request, time, frameNumber, framesPerSecond)
            );
        }

        private void EnsureScreenTexture()
        {
            if (
                _screenTexture != null
                && _screenTexture.width == Screen.width
                && _screenTexture.height == Screen.height
            )
            {
                return;
            }

            if (_screenTexture != null)
                Destroy(_screenTexture);
            _screenTexture = new RenderTexture(
                Screen.width,
                Screen.height,
                0,
                RenderTextureFormat.ARGB32
            );
        }

        private void OnReadback(
            AsyncGPUReadbackRequest request,
            float time,
            int frameNumber,
            float framesPerSecond
        )
        {
            _readbacksInFlight--;
            // 受け取るまでの間にシーンを離れていれば、書き出し先はもう無い
            if (_writer == null || request.hasError)
            {
                _skippedCount++;
                return;
            }

            NativeArray<byte> data = request.GetData<byte>();
            byte[] pixels = _writer.RentBuffer();
            if (data.Length != pixels.Length)
            {
                _writer.ReturnBuffer(pixels);
                _skippedCount++;
                return;
            }
            data.CopyTo(pixels);

            string fileName = $"frame_{frameNumber:000000}.jpg";
            string path = Path.Combine(_directory, fileName);
            if (!_writer.TryEnqueue(pixels, path, _settings.JpegQuality))
            {
                _writer.ReturnBuffer(pixels);
                _skippedCount++;
                return;
            }

            _frames.Add(new PanicRecordedFrame(time, path));
            _listWriter.WriteLine(
                string.Join(
                    ",",
                    frameNumber.ToString(CultureInfo.InvariantCulture),
                    time.ToString("0.###", CultureInfo.InvariantCulture),
                    fileName,
                    framesPerSecond.ToString("0.#", CultureInfo.InvariantCulture)
                )
            );
        }
    }
}
