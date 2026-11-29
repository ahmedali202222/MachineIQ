using MachineIQ.Api.Contracts;
using MachineIQ.Api.Data;
using MachineIQ.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace MachineIQ.Api.Services;

/// <summary>Shared crew notes on problems, so a tip one operator learns reaches the whole floor.</summary>
public class NoteService(MachineIqDbContext db, FloorClock clock)
{
    public async Task<IReadOnlyList<NoteDto>> ListAsync(MachineType? type, string? problem, string? machineId, CancellationToken ct = default)
    {
        var notes = db.FloorNotes.AsNoTracking().AsQueryable();
        if (type is { } t) notes = notes.Where(n => n.MachineType == t);
        if (problem is not null) notes = notes.Where(n => n.Problem == problem);
        // A machine's notes include the ones written for every machine of its type.
        if (machineId is not null) notes = notes.Where(n => n.MachineId == null || n.MachineId == machineId);

        var rows = await notes.OrderByDescending(n => n.CreatedAtUtc).ThenByDescending(n => n.Id).Take(200).ToListAsync(ct);
        return rows.Select(NoteDto.From).ToList();
    }

    public async Task<NoteDto> AddAsync(CreateNoteRequest request, CancellationToken ct = default)
    {
        var type = request.MachineType
            ?? throw new FloorRuleException(nameof(request.MachineType), "Pick the kind of machine the note is for.");
        var problem = request.Problem.Trim();
        if (!ProblemCatalog.For(type).Contains(problem))
            throw new FloorRuleException(nameof(request.Problem), $"'{problem}' isn't a problem for a {type}.");

        string? machineId = null;
        if (!string.IsNullOrWhiteSpace(request.MachineId))
        {
            machineId = request.MachineId.Trim().ToUpperInvariant();
            var machine = await db.Machines.AsNoTracking().FirstOrDefaultAsync(m => m.Id == machineId, ct);
            if (machine is null || machine.Type != type)
                throw new FloorRuleException(nameof(request.MachineId), $"'{request.MachineId}' isn't a {type} on the floor.");
        }

        var note = new FloorNote
        {
            MachineType = type,
            Problem = problem,
            MachineId = machineId,
            Text = request.Text.Trim(),
            Author = string.IsNullOrWhiteSpace(request.Author) ? null : request.Author.Trim(),
            CreatedAtUtc = clock.UtcNow,
        };
        db.FloorNotes.Add(note);
        await db.SaveChangesAsync(ct);
        return NoteDto.From(note);
    }

    public async Task<bool> DeleteAsync(long id, CancellationToken ct = default)
    {
        var note = await db.FloorNotes.FirstOrDefaultAsync(n => n.Id == id, ct);
        if (note is null) return false;
        db.FloorNotes.Remove(note);
        await db.SaveChangesAsync(ct);
        return true;
    }
}
