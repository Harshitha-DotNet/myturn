namespace MyTurn.Core;

/// <summary>
/// One doctor's queue on one day, and every rule about it. It knows nothing about
/// databases or the web, so each rule can be tested in a millisecond.
/// </summary>
public sealed class QueueDay
{
    /// <summary>Someone who missed their turn comes back after this many people.</summary>
    public const int ReturnAfter = 2;

    private readonly List<Ticket> _tickets = [];
    private readonly List<QueueEvent> _events = [];

    private QueueDay() { } // for EF Core

    public QueueDay(long doctorId, DateOnly date, string joinCode)
    {
        DoctorId = doctorId;
        Date = date;
        JoinCode = joinCode;
    }

    public long Id { get; private set; }
    public long DoctorId { get; private set; }
    public DateOnly Date { get; private set; }

    /// <summary>The code inside today's QR picture. A new day gets a new code, so an old photo stops working.</summary>
    public string JoinCode { get; private set; } = "";

    public int LastNumber { get; private set; }

    /// <summary>Goes up by one with every change. A phone ignores news that is older than what it already shows.</summary>
    public int Version { get; private set; }

    public DateTime? DelayedUntil { get; private set; }
    public string? DelayReason { get; private set; }
    public DateTime? ClosedAt { get; private set; }

    public IReadOnlyCollection<Ticket> Tickets => _tickets;
    public IReadOnlyCollection<QueueEvent> Events => _events;

    public bool IsOpen => ClosedAt is null;
    public Ticket? Current => _tickets.SingleOrDefault(t => t.Status == TicketStatus.Called);
    public IReadOnlyList<Ticket> Waiting => [.. _tickets.Where(t => t.Status == TicketStatus.Waiting).OrderBy(t => t.Position)];
    public Ticket? Find(int number) => _tickets.SingleOrDefault(t => t.Number == number);

    public (Ticket? Ticket, Problem? Problem) Join(string name, Guid requestId, string by, DateTime now)
    {
        // The phone lost its signal and asked again: give back the same ticket.
        if (_tickets.SingleOrDefault(t => t.RequestId == requestId) is { } same) return (same, null);
        if (!IsOpen) return (null, new("closed", "This queue is closed for today."));

        name = name.Trim();
        if (name.Length is 0 or > 60) return (null, new("name", "Enter a name of up to 60 letters."));

        var ticket = new Ticket(++LastNumber, name, requestId, now);
        _tickets.Add(ticket);
        Place(ticket, int.MaxValue);
        Log(now, by, "Joined", ticket.Number);
        return (ticket, null);
    }

    /// <summary>
    /// Finishes the person in the room and calls the next one. The caller says who they think is in the
    /// room. If that is out of date, someone else has just pressed the button and nothing changes.
    /// </summary>
    public Problem? CallNext(int? personInRoom, string by, DateTime now)
    {
        if (Current?.Number != personInRoom)
            return new("moved_on", "Someone else has just moved this queue on. This is the latest.");

        if (Current is { } current) Finish(current, by, now);
        if (Waiting.FirstOrDefault() is { } next)
        {
            next.Status = TicketStatus.Called;
            next.CalledAt = now;
            EndDelay();
            Log(now, by, "Called", next.Number);
        }
        Renumber();
        return null;
    }

    public Problem? Finish(int number, string by, DateTime now)
    {
        if (Current is not { } current || current.Number != number) return NotInRoom(number);
        Finish(current, by, now);
        return null;
    }

    public Problem? Missed(int number, string by, DateTime now)
    {
        if (Current is not { } current || current.Number != number) return NotInRoom(number);
        current.Status = TicketStatus.Missed;
        Log(now, by, "Missed", number);
        return null;
    }

