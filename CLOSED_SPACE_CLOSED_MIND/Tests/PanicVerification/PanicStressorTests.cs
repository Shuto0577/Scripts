using CreativeAI.Gameplay;
using NUnit.Framework;
using UnityEngine;

namespace CreativeAI.Tests.EditMode
{
    /// <summary>
    /// 焦らせる演出（検証用）の時刻・点滅・地点の計算の検証。
    /// 目は間隔をばらつかせて点滅し、出てくる地点はマップの面から偏りなく選び、足音はプレイヤーのそばを横切る。
    /// </summary>
    public class PanicStressorTests
    {
        [Test]
        public void 目は消えた状態から始まり決めた時間だけ光る()
        {
            var blink = new PanicStressorBlink(
                onSeconds: 0.4f,
                offSecondsMin: 2f,
                offSecondsMax: 3f,
                new System.Random(1)
            );

            Assert.That(blink.IsOn, Is.False);
            Assert.That(blink.Tick(1.9f), Is.False, "消えている時間の最小より前には光らない");

            float elapsed = 1.9f;
            while (!blink.IsOn)
            {
                blink.Tick(0.05f);
                elapsed += 0.05f;
            }
            Assert.That(elapsed, Is.InRange(2f, 3.05f));

            Assert.That(blink.Tick(0.35f), Is.False);
            Assert.That(blink.Tick(0.1f), Is.True);
            Assert.That(blink.IsOn, Is.False, "光る時間が過ぎたら消える");
        }

        [Test]
        public void マップの点は面積に比例して三角形を選び三角形の中に収まる()
        {
            // 面積 1 の三角形と、面積 9 の三角形
            var vertices = new[]
            {
                new Vector3(0f, 0f, 0f),
                new Vector3(1f, 0f, 0f),
                new Vector3(0f, 0f, 2f),
                new Vector3(10f, 0f, 0f),
                new Vector3(13f, 0f, 0f),
                new Vector3(10f, 0f, 6f),
            };
            var indices = new[] { 0, 1, 2, 3, 4, 5 };
            var sampler = new PanicStressorTriangleSampler(vertices, indices);
            var random = new System.Random(5);

            int inLarge = 0;
            const int Samples = 2000;
            for (int i = 0; i < Samples; i++)
            {
                Vector3 point = sampler.Pick(random);
                bool inSmall =
                    point.x <= 1f && point.z <= 2f && point.x / 1f + point.z / 2f <= 1.0001f;
                bool isLarge =
                    point.x >= 10f
                    && point.z >= 0f
                    && (point.x - 10f) / 3f + point.z / 6f <= 1.0001f;
                Assert.That(inSmall || isLarge, Is.True, $"三角形の外の点: {point}");
                if (isLarge)
                    inLarge++;
            }

            // 大きい三角形が全体の面積の 9/10 なので、選ばれる割合も 9 割前後になる
            Assert.That(inLarge / (float)Samples, Is.InRange(0.87f, 0.93f));
        }

        [Test]
        public void 足音はプレイヤーのそばを決めた距離で横切り決めた間隔で鳴る()
        {
            Vector3 player = new Vector3(3f, 0f, -2f);
            var pass = PanicStressorFootstepPass.Across(
                player,
                angleDegrees: 90f,
                passDistance: 2f,
                length: 10f,
                speed: 5f,
                stepInterval: 0.5f
            );

            int steps = 0;
            float closest = float.MaxValue;
            for (int i = 0; i < 50 && !pass.IsFinished; i++)
            {
                if (pass.Tick(0.05f, out Vector3 position))
                    steps++;
                closest = Mathf.Min(closest, Vector3.Distance(player, position));
            }

            // 長さ 10m を 5m/秒 で走るので 2 秒。0.5 秒ごとに 1 歩で 4 歩
            Assert.That(pass.IsFinished, Is.True);
            Assert.That(steps, Is.EqualTo(4));
            Assert.That(
                closest,
                Is.EqualTo(2f).Within(0.3f),
                "最も近づく所で、横に決めた距離だけ離れる"
            );
        }
    }
}
