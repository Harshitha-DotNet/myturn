using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyTurn.Api.Data;
using MyTurn.IntegrationTests;
using Testcontainers.MsSql;

[assembly: AssemblyFixture(typeof(Stack))]

namespace MyTurn.IntegrationTests;

/// <summary>A real SQL Server in a container and two copies of the API, started once for all tests.</summary>
public sealed class Stack : IAsyncLifetime
{
    private readonly MsSqlContainer _sql = new MsSqlBuilder("mcr.microsoft.com/mssql/server:2025-latest").Build();
    private readonly List<WebApplicationFactory<Program>> _apis = [];
    private int _doctor;

    public WebApplicationFactory<Program> Api => _apis[0];
    public WebApplicationFactory<Program> SecondServer => _apis[1];

    public async ValueTask InitializeAsync()
    {
        await _sql.StartAsync();
        var sql = new SqlConnectionStringBuilder(_sql.GetConnectionString()) { InitialCatalog = "MyTurnTests" }.ConnectionString;
        for (var i = 0; i < 2; i++)
        {
            _apis.Add(new WebApplicationFactory<Program>().WithWebHostBuilder(b => b
                .UseEnvironment("Testing")
                .UseSetting("ConnectionStrings:Sql", sql)
                .UseSetting("Setup:Password", "test")
                .UseSetting("Limits:LoginsPerMinute", "1000")
                .UseSetting("Limits:JoinsPerMinute", "100000")
                .UseSetting("Limits:QuestionsPerMinute", "100000")
                .UseSetting("Logging:LogLevel:Default", "Warning")));
            // The tidy job may start before the tables exist, so create them before the server starts.
            if (i == 0) await CreateDatabaseAsync(sql);
            _ = _apis[i].Server;
        }
        await InServices(Setup.RunAsync);
    }

    private static async Task CreateDatabaseAsync(string sql)
    {
        await using var db = new MyTurnDb(new DbContextOptionsBuilder<MyTurnDb>().UseSqlServer(sql).Options);
        await db.Database.MigrateAsync();
    }

    public async Task<HttpClient> LoginAs(string who, WebApplicationFactory<Program>? server = null)
    {
        var client = (server ?? Api).CreateClient();
        (await client.PostAsJsonAsync("/api/login", new { email = $"{who}@myturn.demo", password = "test" })).EnsureSuccessStatusCode();
        return client;
    }

    /// <summary>An empty queue of its own doctor, so tests never disturb each other. The doctor logs in as "dr" + the queue's id.</summary>
    public async Task<(long Id, string Code)> NewQueue()
    {
        var n = Interlocked.Increment(ref _doctor);
        return await InServices(async s =>
        {
            var db = s.GetRequiredService<MyTurnDb>();
            var doctor = new Doctor { Name = $"Dr. Test {n}", Speciality = "Testing", Room = $"T{n}", UsualMinutes = 10 };
            db.Doctors.Add(doctor);
            await db.SaveChangesAsync();
            var queue = await s.GetRequiredService<QueueStore>().OpenTodayAsync(doctor.Id);
            var login = new StaffMember { Email = $"dr{queue.Id}@myturn.demo", Name = doctor.Name, Role = Roles.Doctor, DoctorId = doctor.Id };
            login.PasswordHash = new PasswordHasher<StaffMember>().HashPassword(login, "test");
            db.Staff.Add(login);
            await db.SaveChangesAsync();
            return (queue.Id, queue.JoinCode);
        });
    }

    public static async Task<JsonElement> Join(HttpClient phone, string code, string name = "Someone", Guid? request = null)
    {
        var response = await phone.PostAsJsonAsync($"/api/boards/{code}/join", new { name, requestId = request ?? Guid.NewGuid() });
        response.IsSuccessStatusCode.ShouldBeTrue(await response.Content.ReadAsStringAsync());
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    public HubConnection Phone() => new HubConnectionBuilder()
        .WithUrl("http://localhost/live", o => o.HttpMessageHandlerFactory = _ => Api.Server.CreateHandler())
        .Build();

    public Task InServices(Func<IServiceProvider, Task> work) => InServices(async s => { await work(s); return true; });

    public async Task<T> InServices<T>(Func<IServiceProvider, Task<T>> work)
    {
        await using var scope = Api.Services.CreateAsyncScope();
        return await work(scope.ServiceProvider);
    }

    public async ValueTask DisposeAsync()
    {
        foreach (var api in _apis) await api.DisposeAsync();
        await _sql.DisposeAsync();
    }
}
