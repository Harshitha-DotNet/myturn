using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyTurn.Api;
using MyTurn.Api.Data;
using MyTurn.Core;
using MyTurn.Tests;

namespace MyTurn.IntegrationTests;

public class QueueTests(Stack stack)
{
    private static int[] Line(JsonElement board) => [.. board.GetProperty("waiting").EnumerateArray().Select(w => w.GetProperty("number").GetInt32())];

    private static Task<HttpResponseMessage> Next(HttpClient desk, long id) => desk.PostAsync($"/api/queues/{id}/next", null);
    private static Task<HttpResponseMessage> Finished(HttpClient doctor, long id, int number) => doctor.PostAsync($"/api/queues/{id}/tickets/{number}/finish", null);

    [Fact]
    public async Task A_rush_gives_every_person_one_number_and_calls_one_person_at_a_time()
    {
        const int people = 200, presses = 20, rounds = 10;
        var (id, code) = await stack.NewQueue();
        // Half of the phones reach the first server and half the second, as behind a load balancer.
        HttpClient[] phones = [stack.Api.CreateClient(), stack.SecondServer.CreateClient()];
        HttpClient[] desks = [await stack.LoginAs("desk"), await stack.LoginAs("desk", stack.SecondServer)];

        var clock = Stopwatch.StartNew();
        // Everyone joins in the same moment, and every phone sends its request twice, as a bad connection would.
        var tickets = await Task.WhenAll(Enumerable.Range(0, people).SelectMany(i =>
        {
            var request = Guid.NewGuid();
            return new[] { Stack.Join(phones[0], code, $"P{i}", request), Stack.Join(phones[1], code, $"P{i}", request) };
        }));
        clock.Stop();
        var numbers = tickets.Select(t => t.GetProperty("number").GetInt32()).Distinct().Order().ToList();
        numbers.ShouldBe(Enumerable.Range(1, people));

        var doctor = await stack.LoginAs($"dr{id}");
        int accepted = 0, refused = 0;
        for (var round = 0; round < rounds; round++)
        {
            var answers = await Task.WhenAll(Enumerable.Range(0, presses).Select(i => desks[i % 2].PostAsync($"/api/queues/{id}/next", null)));
            answers.Count(a => a.StatusCode == HttpStatusCode.OK).ShouldBe(1);
            answers.Count(a => a.StatusCode == HttpStatusCode.Conflict).ShouldBe(presses - 1);
            accepted++;
            refused += presses - 1;
            (await phones[0].GetFromJsonAsync<JsonElement>($"/api/boards/{code}")).GetProperty("nowServing").GetInt32().ShouldBe(round + 1);
            if (round < rounds - 1) await Finished(doctor, id, round + 1);
        }

        var board = await phones[0].GetFromJsonAsync<JsonElement>($"/api/boards/{code}");
        board.GetProperty("nowServing").GetInt32().ShouldBe(rounds);
        Line(board).ShouldBe(Enumerable.Range(rounds + 1, people - rounds));

        Evidence.Write("rush-test.md", $"""
            # Rush test

            Two copies of the server, one real SQL Server.

            | Measure | Value |
            |---|---|
            | People joining at the same moment | {people} |
            | Join requests (every phone sent its request twice) | {people * 2} |
            | Tokens given | {numbers.Count} |
            | **Repeated or skipped numbers** | **0** |
            | Time for all {people * 2} requests | {clock.Elapsed.TotalSeconds:F1} seconds |
            | "Call next" presses, {presses} at the same moment, {rounds} times | {presses * rounds} |
            | People called | {accepted} |
            | Presses told "number … has been called" | {refused} |
            | **People skipped** | **0** |

            Written by `A_rush_gives_every_person_one_number_and_calls_one_person_at_a_time`.

            """);
    }

    [Fact]
    public async Task A_phone_hears_every_change_and_is_right_again_after_being_offline()
    {
        var (id, code) = await stack.NewQueue();
        var client = stack.Api.CreateClient();
        var (desk, doctor) = (await stack.LoginAs("desk"), await stack.LoginAs($"dr{id}"));
        for (var i = 0; i < 4; i++) await Stack.Join(client, code);

        await using var phone = stack.Phone();
        var news = System.Threading.Channels.Channel.CreateUnbounded<JsonElement>();
        phone.On<JsonElement>("board", b => news.Writer.TryWrite(b));
        await phone.StartAsync();
        Line(await phone.InvokeAsync<JsonElement>("Watch", code)).ShouldBe([1, 2, 3, 4]);

        await Next(desk, id);
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var live = await news.Reader.ReadAsync(limit.Token);
        live.GetProperty("nowServing").GetInt32().ShouldBe(1);
        Line(live).ShouldBe([2, 3, 4]);

        await phone.StopAsync(); // into the lift
        await Finished(doctor, id, 1);
        await Next(desk, id);
        await Finished(doctor, id, 2);
        await Next(desk, id);
        await phone.StartAsync(); // out again
        var now = await phone.InvokeAsync<JsonElement>("Watch", code);
        now.GetProperty("nowServing").GetInt32().ShouldBe(3);
        now.GetProperty("version").GetInt32().ShouldBeGreaterThan(live.GetProperty("version").GetInt32());
    }

