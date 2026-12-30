using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using MyTurn.Api.Live;
using MyTurn.Core;

namespace MyTurn.Api.Data;

/// <summary>The only place that changes a queue.</summary>
public sealed class QueueStore(MyTurnDb db, Clinic clinic, BoardSender boards)
{
    /// <summary>
    /// Changes one queue, one change at a time. The first statement locks the queue's row, so when two
    /// receptionists press a button together, the second waits a few milliseconds and then sees what the
    /// first one did. Queues of different doctors do not wait for each other.
    /// </summary>
    public async Task<(QueueDay? Queue, Problem? Problem)> ChangeAsync(long queueId, Func<QueueDay, DateTime, Problem?> change, CancellationToken ct = default)
    {
        var strategy = db.Database.CreateExecutionStrategy();
        var (queue, problem) = await strategy.ExecuteAsync(async () =>
        {
            db.ChangeTracker.Clear();
            await using var transaction = await db.Database.BeginTransactionAsync(ct);

            var locked = await db.Queues.FromSql($"SELECT * FROM Queues WITH (UPDLOCK, ROWLOCK) WHERE Id = {queueId}").SingleOrDefaultAsync(ct);
            if (locked is null) return (null, new Problem("unknown", "This queue does not exist."));
            await db.Tickets.Where(t => t.QueueDayId == queueId).LoadAsync(ct);

            if (change(locked, clinic.Now) is { } no) return (locked, no);

            locked.NextVersion();
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
            return ((QueueDay?)locked, (Problem?)null);
        });

        // Only after the commit: a phone must never show something that was then undone.
        if (queue is not null && problem is null) await boards.SendAsync(await BoardAsync(queue, ct));
        return (queue, problem);
    }

    public Task<QueueDay?> FindAsync(long id, CancellationToken ct = default) => Read().SingleOrDefaultAsync(q => q.Id == id, ct);

    public Task<QueueDay?> FindByCodeAsync(string code, CancellationToken ct = default) => Read().SingleOrDefaultAsync(q => q.JoinCode == code, ct);

    public Task<QueueDay?> FindBySecretAsync(Guid secret, CancellationToken ct = default) =>
        Read().SingleOrDefaultAsync(q => q.Tickets.Any(t => t.Secret == secret), ct);

    public async Task<Board> BoardAsync(QueueDay queue, CancellationToken ct = default) =>
        Board.From(queue, await db.Doctors.AsNoTracking().SingleAsync(d => d.Id == queue.DoctorId, ct), clinic.Name, clinic.Now);

    /// <summary>Opens today's queue for a doctor, or returns the one that is already open.</summary>
    public async Task<QueueDay> OpenTodayAsync(long doctorId, CancellationToken ct = default)
    {
        var today = clinic.Today;
        if (await db.Queues.AsNoTracking().SingleOrDefaultAsync(q => q.DoctorId == doctorId && q.Date == today, ct) is { } existing) return existing;
        var queue = new QueueDay(doctorId, today, NewJoinCode());
        db.Queues.Add(queue);
        try
        {
            await db.SaveChangesAsync(ct);
            return queue;
        }
        catch (DbUpdateException)
        {
            // Two people opened it together. The unique index kept one, so use that one.
            db.ChangeTracker.Clear();
            return await db.Queues.AsNoTracking().SingleAsync(q => q.DoctorId == doctorId && q.Date == today, ct);
        }
    }

    private IQueryable<QueueDay> Read() => db.Queues.AsNoTracking().Include(q => q.Tickets);

    /// <summary>Ten letters without look-alikes such as 0 and o. Too many combinations to guess.</summary>
    internal static string NewJoinCode() => RandomNumberGenerator.GetString("abcdefghjkmnpqrstuvwxyz23456789", 10);
}
