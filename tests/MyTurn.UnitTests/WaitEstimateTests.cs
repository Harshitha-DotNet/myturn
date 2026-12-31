using MyTurn.Core;
using MyTurn.Tests;

namespace MyTurn.UnitTests;

public class WaitEstimateTests
{
    private static readonly DateTime Nine = new(2026, 12, 30, 9, 0, 0, DateTimeKind.Utc);

    private static QueueDay With(int people)
    {
        var queue = new QueueDay(1, new(2026, 12, 30), "demo");
        for (var i = 0; i < people; i++) queue.Join("Someone", Guid.NewGuid(), "test", Nine);
        return queue;
    }

    [Fact]
    public void The_first_person_in_an_empty_clinic_does_not_wait() =>
        WaitEstimate.ForEveryoneWaiting(With(1), 10, Nine)[0].ShouldBe(new WaitRange(0, 5));

    [Fact]
    public void A_delay_moves_everyone()
    {
        var queue = With(3);
        var before = WaitEstimate.ForEveryoneWaiting(queue, 10, Nine);
        queue.Delay(20, "Emergency", "desk", Nine);
        var after = WaitEstimate.ForEveryoneWaiting(queue, 10, Nine);
        for (var i = 0; i < 3; i++) (after[i].High - before[i].High).ShouldBeInRange(15, 20);
    }

    [Fact]
    public void Slow_visits_make_the_estimate_longer()
    {
        var queue = With(10);
        var before = WaitEstimate.ForEveryoneWaiting(queue, 10, Nine)[^1];
        var now = Nine;
        queue.CallNext("desk", now);
        for (var i = 1; i <= 5; i++)
        {
            queue.Finish(i, "dr", now = now.AddMinutes(20));
            queue.CallNext("desk", now);
        }
        // Four people are still ahead of the last one. At the usual pace that is 40 minutes.
        WaitEstimate.ForEveryoneWaiting(queue, 10, now)[^1].High.ShouldBeGreaterThan(60);
        before.High.ShouldBeGreaterThan(90);
    }

    /// <summary>
    /// 2,000 invented clinic days. The doctor's real pace is different each day, and visits vary a lot.
    /// Every person's estimate is compared with how long they then really waited.
    /// </summary>
    [Fact]
    public void Real_waits_fall_inside_the_range_about_eight_times_in_ten()
    {
        const double usual = 10;
        var random = new Random(7);
        int inside = 0, total = 0;
        double ourError = 0, simpleError = 0, width = 0;

        for (var day = 0; day < 2000; day++)
        {
            var pace = usual * (0.7 + random.NextDouble() * 1.0); // 7 to 17 minutes
            var queue = With(25);
            var now = Nine;
            var calledAt = new Dictionary<int, DateTime>();
            var asked = new List<(int Number, DateTime At, WaitRange Range, int Ahead)>();

            while (queue.CallNext("desk", now) is null)
            {
                var current = queue.Current!;
                calledAt[current.Number] = now;
                if (current.Number is 5 or 10 or 15)
                {
                    var ranges = WaitEstimate.ForEveryoneWaiting(queue, usual, now);
                    asked.AddRange(queue.Waiting.Select((t, i) => (t.Number, now, ranges[i], i)));
                }
                now = now.AddMinutes(Visit(random, pace));
                queue.Finish(current.Number, "dr", now);
            }

            foreach (var (number, at, range, ahead) in asked)
            {
                var real = (calledAt[number] - at).TotalMinutes;
                total++;
                if (real >= range.Low && real <= range.High) inside++;
                ourError += Math.Abs(real - (range.Low + range.High) / 2.0);
                simpleError += Math.Abs(real - (ahead + 1) * usual);
                width += range.High - range.Low;
            }
        }

        var share = (double)inside / total;
        Evidence.Write("wait-estimate.md", $"""
            # Waiting time score

            2,000 invented clinic days with 25 patients each. The doctor's real pace was between 7 and 17 minutes a visit, but the app was told "usually 10". Estimates were taken after 5, 10 and 15 calls and compared with the real wait.

            | Measure | Value |
            |---|---|
            | Estimates checked | {total:N0} |
            | **Real wait was inside the range shown** | **{share:P0}** |
            | Average width of the range | {width / total:F0} minutes |
            | Average error, middle of our range | {ourError / total:F1} minutes |
            | Average error of "people ahead x 10 minutes" | {simpleError / total:F1} minutes |

            These days are invented. A real clinic would score differently, and would need its own check.

            Written by `Real_waits_fall_inside_the_range_about_eight_times_in_ten`.

            """);
        share.ShouldBeInRange(0.75, 0.95);
        ourError.ShouldBeLessThan(simpleError * 0.75);
    }

    /// <summary>Many short visits and a few long ones, with the given average.</summary>
    private static double Visit(Random random, double average)
    {
        const double sigma = 0.5;
        var normal = Math.Sqrt(-2 * Math.Log(1 - random.NextDouble())) * Math.Cos(2 * Math.PI * random.NextDouble());
        return average * Math.Exp(sigma * normal - sigma * sigma / 2);
    }
}
