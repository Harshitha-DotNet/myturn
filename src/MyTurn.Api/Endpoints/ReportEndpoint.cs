using Microsoft.EntityFrameworkCore;
using MyTurn.Api.Data;

namespace MyTurn.Api.Endpoints;

public sealed record DayRow(DateOnly Date, int Seen, int Missed, int GaveUp, double? AverageWait, double? AverageVisit);
public sealed record HourRow(int Hour, int Joined, double? AverageWait);

/// <summary>The last seven days. SQL Server does the counting, because it is good at it and only a few rows travel.</summary>
public static class ReportEndpoint
{
    public static void MapReport(this IEndpointRouteBuilder api) => api.MapGet("/report", async (MyTurnDb db, Clinic clinic, CancellationToken ct) =>
    {
        var from = clinic.Today.AddDays(-6);

        var days = await db.Database.SqlQuery<DayRow>($"""
            SELECT q.Date,
                   COUNT(CASE WHEN t.Status = 2 THEN 1 END) AS Seen,
                   (SELECT COUNT(*) FROM Events e JOIN Queues q2 ON q2.Id = e.QueueDayId WHERE q2.Date = q.Date AND e.What = 'Missed') AS Missed,
                   COUNT(CASE WHEN t.Status = 4 THEN 1 END) AS GaveUp,
                   AVG(CASE WHEN t.Status = 2 THEN DATEDIFF(SECOND, t.JoinedAt, t.CalledAt) / 60e0 END) AS AverageWait,
                   AVG(CASE WHEN t.Status = 2 THEN DATEDIFF(SECOND, t.CalledAt, t.FinishedAt) / 60e0 END) AS AverageVisit
            FROM Queues q JOIN Tickets t ON t.QueueDayId = q.Id
            WHERE q.Date >= {from}
            GROUP BY q.Date
            """).OrderBy(d => d.Date).ToListAsync(ct);

        var hours = await db.Database.SqlQuery<HourRow>($"""
            SELECT local.Hour, COUNT(*) AS Joined,
                   AVG(CASE WHEN t.Status = 2 THEN DATEDIFF(SECOND, t.JoinedAt, t.CalledAt) / 60e0 END) AS AverageWait
            FROM Queues q JOIN Tickets t ON t.QueueDayId = q.Id
            CROSS APPLY (SELECT DATEPART(HOUR, t.JoinedAt AT TIME ZONE 'UTC' AT TIME ZONE {clinic.SqlTimeZone}) AS Hour) AS local
            WHERE q.Date >= {from}
            GROUP BY local.Hour
            """).OrderBy(h => h.Hour).ToListAsync(ct);

        return new { days, hours };
    }).RequireAuthorization(Http.StaffPolicy);
}
