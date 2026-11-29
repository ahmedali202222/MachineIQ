using MachineIQ.Api.Contracts;
using MachineIQ.Api.Data;
using MachineIQ.Api.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace MachineIQ.Api.Services;

/// <summary>
/// Downtime reports for the floor. The grouping and counting run in the database
/// (EF Core turns them into GROUP BY / HAVING); only the final sort happens in C#.
/// </summary>
public class ReportService(MachineIqDbContext db, FloorClock clock, IOptions<FloorOptions> options)
{
    private int RepeatAt => options.Value.RepeatJamThreshold;

    /// <summary>The last <paramref name="days"/> floor days, ending today. Optionally for one machine.</summary>
    public async Task<SummaryDto> SummaryAsync(int days, string? machineId, CancellationToken ct = default)
    {
        var to = clock.Today;
        var from = to.AddDays(-(days - 1));
        var jams = db.JamEvents.AsNoTracking().Where(j => j.FloorDay >= from && j.FloorDay <= to);
        if (machineId is not null) jams = jams.Where(j => j.MachineId == machineId);

        var byProblem = await jams.GroupBy(j => j.Problem)
            .Select(g => new { Name = g.Key, Jams = g.Count(), Seconds = g.Sum(j => j.DurationSeconds) })
            .ToListAsync(ct);
        var byMachine = await jams.GroupBy(j => j.MachineId)
            .Select(g => new { Name = g.Key, Jams = g.Count(), Seconds = g.Sum(j => j.DurationSeconds) })
            .ToListAsync(ct);
        var byShift = await jams.GroupBy(j => j.Shift)
            .Select(g => new { Name = g.Key, Jams = g.Count(), Seconds = g.Sum(j => j.DurationSeconds) })
            .ToListAsync(ct);

        // Days where the same jam hit the same machine RepeatAt+ times (GROUP BY day, machine, problem HAVING COUNT >= n).
        var repeatDays = await jams.Where(j => j.Problem != ProblemCatalog.SomethingBroke)
            .GroupBy(j => new { j.FloorDay, j.MachineId, j.Problem })
            .Where(g => g.Count() >= RepeatAt)
            .Select(g => new { g.Key.MachineId, g.Key.Problem })
            .ToListAsync(ct);

        // What operators said fixed each problem, most common first.
        var fixes = await jams.Where(j => j.FixUsed != null)
            .GroupBy(j => new { j.Problem, j.FixUsed })
            .Select(g => new { g.Key.Problem, Fix = g.Key.FixUsed!, Times = g.Count() })
            .ToListAsync(ct);

        return new SummaryDto(
            from, to, machineId,
            TotalJams: byProblem.Sum(r => r.Jams),
            TotalSeconds: byProblem.Sum(r => r.Seconds),
            ByProblem: Rank(byProblem.Select(r => new CountRow(r.Name, r.Jams, r.Seconds))),
            ByMachine: Rank(byMachine.Select(r => new CountRow(r.Name, r.Jams, r.Seconds))),
            ByShift: Rank(byShift.Select(r => new CountRow(r.Name.ToString(), r.Jams, r.Seconds))),
            RepeatJams: repeatDays
                .GroupBy(r => (r.MachineId, r.Problem))
                .Select(g => new RepeatRow(g.Key.MachineId, g.Key.Problem, g.Count()))
                .OrderByDescending(r => r.Days).ThenBy(r => r.MachineId)
                .ToList(),
            TopFixes: fixes
                .GroupBy(f => f.Problem)
                .Select(g => g.OrderByDescending(f => f.Times).ThenBy(f => f.Fix).First())
                .Select(f => new TopFixRow(f.Problem, f.Fix, f.Times))
                .OrderByDescending(f => f.Times)
                .ToList());
    }

    /// <summary>Today on the floor: totals, the longest jam, jams per machine, and jams repeating right now.</summary>
    public async Task<TodayDto> TodayAsync(CancellationToken ct = default)
    {
        var day = clock.Today;
        var jams = db.JamEvents.AsNoTracking().Where(j => j.FloorDay == day);

        var byMachine = await jams.GroupBy(j => j.MachineId)
            .Select(g => new { Name = g.Key, Jams = g.Count(), Seconds = g.Sum(j => j.DurationSeconds) })
            .ToListAsync(ct);

        var longest = await jams.OrderByDescending(j => j.DurationSeconds).ThenBy(j => j.Id).FirstOrDefaultAsync(ct);

        var repeating = await jams.Where(j => j.Problem != ProblemCatalog.SomethingBroke)
            .GroupBy(j => new { j.MachineId, j.Problem })
            .Where(g => g.Count() >= RepeatAt)
            .Select(g => new { g.Key.MachineId, g.Key.Problem, Times = g.Count() })
            .ToListAsync(ct);

        return new TodayDto(
            day,
            clock.ShiftOf(clock.UtcNow),
            TotalJams: byMachine.Sum(r => r.Jams),
            TotalSeconds: byMachine.Sum(r => r.Seconds),
            Longest: longest is null ? null : JamDto.From(longest),
            ByMachine: Rank(byMachine.Select(r => new CountRow(r.Name, r.Jams, r.Seconds))),
            RepeatingNow: repeating
                .Select(r => new RepeatNowRow(r.MachineId, r.Problem, r.Times))
                .OrderByDescending(r => r.Times).ThenBy(r => r.MachineId)
                .ToList());
    }

    /// <summary>Most downtime first; ties broken by jam count, then name, so the order is stable.</summary>
    private static List<CountRow> Rank(IEnumerable<CountRow> rows) =>
        rows.OrderByDescending(r => r.Seconds).ThenByDescending(r => r.Jams).ThenBy(r => r.Name).ToList();
}
