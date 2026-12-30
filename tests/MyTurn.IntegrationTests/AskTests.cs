using Microsoft.AspNetCore.Hosting;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using MyTurn.Api.Ask;
using MyTurn.Tests;

namespace MyTurn.IntegrationTests;

public class AskTests(Stack stack)
{
    [Fact]
    public async Task Questions_find_the_right_note_or_go_to_reception()
    {
        var results = await stack.InServices(async s =>
        {
            var search = s.GetRequiredService<ClinicSearch>();
            var list = new List<(Labelled Asked, NoteMatch? Shown)>();
            foreach (var q in Questions.ForScoring) list.Add((q, await search.AnswerAsync(q.Question)));
            return list;
        });

        var answerable = results.Where(r => r.Asked.Note is not null).ToList();
        var others = results.Where(r => r.Asked.Note is null).ToList();
        var right = answerable.Count(r => r.Shown?.Title == r.Asked.Note);
        var sent = answerable.Count(r => r.Shown is null);
        var refused = others.Count(r => r.Shown is null);

        Evidence.Write("question-score.md", $"""
            # Question score

            The minimum similarity (0.32) was chosen with {Questions.ForChoosing.Length} other questions. The {results.Count} questions below were not looked at while choosing.

            | Measure | Value |
            |---|---|
            | Questions a note can answer | {answerable.Count} |
            | **Right note shown** | **{right}** |
            | Sent to reception although a note existed | {sent} |
            | Wrong note shown | {answerable.Count - right - sent} |
            | Questions no note can answer | {others.Count} |
            | **Correctly sent to reception** | **{refused}** |

            | Question | Shown | Similarity | Expected |
            |---|---|---|---|
            {string.Join("\n", results.Select(r => $"| {r.Asked.Question} | {r.Shown?.Title ?? "reception"} | {(r.Shown is { } m ? m.Similarity.ToString("F2") : "")} | {(r.Shown?.Title == r.Asked.Note ? "yes" : $"**{r.Asked.Note ?? "reception"}**")} |"))}

            This is a small test with questions we wrote ourselves, in English. The model does not know Hindi or Telugu well.

            Written by `Questions_find_the_right_note_or_go_to_reception`.

            """);
        (right / (double)answerable.Count).ShouldBeGreaterThanOrEqualTo(0.75);
        (refused / (double)others.Count).ShouldBeGreaterThanOrEqualTo(0.75);
    }

    [Theory]
    [InlineData("I feel dizzy", true)]
    [InlineData("I have a headache", true)]
    [InlineData("How many tablets should I take?", true)]
    [InlineData("My chest hurts", true)]
    [InlineData("Where is the pharmacy?", false)]
    [InlineData("Where is the machine for payment?", false)]
    public async Task Health_questions_go_to_a_person(string question, bool toAPerson)
    {
        var answer = await (await stack.Api.CreateClient().PostAsJsonAsync("/api/ask", new { question })).Content.ReadFromJsonAsync<JsonElement>();
        answer.GetProperty("health").GetBoolean().ShouldBe(toAPerson);
        if (toAPerson) answer.GetProperty("note").ValueKind.ShouldBe(JsonValueKind.Null);
    }

    [Fact]
    public async Task A_changed_note_is_found_by_its_new_meaning()
    {
        var desk = await stack.LoginAs("desk");
        var saved = await (await desk.PostAsJsonAsync("/api/notes", new { title = "Lost things", text = "Umbrellas and keys that were left behind are kept at counter 2." })).Content.ReadFromJsonAsync<JsonElement>();
        try
        {
            var answer = await (await desk.PostAsJsonAsync("/api/ask", new { question = "I forgot my umbrella here" })).Content.ReadFromJsonAsync<JsonElement>();
            answer.GetProperty("note").GetProperty("title").GetString().ShouldBe("Lost things");
        }
        finally { await desk.DeleteAsync($"/api/notes/{saved.GetProperty("id").GetInt64()}"); }
    }

    [Fact]
    public async Task The_explain_page_shows_the_real_steps()
    {
        var steps = await (await stack.Api.CreateClient().PostAsJsonAsync("/api/ask/explain", new { question = "Where is the washroom?" })).Content.ReadFromJsonAsync<JsonElement>();
        steps.GetProperty("numbers").GetArrayLength().ShouldBe(384);
        steps.GetProperty("numbers").EnumerateArray().Sum(n => n.GetDouble() * n.GetDouble()).ShouldBe(1, 0.001);
        steps.GetProperty("pieces")[0].GetProperty("text").GetString().ShouldBe("[CLS]");
        steps.GetProperty("matches")[0].GetProperty("title").GetString().ShouldBe("Toilets");
        steps.GetProperty("prompt").GetString()!.ShouldContain("[1] Toilets");
    }

    [Fact]
    public async Task Without_the_model_the_queue_works_and_questions_say_so()
    {
        await using var server = stack.Api.WithWebHostBuilder(b => b.UseSetting("Ask:ModelFolder", "/nowhere"));
        var client = server.CreateClient();
        var (_, code) = await stack.NewQueue();
        (await Stack.Join(client, code)).GetProperty("number").GetInt32().ShouldBe(1);
        (await client.PostAsJsonAsync("/api/ask", new { question = "Where is the toilet?" })).StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
    }
}
