using Microsoft.Data.SqlTypes;

namespace MyTurn.Api.Data;

public sealed class Doctor
{
    public long Id { get; set; }
    public required string Name { get; set; }
    public required string Speciality { get; set; }
    public required string Room { get; set; }

    /// <summary>The starting guess for one visit. Today's real visits take over from it.</summary>
    public int UsualMinutes { get; set; }
}

public static class Roles
{
    public const string Reception = "Reception";
    public const string Doctor = "Doctor";
}

public sealed class StaffMember
{
    public long Id { get; set; }
    public required string Email { get; set; }
    public required string Name { get; set; }
    public required string Role { get; set; }
    public string PasswordHash { get; set; } = "";

    /// <summary>Set for doctors: the only queue they may run.</summary>
    public long? DoctorId { get; set; }
}

/// <summary>Something patients ask about, such as parking. Written by reception.</summary>
public sealed class ClinicNote
{
    public const int Dimensions = 384;

    public long Id { get; set; }
    public required string Title { get; set; }
    public required string Text { get; set; }

    // The meaning as 384 numbers, once for the title and once for the whole note. A long text blurs its own
    // meaning a little, and the short title stays sharp. Null when the question feature is off.
    public SqlVector<float>? TitleEmbedding { get; set; }
    public SqlVector<float>? TextEmbedding { get; set; }
}
