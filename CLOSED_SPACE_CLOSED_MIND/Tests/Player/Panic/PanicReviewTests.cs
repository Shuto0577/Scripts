using System.Collections.Generic;
using System.Linq;
using CreativeAI.EditorTools;
using CreativeAI.Gameplay;
using NUnit.Framework;

namespace CreativeAI.Tests.EditMode
{
    /// <summary>
    /// 1戦ごとの振り返りで見せる場面の選び方と、答えの集計の検証。
    /// 検知の場面と基準の場面を半々にし、指標が偏らないよう選び、録画が重ならないよう間を空け、起きた順に並べる。
    /// </summary>
    public class PanicReviewTests
    {
        private const float Spacing = 5f;

        private static PanicMoment Detected(int index, float time, string signal) =>
            new PanicMoment
            {
                Index = index,
                Time = time,
                Kind = PanicMomentKind.Detected,
                Signal = signal,
            };

        private static PanicMoment Control(int index, float time) =>
            new PanicMoment
            {
                Index = index,
                Time = time,
                Kind = PanicMomentKind.Control,
            };

        private static List<PanicMoment> Select(List<PanicMoment> moments, int count) =>
            PanicReviewSelection.Select(moments, count, Spacing, new System.Random(1));

        [Test]
        public void 検知の場面と基準の場面が半々になる()
        {
            var moments = new List<PanicMoment>();
            for (int i = 0; i < 10; i++)
            {
                moments.Add(Detected(moments.Count + 1, i * 20f, "逃避"));
                moments.Add(Control(moments.Count + 1, i * 20f + 10f));
            }

            List<PanicMoment> selected = Select(moments, 6);

            Assert.That(selected.Count, Is.EqualTo(6));
            Assert.That(selected.Count(m => m.Kind == PanicMomentKind.Detected), Is.EqualTo(3));
            Assert.That(selected.Count(m => m.Kind == PanicMomentKind.Control), Is.EqualTo(3));
        }

        [Test]
        public void 演出の場面は必ず入り残りを検知と基準で半々にする()
        {
            var moments = new List<PanicMoment>();
            for (int i = 0; i < 10; i++)
            {
                moments.Add(Detected(moments.Count + 1, i * 30f, "逃避"));
                moments.Add(Control(moments.Count + 1, i * 30f + 10f));
            }
            moments.Add(
                new PanicMoment
                {
                    Index = moments.Count + 1,
                    Time = 95f,
                    Kind = PanicMomentKind.Stressor,
                }
            );
            moments.Add(
                new PanicMoment
                {
                    Index = moments.Count + 1,
                    Time = 205f,
                    Kind = PanicMomentKind.Stressor,
                }
            );

            List<PanicMoment> selected = Select(moments, 6);

            Assert.That(selected.Count, Is.EqualTo(6));
            Assert.That(selected.Count(m => m.Kind == PanicMomentKind.Stressor), Is.EqualTo(2));
            Assert.That(selected.Count(m => m.Kind == PanicMomentKind.Detected), Is.EqualTo(2));
            Assert.That(selected.Count(m => m.Kind == PanicMomentKind.Control), Is.EqualTo(2));
        }

        [Test]
        public void 片方が足りなければもう片方で埋める()
        {
            var moments = new List<PanicMoment>
            {
                Detected(1, 0f, "逃避"),
                Control(2, 10f),
                Control(3, 20f),
                Control(4, 30f),
                Control(5, 40f),
                Control(6, 50f),
            };

            List<PanicMoment> selected = Select(moments, 6);

            Assert.That(selected.Count, Is.EqualTo(6));
        }

        [Test]
        public void 検知の場面は指標が偏らない()
        {
            var moments = new List<PanicMoment>();
            for (int i = 0; i < 8; i++)
                moments.Add(Detected(moments.Count + 1, i * 10f, "逃避"));
            moments.Add(Detected(moments.Count + 1, 100f, "空間喪失"));
            moments.Add(Detected(moments.Count + 1, 120f, "ジッター"));

            List<PanicMoment> selected = Select(moments, 3);

            CollectionAssert.AreEquivalent(
                new[] { "逃避", "空間喪失", "ジッター" },
                selected.Select(m => m.Signal).ToArray()
            );
        }

        [Test]
        public void 選んだ場面どうしは録画が重ならないよう間を空ける()
        {
            var moments = new List<PanicMoment>();
            for (int i = 0; i < 20; i++)
                moments.Add(Detected(moments.Count + 1, i * 1f, "逃避"));

            List<PanicMoment> selected = Select(moments, 6);

            for (int i = 1; i < selected.Count; i++)
                Assert.That(
                    selected[i].Time - selected[i - 1].Time,
                    Is.GreaterThanOrEqualTo(Spacing)
                );
        }

        [Test]
        public void 見せる順は起きた順になる()
        {
            var moments = new List<PanicMoment>
            {
                Control(1, 40f),
                Detected(2, 10f, "逃避"),
                Control(3, 70f),
                Detected(4, 100f, "ジッター"),
            };

            List<PanicMoment> selected = Select(moments, 4);

            CollectionAssert.AreEqual(
                new[] { 10f, 40f, 70f, 100f },
                selected.Select(m => m.Time).ToArray()
            );
        }

        [Test]
        public void 指標ごとに検知の場面と出ていない基準の場面を比べて集計される()
        {
            var lines = new List<string>
            {
                "moment,time,kind,signal,active_signals,panic_score,question,answer",
                "1,10,検知,逃避,逃避,40,焦っていたか,焦っていた",
                "2,20,検知,逃避,逃避,40,焦っていたか,焦っていなかった",
                "3,30,基準,,逃避,30,焦っていたか,焦っていた",
                "4,40,基準,,,0,焦っていたか,焦っていなかった",
                "5,50,基準,,,0,焦っていたか,覚えていない",
                "1,10,検知,逃避,逃避,40,一番焦った場面,選んだ",
            };
            var analysis = new PanicLogAnalysis();

            PanicLogAnalyzer.AddReviewAnswers(
                analysis,
                new[] { PanicLogCsv.Parse("test_review.csv", lines) }
            );
            string report = PanicLogReportWriter.BuildReport(analysis);

            StringAssert.Contains(
                "「逃避」を検知した場面: 焦っていた 1 / 焦っていなかった 1 / 覚えていない・未回答 0 → 焦っていた割合 1 / 2（50%）",
                report
            );
            // 基準の場面のうち、逃避が出ていた3番は比べる相手から外れる
            StringAssert.Contains(
                "比べる相手：「逃避」が出ていない基準の場面: 焦っていた 0 / 焦っていなかった 1 / 覚えていない・未回答 1 → 焦っていた割合 0 / 1（0%）",
                report
            );
            StringAssert.Contains("検知の場面を選んだ: 1", report);
        }

        [Test]
        public void 以前の形式の答えは検知の場面として読む()
        {
            var lines = new List<string>
            {
                "moment,time,category,main_signal,description,recent_event,panic_score,image,answer",
                "1,10,逃げ腰,逃避,背を向けて,,70,,焦っていた",
            };
            var analysis = new PanicLogAnalysis();

            PanicLogAnalyzer.AddReviewAnswers(
                analysis,
                new[] { PanicLogCsv.Parse("old_review.csv", lines) }
            );

            PanicLogReviewAnswer answer = analysis.ReviewAnswers.Single();
            Assert.That(answer.Kind, Is.EqualTo("検知"));
            Assert.That(answer.Signal, Is.EqualTo("逃避"));
            Assert.That(answer.Question, Is.EqualTo(PanicLogReviewAnswer.QuestionPanicked));
        }
    }
}
