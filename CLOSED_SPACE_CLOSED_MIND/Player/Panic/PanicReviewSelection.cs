using System.Collections.Generic;
using System.Linq;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 1戦の振り返りで見せる場面を選ぶ。
    ///   - 焦らせる演出の最中の場面は、先に全部入れる（演出の最中の行動を本人の答えと照らし合わせるため）。
    ///   - 残りは、検知の場面と基準の場面を半々にする（検知した場面と、そうでない場面で答えの割合を比べるため）。
    ///     片方が足りなければ、もう片方で埋める。
    ///   - 検知の場面は、指標が偏らないよう指標ごとに順番に1つずつ選ぶ。
    ///   - 前後の録画が重ならないよう、選んだ場面どうしは一定の時間を空ける。
    ///   - 見せる順は起きた順にする（遊んだ流れに沿っている方が思い出しやすいため）。
    /// 乱数は呼ぶ側が渡すので、テストでは結果を固定できる。
    /// </summary>
    public static class PanicReviewSelection
    {
        public static List<PanicMoment> Select(
            IReadOnlyList<PanicMoment> moments,
            int count,
            float minSpacingSeconds,
            System.Random random
        )
        {
            List<PanicMoment> detected = InterleaveBySignal(
                moments.Where(m => m.Kind == PanicMomentKind.Detected),
                random
            );
            List<PanicMoment> control = Shuffle(
                moments.Where(m => m.Kind == PanicMomentKind.Control),
                random
            );

            var selected = new List<PanicMoment>();
            Take(
                moments.Where(m => m.Kind == PanicMomentKind.Stressor).ToList(),
                count,
                selected,
                minSpacingSeconds
            );

            int remaining = count - selected.Count;
            int detectedTarget = (remaining + 1) / 2;
            Take(detected, detectedTarget, selected, minSpacingSeconds);
            Take(control, count - selected.Count, selected, minSpacingSeconds);
            // 足りない分を、余っている方で埋める
            Take(detected, count - selected.Count, selected, minSpacingSeconds);

            return selected.OrderBy(m => m.Time).ToList();
        }

        // 指標ごとに無作為に並べ、指標を順番に回して1つずつ取り出した並びにする
        private static List<PanicMoment> InterleaveBySignal(
            IEnumerable<PanicMoment> detected,
            System.Random random
        )
        {
            List<Queue<PanicMoment>> bySignal = Shuffle(
                    detected
                        .GroupBy(m => m.Signal)
                        .Select(g => new Queue<PanicMoment>(Shuffle(g, random))),
                    random
                )
                .ToList();

            var result = new List<PanicMoment>();
            while (bySignal.Any(q => q.Count > 0))
            {
                foreach (Queue<PanicMoment> queue in bySignal)
                {
                    if (queue.Count > 0)
                        result.Add(queue.Dequeue());
                }
            }
            return result;
        }

        // 候補を前から順に見て、選んだ場面と近すぎないものを needed 個まで選ぶ（選んだものは候補から外す）
        private static void Take(
            List<PanicMoment> candidates,
            int needed,
            List<PanicMoment> selected,
            float minSpacingSeconds
        )
        {
            for (int i = 0; i < candidates.Count && needed > 0; )
            {
                PanicMoment candidate = candidates[i];
                bool isTooClose = selected.Any(s =>
                    System.Math.Abs(s.Time - candidate.Time) < minSpacingSeconds
                );
                if (isTooClose)
                {
                    i++;
                    continue;
                }

                selected.Add(candidate);
                candidates.RemoveAt(i);
                needed--;
            }
        }

        private static List<T> Shuffle<T>(IEnumerable<T> items, System.Random random)
        {
            List<T> list = items.ToList();
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = random.Next(i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
            return list;
        }
    }
}
