using MyTurn.Api.Ask;
using MyTurn.Api.Data;
using MyTurn.Api.Live;
using MyTurn.Core;

namespace MyTurn.Api.Endpoints;

public sealed record JoinRequest(string Name, Guid RequestId);
public sealed record QuestionRequest(string Question);
public sealed record MyTicket(Guid Secret, int Number, string Name, TicketStatus Status, Board Board);

/// <summary>Everything a patient's phone uses. There is no login: the secret in the link is the key to one ticket.</summary>
public static class PatientEndpoints
{
    public static void MapPatients(this IEndpointRouteBuilder api)
    {
        api.MapGet("/boards/{code}", async (string code, QueueStore store, CancellationToken ct) =>
            await store.FindByCodeAsync(code, ct) is { } queue ? Results.Ok(await store.BoardAsync(queue, ct)) : NotFound());

        api.MapPost("/boards/{code}/join", async (string code, JoinRequest request, QueueStore store, CancellationToken ct) =>
        {
            if (await store.FindByCodeAsync(code, ct) is not { } found) return NotFound();
            Ticket? ticket = null;
            var (queue, problem) = await store.ChangeAsync(found.Id, (q, now) =>
            {
                (ticket, var no) = q.Join(request.Name, request.RequestId, "Phone", now);
                return no;
            }, ct);
            return problem?.ToResult() ?? Results.Ok(await ToMine(store, queue!, ticket!, ct));
        }).RequireRateLimiting("join");

        var mine = api.MapGroup("/tickets/{secret:guid}");

        mine.MapGet("/", async (Guid secret, QueueStore store, CancellationToken ct) =>
            await store.FindBySecretAsync(secret, ct) is { } queue ? Results.Ok(await ToMine(store, queue, Find(queue, secret), ct)) : NotFound());

        mine.MapPost("/return", (Guid secret, QueueStore store, CancellationToken ct) =>
            Change(secret, store, (q, number, now) => q.Return(number, "Phone", now), ct));

        mine.MapPost("/leave", (Guid secret, QueueStore store, CancellationToken ct) =>
            Change(secret, store, (q, number, now) => q.Leave(number, "Phone", now), ct));

        api.MapPost("/ask", async (QuestionRequest request, Embedder embedder, ClinicSearch search, CancellationToken ct) =>
        {
            if (!embedder.IsReady) return Results.Problem(title: "Questions are switched off. Please ask reception.", statusCode: 503);
            if (Clean(request.Question) is not { } question) return BadQuestion();
            // A plain rule comes first. A person's safety must not depend on how similar two lists of numbers are.
            if (HealthWords.In(question)) return Results.Ok(new { health = true, note = (NoteMatch?)null });
            return Results.Ok(new { health = false, note = await search.AnswerAsync(question, ct) });
        }).RequireRateLimiting("ask");

        // The "How it works" page: the same steps as /ask, with everything in between made visible.
        api.MapPost("/ask/explain", async (QuestionRequest request, Embedder embedder, ClinicSearch search, CancellationToken ct) =>
        {
            if (!embedder.IsReady) return Results.Problem(title: "The model is not installed.", statusCode: 503);
            if (Clean(request.Question) is not { } question) return BadQuestion();
            var numbers = embedder.Embed(question);
            var matches = await search.NearestAsync(numbers, 50, ct);
            return Results.Ok(new
            {
                pieces = embedder.Cut(question),
                numbers,
                matches,
                minimum = search.MinimumSimilarity,
                health = HealthWords.In(question),
                prompt = search.RagPrompt(question, matches.Take(3)),
            });
        }).RequireRateLimiting("ask");
    }

    private static async Task<IResult> Change(Guid secret, QueueStore store, Func<QueueDay, int, DateTime, Problem?> change, CancellationToken ct)
    {
        if (await store.FindBySecretAsync(secret, ct) is not { } found) return NotFound();
        var number = Find(found, secret).Number;
        var (queue, problem) = await store.ChangeAsync(found.Id, (q, now) => change(q, number, now), ct);
        return problem?.ToResult() ?? Results.Ok(await ToMine(store, queue!, queue!.Find(number)!, ct));
    }

    private static Ticket Find(QueueDay queue, Guid secret) => queue.Tickets.Single(t => t.Secret == secret);

    private static async Task<MyTicket> ToMine(QueueStore store, QueueDay queue, Ticket ticket, CancellationToken ct) =>
        new(ticket.Secret, ticket.Number, ticket.Name, ticket.Status, await store.BoardAsync(queue, ct));

    private static string? Clean(string? question) => question?.Trim() is { Length: >= 2 and <= 300 } text ? text : null;
    private static IResult BadQuestion() => Results.Problem(title: "Write a question of up to 300 letters.", statusCode: 400);
    private static IResult NotFound() => Results.Problem(title: "This link does not work any more.", statusCode: 404);
}
