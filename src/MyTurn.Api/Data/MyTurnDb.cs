using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using MyTurn.Core;

namespace MyTurn.Api.Data;

public sealed class MyTurnDb(DbContextOptions<MyTurnDb> options) : DbContext(options)
{
    public DbSet<QueueDay> Queues => Set<QueueDay>();
    public DbSet<Ticket> Tickets => Set<Ticket>();
    public DbSet<QueueEvent> Events => Set<QueueEvent>();
    public DbSet<Doctor> Doctors => Set<Doctor>();
    public DbSet<StaffMember> Staff => Set<StaffMember>();
    public DbSet<ClinicNote> Notes => Set<ClinicNote>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.Entity<QueueDay>(q =>
        {
            q.Ignore(x => x.Waiting).Ignore(x => x.Current); // worked out from Tickets, not stored
            q.HasIndex(x => new { x.DoctorId, x.Date }).IsUnique(); // one queue per doctor per day
            q.HasIndex(x => x.JoinCode).IsUnique();
            q.Property(x => x.JoinCode).HasMaxLength(20);
            q.Property(x => x.DelayReason).HasMaxLength(200);
            q.HasOne<Doctor>().WithMany().HasForeignKey(x => x.DoctorId);
            q.HasMany(x => x.Tickets).WithOne().HasForeignKey(t => t.QueueDayId);
            q.HasMany(x => x.Events).WithOne().HasForeignKey(e => e.QueueDayId);
        });
        model.Entity<Ticket>(t =>
        {
            // The database refuses a repeated number or a double join, even if the code is wrong one day.
            t.HasIndex(x => new { x.QueueDayId, x.Number }).IsUnique();
            t.HasIndex(x => new { x.QueueDayId, x.RequestId }).IsUnique();
            t.HasIndex(x => x.Secret).IsUnique();
            t.Property(x => x.Name).HasMaxLength(60);
            t.Property(x => x.UrgentReason).HasMaxLength(200);
        });
        model.Entity<QueueEvent>(e =>
        {
            e.Property(x => x.By).HasMaxLength(60);
            e.Property(x => x.What).HasMaxLength(30);
            e.Property(x => x.Note).HasMaxLength(300);
        });
        model.Entity<Doctor>(d =>
        {
            d.Property(x => x.Name).HasMaxLength(80);
            d.Property(x => x.Speciality).HasMaxLength(80);
            d.Property(x => x.Room).HasMaxLength(20);
        });
        model.Entity<StaffMember>(s =>
        {
            s.HasIndex(x => x.Email).IsUnique();
            s.Property(x => x.Email).HasMaxLength(200);
            s.Property(x => x.Name).HasMaxLength(60);
            s.Property(x => x.Role).HasMaxLength(20);
            s.HasOne<Doctor>().WithMany().HasForeignKey(x => x.DoctorId);
        });
        model.Entity<ClinicNote>(n =>
        {
            n.Property(x => x.Title).HasMaxLength(100);
            n.Property(x => x.Text).HasMaxLength(1000);
            n.Property(x => x.TitleEmbedding).HasColumnType($"vector({ClinicNote.Dimensions})");
            n.Property(x => x.TextEmbedding).HasColumnType($"vector({ClinicNote.Dimensions})");
        });
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder conventions) =>
        conventions.Properties<DateTime>().HaveConversion<UtcConverter>();

    /// <summary>SQL Server does not remember that a time is UTC, and without that a phone shows the wrong hour.</summary>
    private sealed class UtcConverter() : ValueConverter<DateTime, DateTime>(v => v, v => DateTime.SpecifyKind(v, DateTimeKind.Utc));
}
