using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using MyTurn.Api.Ask;
using MyTurn.Api.Data;

namespace MyTurn.Api.Endpoints;

public sealed record LoginRequest(string Email, string Password);
public sealed record Me(string Name, string Role, long? DoctorId);

public static class LoginEndpoints
{
    private static readonly PasswordHasher<StaffMember> Hasher = new();
    private static readonly StaffMember Nobody = new() { Email = "", Name = "", Role = "" };
    private static readonly string NobodysHash = Hasher.HashPassword(Nobody, Guid.NewGuid().ToString());

    public static void MapLogin(this IEndpointRouteBuilder api)
    {
        api.MapPost("/login", async (LoginRequest request, MyTurnDb db, HttpContext http) =>
        {
            var staff = await db.Staff.AsNoTracking().SingleOrDefaultAsync(s => s.Email == request.Email);
            // A wrong email takes as long as a wrong password, so nobody can find out which emails exist.
            var check = Hasher.VerifyHashedPassword(staff ?? Nobody, staff?.PasswordHash ?? NobodysHash, request.Password);
            if (staff is null || check == PasswordVerificationResult.Failed)
                return Results.Problem(title: "The email or password is wrong.", statusCode: 401);

            var claims = new List<Claim> { new(ClaimTypes.Name, staff.Name), new(ClaimTypes.Role, staff.Role) };
            if (staff.DoctorId is { } doctor) claims.Add(new("doctor", doctor.ToString()));
            await http.SignInAsync(new ClaimsPrincipal(new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme)));
            return Results.Ok(new Me(staff.Name, staff.Role, staff.DoctorId));
        }).RequireRateLimiting("login");

        api.MapPost("/logout", (HttpContext http) => http.SignOutAsync());

        api.MapGet("/me", (ClaimsPrincipal user) => user.Identity?.IsAuthenticated == true
            ? Results.Ok(new Me(user.NameOf(), user.FindFirstValue(ClaimTypes.Role)!, long.TryParse(user.FindFirstValue("doctor"), out var id) ? id : null))
            : Results.NoContent());

        api.MapGet("/about", (Clinic clinic, IConfiguration config, Embedder embedder) =>
            new { clinic = clinic.Name, demo = config.GetValue<bool>("Demo:ShowAccounts"), questions = embedder.IsReady });
    }
}