    /// <summary>"I'm here": back into the queue, behind the next two people.</summary>
    public Problem? Return(int number, string by, DateTime now)
    {
        if (Find(number) is not { } ticket) return Unknown(number);
        if (ticket.Status == TicketStatus.Waiting) return null; // pressed twice
        if (ticket.Status != TicketStatus.Missed) return new("not_missed", $"Token {number} has not missed a turn.");
        if (!IsOpen) return new("closed", "This queue is closed for today.");
        ticket.CalledAt = null;
        Place(ticket, ReturnAfter);
        Log(now, by, "Came back", number);
        return null;
    }

    /// <summary>Ahead of everyone who is not urgent, behind anyone who already is. A reason is required.</summary>
    public Problem? MakeUrgent(int number, string reason, string by, DateTime now)
    {
        if (Find(number) is not { } ticket) return Unknown(number);
        if (ticket.Status != TicketStatus.Waiting) return new("not_waiting", $"Token {number} is not waiting.");
        if (string.IsNullOrWhiteSpace(reason)) return new("reason", "Write why this person goes first.");
        if (ticket.IsUrgent) return null;
        ticket.UrgentReason = reason.Trim();
        Place(ticket, Waiting.Count(t => t.IsUrgent && t != ticket));
        Log(now, by, "Marked urgent", number, ticket.UrgentReason);
        return null;
    }

    public Problem? Leave(int number, string by, DateTime now)
    {
        if (Find(number) is not { } ticket) return Unknown(number);
        if (ticket.Status is TicketStatus.Left) return null;
        if (ticket.Status is TicketStatus.Done) return new("done", $"Token {number} has already been seen.");
        ticket.Status = TicketStatus.Left;
        Renumber();
        Log(now, by, "Left", number);
        return null;
    }

    public Problem? Delay(int minutes, string reason, string by, DateTime now)
    {
        if (!IsOpen) return new("closed", "This queue is closed for today.");
        if (minutes is < 1 or > 240) return new("minutes", "Choose between 1 and 240 minutes.");
        DelayedUntil = now.AddMinutes(minutes);
        DelayReason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
        Log(now, by, "Delayed", null, $"{minutes} minutes. {DelayReason}".Trim());
        return null;
    }

    public void EndDelay() => (DelayedUntil, DelayReason) = (null, null);

    public void Close(string by, DateTime now)
    {
        if (!IsOpen) return;
        if (Current is { } current) Finish(current, by, now);
        foreach (var ticket in _tickets.Where(t => t.Status is TicketStatus.Waiting or TicketStatus.Missed))
            ticket.Status = TicketStatus.Left;
        Renumber();
        EndDelay();
        ClosedAt = now;
        Log(now, by, "Closed", null);
    }

    /// <summary>Called once for every change that is saved.</summary>
    public void NextVersion() => Version++;

    private void Finish(Ticket ticket, string by, DateTime now)
    {
        ticket.Status = TicketStatus.Done;
        ticket.FinishedAt = now;
        Log(now, by, "Finished", ticket.Number);
    }

    /// <summary>Puts a ticket at an index in the line and gives everyone their new position.</summary>
    private void Place(Ticket ticket, int index)
    {
        ticket.Status = TicketStatus.Waiting;
        var line = Waiting.Where(t => t != ticket).ToList();
        line.Insert(Math.Min(index, line.Count), ticket);
        for (var i = 0; i < line.Count; i++) line[i].Position = i + 1;
    }

    private void Renumber()
    {
        var line = Waiting;
        for (var i = 0; i < line.Count; i++) line[i].Position = i + 1;
        foreach (var ticket in _tickets.Where(t => t.Status != TicketStatus.Waiting)) ticket.Position = 0;
    }

    private void Log(DateTime at, string by, string what, int? number, string? note = null) =>
        _events.Add(new(at, by, what, number, note));

    private static Problem NotInRoom(int number) => new("moved_on", $"Token {number} is not in the room any more. This is the latest.");
    private static Problem Unknown(int number) => new("unknown", $"There is no token {number} in this queue.");
}
