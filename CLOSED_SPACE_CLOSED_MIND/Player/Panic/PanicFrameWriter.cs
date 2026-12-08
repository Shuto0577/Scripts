using System;
using System.Collections.Concurrent;
using System.IO;
using System.Threading;
using UnityEngine;
using UnityEngine.Experimental.Rendering;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 録画の1コマ（RGBA の画素）を、ゲームとは別のスレッドで JPEG にしてファイルへ書く。
    /// JPEG への変換と書き込みは重いので、ゲームの1フレームを止めないよう別スレッドに任せる
    /// （ImageConversion.EncodeArrayToJPG は、Unity のドキュメントで別スレッドから呼べるとされている）。
    ///
    /// 毎コマ大きな配列を作るとガベージコレクションでカクつくため、画素の配列は使い回す（<see cref="RentBuffer"/>）。
    /// 待ちが上限に達している時は新しいコマを受け付けない（呼ぶ側はそのコマを撮らない）。
    /// </summary>
    public sealed class PanicFrameWriter : IDisposable
    {
        // 終了時に、書き残しを待つ最長の時間（ミリ秒）。待ちすぎるとシーンの切り替えや終了が止まるため
        private const int FinishTimeoutMilliseconds = 3000;

        private readonly BlockingCollection<Job> _queue;
        private readonly ConcurrentBag<byte[]> _buffers = new ConcurrentBag<byte[]>();
        private readonly Thread _thread;
        private readonly int _bufferLength;
        private int _failedCount;

        public PanicFrameWriter(int width, int height, int maxPending)
        {
            Width = width;
            Height = height;
            _bufferLength = width * height * 4;
            _queue = new BlockingCollection<Job>(maxPending);
            _thread = new Thread(Run) { IsBackground = true, Name = "PanicFrameWriter" };
            _thread.Start();
        }

        public int Width { get; }
        public int Height { get; }

        /// <summary>書き込みに失敗したコマの数。</summary>
        public int FailedCount => Volatile.Read(ref _failedCount);

        /// <summary>1コマ分の画素を入れる配列を借りる。<see cref="TryEnqueue"/> に渡さなかった時は <see cref="ReturnBuffer"/> で返す。</summary>
        public byte[] RentBuffer() =>
            _buffers.TryTake(out byte[] buffer) ? buffer : new byte[_bufferLength];

        public void ReturnBuffer(byte[] buffer) => _buffers.Add(buffer);

        /// <summary>1コマを書き出し待ちに入れる。待ちが一杯なら false（配列は呼ぶ側が返す）。</summary>
        public bool TryEnqueue(byte[] pixels, string path, int quality)
        {
            if (_queue.IsAddingCompleted)
                return false;
            return _queue.TryAdd(new Job(pixels, path, quality));
        }

        /// <summary>受付を締め、書き残しを少しだけ待ってから終える。</summary>
        public void Dispose()
        {
            _queue.CompleteAdding();
            if (!_thread.Join(FinishTimeoutMilliseconds))
            {
                Debug.LogWarning("[焦り度ログ] 録画の書き残しを待ちきれずに終えました");
                return;
            }
            _queue.Dispose();
        }

        private void Run()
        {
            foreach (Job job in _queue.GetConsumingEnumerable())
            {
                try
                {
                    byte[] jpeg = ImageConversion.EncodeArrayToJPG(
                        job.Pixels,
                        GraphicsFormat.R8G8B8A8_UNorm,
                        (uint)Width,
                        (uint)Height,
                        0,
                        job.Quality
                    );
                    File.WriteAllBytes(job.Path, jpeg);
                }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
                {
                    Interlocked.Increment(ref _failedCount);
                }
                finally
                {
                    _buffers.Add(job.Pixels);
                }
            }
        }

        private readonly struct Job
        {
            public readonly byte[] Pixels;
            public readonly string Path;
            public readonly int Quality;

            public Job(byte[] pixels, string path, int quality)
            {
                Pixels = pixels;
                Path = path;
                Quality = quality;
            }
        }
    }
}
