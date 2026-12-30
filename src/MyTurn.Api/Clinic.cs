namespace MyTurn.Api;

/// <summary>The clinic's name and its own clock. "Today" means today at the clinic, not on the server.</summary>
public sealed class Clinic(IConfiguration config, TimeProvider clock)
{
    private readonly TimeZoneInfo _zone = TimeZoneInfo.FindSystemTimeZoneById(config["Clinic:TimeZone"] ?? "Asia/Kolkata");

    public string Name { get; } = config["Clinic:Name"] ?? "Clinic";
    public DateTime Now => clock.GetUtcNow().UtcDateTime;
    public DateOnly Today => DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(Now, _zone));

    /// <summary>SQL Server uses the Windows name of a time zone, for example "India Standard Time".</summary>
    public string SqlTimeZone => TimeZoneInfo.TryConvertIanaIdToWindowsId(_zone.Id, out var windows) ? windows : _zone.Id;
}
