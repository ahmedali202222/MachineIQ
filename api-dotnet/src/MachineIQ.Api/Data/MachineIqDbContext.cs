using MachineIQ.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace MachineIQ.Api.Data;

/// <summary>
/// EF Core database for MachineIQ. Runs on SQL Server / Azure SQL in production and on SQLite for
/// local development and tests. Table and column names are set explicitly so the hand-written
/// queries in sql/reports.sql line up with them.
/// </summary>
public class MachineIqDbContext(DbContextOptions<MachineIqDbContext> options) : DbContext(options)
{
    public DbSet<Machine> Machines => Set<Machine>();
    public DbSet<JamEvent> JamEvents => Set<JamEvent>();
    public DbSet<FloorNote> FloorNotes => Set<FloorNote>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.Entity<Machine>(e =>
        {
            e.ToTable("Machines");
            e.HasKey(m => m.Id);
            e.Property(m => m.Id).HasMaxLength(16);
            e.Property(m => m.Type).HasConversion<string>().HasMaxLength(16);
            e.Property(m => m.Note).HasMaxLength(64);
            e.Property(m => m.FeedsMachineId).HasMaxLength(16);

            // The floor's machines are reference data, created with the database.
            e.HasData(ProblemCatalog.FloorMachines.Select(m => new
            {
                m.Id,
                m.Type,
                m.Note,
                m.FeedsMachineId,
            }));
        });

        model.Entity<JamEvent>(e =>
        {
            e.ToTable("JamEvents");
            e.HasKey(j => j.Id);
            e.Property(j => j.MachineId).HasMaxLength(16);
            e.Property(j => j.Problem).HasMaxLength(64);
            e.Property(j => j.Shift).HasConversion<string>().HasMaxLength(8);
            e.Property(j => j.FixUsed).HasMaxLength(200);
            e.Property(j => j.LoggedBy).HasMaxLength(64);

            e.HasOne(j => j.Machine)
                .WithMany()
                .HasForeignKey(j => j.MachineId)
                .OnDelete(DeleteBehavior.Restrict);

            // "How many times has this jam hit this machine today?" is the hottest query.
            e.HasIndex(j => new { j.FloorDay, j.MachineId, j.Problem });
            e.HasIndex(j => j.OccurredAtUtc);
        });

        model.Entity<FloorNote>(e =>
        {
            e.ToTable("FloorNotes");
            e.HasKey(n => n.Id);
            e.Property(n => n.MachineType).HasConversion<string>().HasMaxLength(16);
            e.Property(n => n.Problem).HasMaxLength(64);
            e.Property(n => n.MachineId).HasMaxLength(16);
            e.Property(n => n.Text).HasMaxLength(500);
            e.Property(n => n.Author).HasMaxLength(64);
            e.HasIndex(n => new { n.MachineType, n.Problem });
        });
    }
}
