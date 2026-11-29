using MachineIQ.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace MachineIQ.Api.Data;

/// <summary>Data access for jams. The service talks to this interface, so its rules can be unit tested without a database.</summary>
public interface IJamRepository
{
    Task<Machine?> FindMachineAsync(string machineId, CancellationToken ct = default);

    /// <summary>How many times this problem has already been logged on this machine on this floor day.</summary>
    Task<int> CountSameJamAsync(DateOnly day, string machineId, string problem, CancellationToken ct = default);

    Task AddAsync(JamEvent jam, CancellationToken ct = default);

    Task<JamEvent?> FindAsync(long id, CancellationToken ct = default);

    Task RemoveAsync(JamEvent jam, CancellationToken ct = default);

    Task<IReadOnlyList<JamEvent>> ListAsync(JamQuery query, CancellationToken ct = default);
}

/// <summary>Filters for listing jams. Every field is optional.</summary>
public record JamQuery(string? MachineId = null, string? Problem = null, DateOnly? From = null, DateOnly? To = null, int Take = 100);

public class JamRepository(MachineIqDbContext db) : IJamRepository
{
    public Task<Machine?> FindMachineAsync(string machineId, CancellationToken ct = default) =>
        db.Machines.AsNoTracking().FirstOrDefaultAsync(m => m.Id == machineId, ct);

    public Task<int> CountSameJamAsync(DateOnly day, string machineId, string problem, CancellationToken ct = default) =>
        db.JamEvents.CountAsync(j => j.FloorDay == day && j.MachineId == machineId && j.Problem == problem, ct);

    public async Task AddAsync(JamEvent jam, CancellationToken ct = default)
    {
        db.JamEvents.Add(jam);
        await db.SaveChangesAsync(ct);
    }

    public Task<JamEvent?> FindAsync(long id, CancellationToken ct = default) =>
        db.JamEvents.FirstOrDefaultAsync(j => j.Id == id, ct);

    public async Task RemoveAsync(JamEvent jam, CancellationToken ct = default)
    {
        db.JamEvents.Remove(jam);
        await db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<JamEvent>> ListAsync(JamQuery q, CancellationToken ct = default)
    {
        var jams = db.JamEvents.AsNoTracking().AsQueryable();
        if (q.MachineId is not null) jams = jams.Where(j => j.MachineId == q.MachineId);
        if (q.Problem is not null) jams = jams.Where(j => j.Problem == q.Problem);
        if (q.From is { } from) jams = jams.Where(j => j.FloorDay >= from);
        if (q.To is { } to) jams = jams.Where(j => j.FloorDay <= to);

        return await jams
            .OrderByDescending(j => j.OccurredAtUtc)
            .ThenByDescending(j => j.Id)
            .Take(Math.Clamp(q.Take, 1, 1000))
            .ToListAsync(ct);
    }
}
