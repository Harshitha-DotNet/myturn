using Microsoft.AspNetCore.SignalR;
using MyTurn.Api.Data;
using MyTurn.Core;

namespace MyTurn.Api.Live;

/// <summary>One token in the line, with the wait to show for it.</summary>
public sealed record BoardPlace(int Number, int Low, int High);

/// <summary>
/// What every phone and the waiting room screen receive. The same message goes to everyone, and each phone
/// finds its own number in it. It holds numbers only: no names, and not who is urgent.
/// </summary>
public sealed record Board(
    string JoinCode, int Version, string Clinic, string Doctor, string Speciality, string Room, bool Open,
    int? NowServing, IReadOnlyList<BoardPlace> Waiting, DateTime? DelayedUntil, string? DelayReason)
{
    public static Board From(QueueDay queue, Doctor doctor, string clinic, DateTime now) => new(
        queue.JoinCode, queue.Version, clinic, doctor.Name, doctor.Speciality, doctor.Room, queue.IsOpen,
        queue.Current?.Number,
        [.. queue.Waiting.Zip(WaitEstimate.ForEveryoneWaiting(queue, doctor.UsualMinutes, now), (t, wait) => new BoardPlace(t.Number, wait.Low, wait.High))],
        queue.DelayedUntil > now ? queue.DelayedUntil : null,
        queue.DelayedUntil > now ? queue.DelayReason : null);
}

/// <summary>Phones, screens and desks connect here and say which queue they want to watch.</summary>
public sealed class BoardHub(QueueStore store) : Hub
{
    /// <summary>Returns the board as it is now, so a phone that was offline is right again immediately.</summary>
    public async Task<Board?> Watch(string joinCode)
    {
        // Join the group first. The other way round, a change in between would be missed.
        await Groups.AddToGroupAsync(Context.ConnectionId, joinCode, Context.ConnectionAborted);
        var queue = await store.FindByCodeAsync(joinCode, Context.ConnectionAborted);
        return queue is null ? null : await store.BoardAsync(queue, Context.ConnectionAborted);
    }
}

public sealed class BoardSender(IHubContext<BoardHub> hub, ILogger<BoardSender> log)
{
    public async Task SendAsync(Board board)
    {
        try
        {
            await hub.Clients.Group(board.JoinCode).SendAsync("board", board);
        }
        catch (Exception e)
        {
            // The change is saved. Phones also ask every 30 seconds, so they will still catch up.
            log.LogWarning(e, "Could not send the board of {Code}", board.JoinCode);
        }
    }
}
