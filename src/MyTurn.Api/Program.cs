using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using MyTurn.Api;
using MyTurn.Api.Ask;
using MyTurn.Api.Data;
using MyTurn.Api.Endpoints;
using MyTurn.Api.Live;
using OpenTelemetry.Trace;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);
var (services, config) = (builder.Services, builder.Configuration);

// "setup" gets the model, creates the tables and the demo data, then stops. "get-model" does only the first part.
if (args.Contains("setup") || args.Contains("get-model"))
{
    try { await ModelDownload.RunAsync(Path.GetFullPath(config["Ask:ModelFolder"] ?? "models", builder.Environment.ContentRootPath)); }
    catch (Exception e) when (args.Contains("setup"))
    {
        Console.WriteLine($"The model could not be downloaded, so questions stay switched off. {e.Message}");
    }
    if (args.Contains("get-model")) return;
}

// Data
services.AddDbContext<MyTurnDb>(o => o.UseSqlServer(config.GetConnectionString("Sql"), sql => sql.EnableRetryOnFailure().UseCompatibilityLevel(170)));
services.AddScoped<QueueStore>();
services.AddScoped<StaffEndpoints.Change>();
services.AddHttpContextAccessor();
services.AddSingleton(TimeProvider.System);
services.AddSingleton<Clinic>();
services.AddHostedService<NightlyTidy>();

// Live updates
services.AddSignalR().AddJsonProtocol(o => o.PayloadSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
services.AddSingleton<BoardSender>();

// Questions
services.AddSingleton<Embedder>();
services.AddScoped<ClinicSearch>();

// Login: one cookie that scripts cannot read and that other websites cannot send.
services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie(o =>
{
    o.Cookie.Name = "myturn";
    o.Cookie.HttpOnly = true;
    o.Cookie.SameSite = SameSiteMode.Strict;
    o.ExpireTimeSpan = TimeSpan.FromHours(10); // one working day
    o.Events.OnRedirectToLogin = c => { c.Response.StatusCode = 401; return Task.CompletedTask; };
    o.Events.OnRedirectToAccessDenied = c => { c.Response.StatusCode = 403; return Task.CompletedTask; };
});
services.AddAuthorizationBuilder()
    .AddPolicy(Http.StaffPolicy, p => p.RequireAuthenticatedUser())
    .AddPolicy(Http.ReceptionPolicy, p => p.RequireRole(Roles.Reception))
    .AddPolicy(Http.DoctorPolicy, p => p.RequireRole(Roles.Doctor));
if (config["Keys:Folder"] is { Length: > 0 } keys)
    services.AddDataProtection().SetApplicationName("MyTurn").PersistKeysToFileSystem(new(keys)); // stay logged in after a restart

// Everyone in the clinic may share one Wi-Fi address, so the limit for joining is generous.
services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = 429;
    void PerAddress(string name, string setting, int normal) => o.AddPolicy(name, http => RateLimitPartition.GetFixedWindowLimiter(
        http.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new() { Window = TimeSpan.FromMinutes(1), PermitLimit = config.GetValue(setting, normal) }));
    PerAddress("login", "Limits:LoginsPerMinute", 10);
    PerAddress("join", "Limits:JoinsPerMinute", 120);
    PerAddress("ask", "Limits:QuestionsPerMinute", 60);
});

services.ConfigureHttpJsonOptions(o => o.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
services.AddProblemDetails();
services.AddOpenApi();
services.AddHealthChecks();
if (config["OTEL_EXPORTER_OTLP_ENDPOINT"] is { Length: > 0 })
    services.AddOpenTelemetry().WithTracing(t => t.AddAspNetCoreInstrumentation().AddOtlpExporter());

var app = builder.Build();

if (args.Contains("setup"))
{
    await using var scope = app.Services.CreateAsyncScope();
    await Setup.RunAsync(scope.ServiceProvider);
    return;
}

app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseDefaultFiles();
app.UseStaticFiles();
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

var api = app.MapGroup("/api");
api.MapLogin();
api.MapPatients();
api.MapStaff();
api.MapReport();
api.MapFallback(() => Results.NotFound()); // a wrong API address must not return the web page
app.MapHub<BoardHub>("/live");
app.MapHealthChecks("/health");
app.MapOpenApi();
app.MapScalarApiReference("/docs");
app.MapFallbackToFile("index.html"); // every other address belongs to Angular

app.Run();

public partial class Program;
