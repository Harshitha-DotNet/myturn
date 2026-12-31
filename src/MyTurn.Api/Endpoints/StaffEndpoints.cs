using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using MyTurn.Api.Ask;
using MyTurn.Api.Data;
using MyTurn.Core;

namespace MyTurn.Api.Endpoints;

public sealed record ReasonRequest(string Reason);
public sealed record DelayRequest(int Minutes, string? Reason);
public sealed record NoteRequest(string Title, string Text);

public static class StaffEndpoints
{
    public static void MapStaff(this IEndpointRouteBuilder api)
    {
        var staff = api.MapGroup("").RequireAuthorization(Http.StaffPolicy);

        staff.MapGet("/doctors", async (MyTurnDb db, Clinic clinic, ClaimsPrincipal user, CancellationToken ct) =>
        {
            var today = clinic.Today;
            var all = await db.Doctors.AsNoTracking().OrderBy(d => d.Name)
                .Select(d => new { d.Id, d.Name, d.Speciality, d.Room, Queue = db.Queues.Where(q => q.DoctorId == d.Id && q.Date == today).Select(q => new { q.Id, q.JoinCode }).FirstOrDefault() })
                .ToListAsync(ct);
            return all.Where(d => user.MayRun(d.Id)).Select(d => new { d.Id, d.Name, d.Speciality, d.Room, QueueId = d.Queue?.Id, d.Queue?.JoinCode });
        });

        staff.MapPost("/doctors/{id:long}/open", async (long id, QueueStore store, ClaimsPrincipal user, CancellationToken ct) =>
            user.MayRun(id) ? Results.Ok(new { queueId = (await store.OpenTodayAsync(id, ct)).Id }) : Results.Forbid());

        var queue = staff.MapGroup("/queues/{id:long}");

        queue.MapGet("/", async (long id, QueueStore store, ClaimsPrincipal user, CancellationToken ct) =>
        {
            if (await store.FindAsync(id, ct) is not { } q) return Results.NotFound();
            if (!user.MayRun(q.DoctorId)) return Results.Forbid();
            return Results.Ok(await ToDesk(store, q, ct));
        });

        // Every button has one owner. The doctor says when a visit is finished...
        queue.MapPost("/tickets/{number:int}/finish", (long id, int number, Change change) => change.RunAsync(id, (q, by, now) => q.Finish(number, by, now))).RequireAuthorization(Http.DoctorPolicy);

        // ...and reception runs the line.
        var line = queue.MapGroup("").RequireAuthorization(Http.ReceptionPolicy);
        line.MapPost("/next", (long id, Change change) => change.RunAsync(id, (q, by, now) => q.CallNext(by, now)));
        line.MapPost("/people", (long id, JoinRequest r, Change change) => change.RunAsync(id, (q, by, now) => q.Join(r.Name, r.RequestId, by, now).Problem));
        line.MapPost("/tickets/{number:int}/missed", (long id, int number, Change change) => change.RunAsync(id, (q, by, now) => q.Missed(number, by, now)));
        line.MapPost("/tickets/{number:int}/return", (long id, int number, Change change) => change.RunAsync(id, (q, by, now) => q.Return(number, by, now)));
        line.MapPost("/tickets/{number:int}/leave", (long id, int number, Change change) => change.RunAsync(id, (q, by, now) => q.Leave(number, by, now)));
        line.MapPost("/tickets/{number:int}/urgent", (long id, int number, ReasonRequest r, Change change) => change.RunAsync(id, (q, by, now) => q.MakeUrgent(number, r.Reason, by, now)));
        line.MapPost("/close", (long id, Change change) => change.RunAsync(id, (q, by, now) => { q.Close(by, now); return null; }));

        // Either of them may be the first to know about a delay.
        queue.MapPost("/delay", (long id, DelayRequest r, Change change) => change.RunAsync(id, (q, by, now) => q.Delay(r.Minutes, r.Reason ?? "", by, now)));
        queue.MapDelete("/delay", (long id, Change change) => change.RunAsync(id, (q, _, _) => { q.EndDelay(); return null; }));

        MapNotes(api.MapGroup("/notes").RequireAuthorization(Http.ReceptionPolicy));
    }

    /// <summary>The same steps for every button: find the queue, check the person, change it, return the new desk.</summary>
    public sealed class Change(QueueStore store, IHttpContextAccessor http)
    {
        public async Task<IResult> RunAsync(long id, Func<QueueDay, string, DateTime, Problem?> change)
        {
            var user = http.HttpContext!.User;
            var ct = http.HttpContext.RequestAborted;
            var (queue, problem) = await store.ChangeAsync(id, (q, now) =>
                user.MayRun(q.DoctorId) ? change(q, user.NameOf(), now) : new Problem("not_yours", "This is another doctor's queue."), ct);
            if (problem?.Code == "not_yours") return Results.Forbid();
            return problem?.ToResult() ?? Results.Ok(await ToDesk(store, queue!, ct));
        }
    }

    private static async Task<object> ToDesk(QueueStore store, QueueDay q, CancellationToken ct) => new
    {
        q.Id,
        board = await store.BoardAsync(q, ct),
        people = q.Tickets
            .Where(t => t.Status is TicketStatus.Waiting or TicketStatus.Called or TicketStatus.Missed)
            .OrderBy(t => t.Position).ThenBy(t => t.Number)
            .Select(t => new { t.Number, t.Name, t.Status, t.UrgentReason, t.JoinedAt, t.CalledAt }),
        seen = q.Tickets.Count(t => t.Status == TicketStatus.Done),
    };

    private static void MapNotes(RouteGroupBuilder notes)
    {
        notes.MapGet("/", (MyTurnDb db, CancellationToken ct) => db.Notes.OrderBy(n => n.Title).Select(n => new { n.Id, n.Title, n.Text }).ToListAsync(ct));

        notes.MapPost("/", (NoteRequest r, MyTurnDb db, ClinicSearch search, CancellationToken ct) =>
            SaveAsync(db.Notes.Add(new() { Title = "", Text = "" }).Entity, r, db, search, ct));

        notes.MapPut("/{id:long}", async (long id, NoteRequest r, MyTurnDb db, ClinicSearch search, CancellationToken ct) =>
            await db.Notes.FindAsync([id], ct) is { } note ? await SaveAsync(note, r, db, search, ct) : Results.NotFound());

        notes.MapDelete("/{id:long}", async (long id, MyTurnDb db, CancellationToken ct) =>
        {
            await db.Notes.Where(n => n.Id == id).ExecuteDeleteAsync(ct);
            return Results.NoContent();
        });
    }

    private static async Task<IResult> SaveAsync(ClinicNote note, NoteRequest r, MyTurnDb db, ClinicSearch search, CancellationToken ct)
    {
        var (title, text) = (r.Title.Trim(), r.Text.Trim());
        if (title.Length is 0 or > 100 || text.Length is 0 or > 1000)
            return Results.Problem(title: "Write a title (up to 100 letters) and a text (up to 1,000).", statusCode: 400);
        (note.Title, note.Text) = (title, text);
        search.Index(note); // new words, new numbers
        await db.SaveChangesAsync(ct);
        return Results.Ok(new { note.Id, note.Title, note.Text });
    }
}
