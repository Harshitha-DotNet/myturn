namespace MyTurn.Core;

public enum TicketStatus { Waiting = 0, Called = 1, Done = 2, Missed = 3, Left = 4 }

/// <summary>One person's place in one queue. Only <see cref="QueueDay"/> can change it.</summary>
public sealed class Ticket
{
    private Ticket() { } // for EF Core

    internal Ticket(int number, string name, Guid requestId, DateTime now)
    {
        Number = number;
        Name = name;
        RequestId = requestId;
        JoinedAt = now;
    }

    public long Id { get; private set; }
    public long QueueDayId { get; private set; }

    /// <summary>The unguessable part of the patient's own link. Whoever has it can see this ticket.</summary>
    public Guid Secret { get; private set; } = Guid.NewGuid();

    /// <summary>Chosen by the phone. Sending the same one again returns the same ticket, not a second one.</summary>
    public Guid RequestId { get; private set; }

    /// <summary>What everyone sees, for example 24.</summary>
    public int Number { get; private set; }

    /// <summary>Erased the next day.</summary>
    public string Name { get; private set; } = "";

    public TicketStatus Status { get; internal set; }

    /// <summary>1 is next. 0 when not waiting.</summary>
    public int Position { get; internal set; }

    public string? UrgentReason { get; internal set; }
    public DateTime JoinedAt { get; private set; }
    public DateTime? CalledAt { get; internal set; }
    public DateTime? FinishedAt { get; internal set; }

    public bool IsUrgent => UrgentReason is not null;
}

/// <summary>A line in the history: who did what to which token, and why.</summary>
public sealed class QueueEvent
{
    private QueueEvent() { }
    internal QueueEvent(DateTime at, string by, string what, int? number, string? note) =>
        (At, By, What, Number, Note) = (at, by, what, number, note);

    public long Id { get; private set; }
    public long QueueDayId { get; private set; }
    public DateTime At { get; private set; }
    public string By { get; private set; } = "";
    public string What { get; private set; } = "";
    public int? Number { get; private set; }
    public string? Note { get; private set; }
}
