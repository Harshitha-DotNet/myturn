using System.Security.Claims;
using MyTurn.Core;

namespace MyTurn.Api.Endpoints;

public static class Http
{
    public const string StaffPolicy = "staff", ReceptionPolicy = "reception", DoctorPolicy = "doctor";

    /// <summary>409 means "the queue has moved on, look again". 404 means it does not exist. 400 means fix your input.</summary>
    public static IResult ToResult(this Problem problem) => Results.Problem(
        title: problem.Message,
        statusCode: problem.Code switch { "unknown" => 404, "name" or "reason" or "minutes" => 400, _ => 409 },
        extensions: new Dictionary<string, object?> { ["code"] = problem.Code });

    public static string NameOf(this ClaimsPrincipal user) => user.Identity?.Name ?? "Unknown";

    /// <summary>Reception sees every queue. A doctor sees only their own.</summary>
    public static bool MayRun(this ClaimsPrincipal user, long doctorId) =>
        user.IsInRole(Data.Roles.Reception) || user.FindFirstValue("doctor") == doctorId.ToString();
}