    [Fact]
    public async Task The_public_board_has_no_names_and_does_not_say_who_is_urgent()
    {
        var (id, code) = await stack.NewQueue();
        var client = stack.Api.CreateClient();
        var desk = await stack.LoginAs("desk");
        await Stack.Join(client, code, "Lakshmi");
        await Stack.Join(client, code, "Secretname");
        await desk.PostAsJsonAsync($"/api/queues/{id}/tickets/2/urgent", new { reason = "Chest pain" });

        var text = await client.GetStringAsync($"/api/boards/{code}");
        Line(JsonDocument.Parse(text).RootElement).ShouldBe([2, 1]);
        foreach (var secret in new[] { "Lakshmi", "Secretname", "Chest", "urgent" }) text.ShouldNotContain(secret, Case.Insensitive);
    }

    [Fact]
    public async Task A_patient_can_miss_come_back_and_leave_with_only_their_own_link()
    {
        var (id, code) = await stack.NewQueue();
        var client = stack.Api.CreateClient();
        var desk = await stack.LoginAs("desk");
        var mine = (await Stack.Join(client, code)).GetProperty("secret").GetGuid();
        for (var i = 0; i < 4; i++) await Stack.Join(client, code);

        await Next(desk, id);
        await desk.PostAsync($"/api/queues/{id}/tickets/1/missed", null);
        (await client.GetFromJsonAsync<JsonElement>($"/api/tickets/{mine}")).GetProperty("status").GetString().ShouldBe("Missed");

        var back = await (await client.PostAsync($"/api/tickets/{mine}/return", null)).Content.ReadFromJsonAsync<JsonElement>();
        Line(back.GetProperty("board")).ShouldBe([2, 3, 1, 4, 5]);

        await client.PostAsync($"/api/tickets/{mine}/leave", null);
        Line(await client.GetFromJsonAsync<JsonElement>($"/api/boards/{code}")).ShouldBe([2, 3, 4, 5]);
        (await client.GetAsync($"/api/tickets/{Guid.NewGuid()}")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Only_the_doctor_finishes_a_visit_and_only_reception_calls()
    {
        var (id, code) = await stack.NewQueue();
        var (desk, doctor) = (await stack.LoginAs("desk"), await stack.LoginAs($"dr{id}"));
        for (var i = 0; i < 2; i++) await Stack.Join(stack.Api.CreateClient(), code);

        (await doctor.PostAsync($"/api/queues/{id}/next", null)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await Next(desk, id)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await Finished(desk, id, 1)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await Next(desk, id)).StatusCode.ShouldBe(HttpStatusCode.Conflict); // the doctor is still busy
        (await Finished(doctor, id, 1)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await Next(desk, id)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Staff_pages_need_a_login_and_a_doctor_runs_only_their_own_queue()
    {
        var (id, _) = await stack.NewQueue();
        (await stack.Api.CreateClient().GetAsync($"/api/queues/{id}")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await stack.Api.CreateClient().GetAsync("/api/report")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);

        var doctor = await stack.LoginAs("meera");
        (await doctor.GetAsync($"/api/queues/{id}")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await doctor.PostAsync($"/api/queues/{id}/tickets/1/finish", null)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await doctor.GetAsync("/api/notes")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        var own = (await doctor.GetFromJsonAsync<JsonElement>("/api/doctors"))[0].GetProperty("queueId").GetInt64();
        (await doctor.GetAsync($"/api/queues/{own}")).StatusCode.ShouldBe(HttpStatusCode.OK);

        var wrong = await stack.Api.CreateClient().PostAsJsonAsync("/api/login", new { email = "desk@myturn.demo", password = "wrong" });
        wrong.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Yesterdays_queue_is_closed_and_its_names_are_erased()
    {
        var (_, code) = await stack.NewQueue();
        await Stack.Join(stack.Api.CreateClient(), code, "Lakshmi");
        await stack.InServices(async s =>
        {
            var db = s.GetRequiredService<MyTurnDb>();
            await db.Queues.Where(q => q.JoinCode == code).ExecuteUpdateAsync(set => set.SetProperty(q => q.Date, q => q.Date.AddDays(-1)));
            await NightlyTidy.TidyAsync(s);
            var queue = (await s.GetRequiredService<QueueStore>().FindByCodeAsync(code))!;
            queue.IsOpen.ShouldBeFalse();
            queue.Tickets.Single().Name.ShouldBe("");
            queue.Tickets.Single().Status.ShouldBe(TicketStatus.Left);
        });
    }

    [Fact]
    public async Task The_report_counts_seven_days()
    {
        var report = await (await stack.LoginAs("desk")).GetFromJsonAsync<JsonElement>("/api/report");
        report.GetProperty("days").GetArrayLength().ShouldBeInRange(6, 7);
        report.GetProperty("hours").EnumerateArray().Sum(h => h.GetProperty("joined").GetInt32()).ShouldBeGreaterThan(100);
        report.GetProperty("days")[0].GetProperty("averageWait").GetDouble().ShouldBeGreaterThan(0);
    }
}
