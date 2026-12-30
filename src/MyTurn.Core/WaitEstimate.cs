namespace MyTurn.Core;

/// <summary>"About 50 to 70 minutes."</summary>
public readonly record struct WaitRange(int Low, int High);

/// <summary>
/// Works out how long each person will wait from how long today's visits are really taking.
/// This is school statistics (an average and a spread), not AI.
/// </summary>
public static class WaitEstimate
{
    /// <summary>The doctor's usual pace counts as this many visits, so one odd first visit does not decide everything.</summary>
    private const int UsualPaceWeight = 3;

    /// <summary>Only recent visits count, because the pace changes during the day.</summary>
    private const int RecentVisits = 12;

    /// <summary>A longer visit is counted as this long: somebody probably forgot to press "Finish".</summary>
    private const double LongestVisit = 45;

    /// <summary>About 8 out of 10 real waits should fall inside the range.</summary>
    private const double Spread = 1.28;

    public static IReadOnlyList<WaitRange> ForEveryoneWaiting(QueueDay queue, double usualMinutes, DateTime now)
    {
        var visits = queue.Tickets
            .Where(t => t is { Status: TicketStatus.Done, CalledAt: not null, FinishedAt: not null })
            .OrderByDescending(t => t.FinishedAt)
            .Take(RecentVisits)
            .Select(t => Math.Min((t.FinishedAt!.Value - t.CalledAt!.Value).TotalMinutes, LongestVisit))
            .ToList();

        var count = visits.Count + UsualPaceWeight;
        var average = (visits.Sum() + usualMinutes * UsualPaceWeight) / count;
        var usualSpread = usualMinutes / 2;
        var variance = (visits.Sum(v => (v - average) * (v - average)) + usualSpread * usualSpread * UsualPaceWeight) / count;

        var delay = queue.DelayedUntil is { } until ? Math.Max(0, (until - now).TotalMinutes) : 0;
        var inRoom = queue.Current is { CalledAt: { } calledAt }
            // Someone who has been inside for longer than the average is not finished "now".
            ? Math.Max(average - (now - calledAt).TotalMinutes, average / 4)
            : 0;

        return [.. queue.Waiting.Select((_, ahead) =>
        {
            var expected = delay + inRoom + ahead * average;
            // Uncertainty grows with the square root of the number of visits, because long and short ones cancel out.
            // The second part is there because the average itself is only a guess from a few visits.
            var visitsLeft = ahead + (inRoom > 0 ? 1 : 0);
            var spread = Spread * Math.Sqrt(visitsLeft * variance + visitsLeft * visitsLeft * variance / count);
            return new WaitRange(RoundDown(expected - spread), Math.Max(5, RoundUp(expected + spread)));
        })];
    }

    private static int RoundDown(double minutes) => (int)Math.Max(0, Math.Floor(minutes / 5) * 5);
    private static int RoundUp(double minutes) => (int)Math.Ceiling(minutes / 5) * 5;
}
