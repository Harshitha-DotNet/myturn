using Microsoft.EntityFrameworkCore;
using MyTurn.Api.Data;

namespace MyTurn.Api;

/// <summary>Every hour: closes queues from earlier days and erases the names in them. The report only needs numbers.</summary>
public sealed class NightlyTidy(IServiceScopeFactory scopes, ILogger<NightlyTidy> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stop)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromHours(1));
        do
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                await TidyAsync(scope.ServiceProvider, stop);
            }
            catch (Exception e) when (!stop.IsCancellationRequested)
            {
                log.LogError(e, "Tidying failed. It runs again in an hour.");
            }
        }
        while (await timer.WaitForNextTickAsync(stop));
    }

    public static async Task TidyAsync(IServiceProvider services, CancellationToken ct = default)
    {
        var db = services.GetRequiredService<MyTurnDb>();
        var store = services.GetRequiredService<QueueStore>();
        var today = services.GetRequiredService<Clinic>().Today;

        foreach (var id in await db.Queues.Where(q => q.Date < today && q.ClosedAt == null).Select(q => q.Id).ToListAsync(ct))
            await store.ChangeAsync(id, (q, now) => { q.Close("Night", now); return null; }, ct);

        var old = db.Queues.Where(q => q.Date < today).Select(q => q.Id);
        await db.Tickets.Where(t => old.Contains(t.QueueDayId) && t.Name != "")
            .ExecuteUpdateAsync(set => set.SetProperty(t => t.Name, "").SetProperty(t => t.UrgentReason, (string?)null), ct);
        await db.Events.Where(e => old.Contains(e.QueueDayId) && e.What == "Marked urgent" && e.Note != null)
            .ExecuteUpdateAsync(set => set.SetProperty(e => e.Note, (string?)null), ct);
    }
}
