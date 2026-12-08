using CreativeAI.Gameplay;
using NUnit.Framework;

namespace CreativeAI.Tests.EditMode
{
    /// <summary>
    /// 録画の重さの見張りが、重い状態が続いた時だけコマを半分→停止と落とし、一瞬の引っかかりでは落とさないかの検証。
    /// </summary>
    public class PanicRecordingLoadGuardTests
    {
        private const float SlowFrame = 0.022f;
        private const float StepDownAfter = 3f;

        private static PanicRecordingLoadGuard CreateGuard() =>
            new PanicRecordingLoadGuard(SlowFrame, StepDownAfter);

        private static void Run(
            PanicRecordingLoadGuard guard,
            float frameSeconds,
            float totalSeconds
        )
        {
            for (float t = 0f; t < totalSeconds; t += frameSeconds)
                guard.Tick(frameSeconds);
        }

        [Test]
        public void 軽い間は通常のコマ数のまま()
        {
            PanicRecordingLoadGuard guard = CreateGuard();

            Run(guard, 0.016f, 60f);

            Assert.That(guard.Level, Is.EqualTo(PanicRecordingLoadGuard.FullRate));
            Assert.That(guard.RateScale, Is.EqualTo(1f));
        }

        [Test]
        public void 重い状態が続くと半分に落とし次に止める()
        {
            PanicRecordingLoadGuard guard = CreateGuard();

            Run(guard, 0.05f, 3.2f);
            Assert.That(guard.Level, Is.EqualTo(PanicRecordingLoadGuard.HalfRate));
            Assert.That(guard.RateScale, Is.EqualTo(0.5f));

            Run(guard, 0.05f, 3.2f);
            Assert.That(guard.IsStopped, Is.True);
            Assert.That(guard.RateScale, Is.EqualTo(0f));
        }

        [Test]
        public void 一瞬の引っかかりでは落とさない()
        {
            PanicRecordingLoadGuard guard = CreateGuard();

            for (int i = 0; i < 20; i++)
            {
                // 0.5秒の引っかかりのあと、軽いフレームが続く
                guard.Tick(0.5f);
                Run(guard, 0.016f, 2f);
            }

            Assert.That(guard.Level, Is.EqualTo(PanicRecordingLoadGuard.FullRate));
        }

        [Test]
        public void 一度落としたら軽くなっても戻さない()
        {
            PanicRecordingLoadGuard guard = CreateGuard();

            Run(guard, 0.05f, 3.2f);
            Run(guard, 0.016f, 60f);

            Assert.That(guard.Level, Is.EqualTo(PanicRecordingLoadGuard.HalfRate));
        }
    }
}
