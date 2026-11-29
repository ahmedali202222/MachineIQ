using MachineIQ.Api.Contracts;
using MachineIQ.Api.Data;
using MachineIQ.Api.Domain;
using Microsoft.Extensions.Options;

namespace MachineIQ.Api.Services;

/// <summary>Thrown when a request breaks a floor rule (unknown machine, wrong problem for that machine, ...).</summary>
public class FloorRuleException(string field, string message) : Exception(message)
{
    public string Field { get; } = field;
}

/// <summary>The business rules for logging jams, including the repeat-jam alert.</summary>
public class JamService(IJamRepository jams, FloorClock clock, IOptions<FloorOptions> options)
{
    /// <summary>Phones may sync jams they saved offline, but not ones from the future or from long ago.</summary>
    public static readonly TimeSpan MaxBackfill = TimeSpan.FromDays(7);
    private static readonly TimeSpan ClockSkew = TimeSpan.FromMinutes(5);

    private int RepeatAt => options.Value.RepeatJamThreshold;

    public async Task<LogJamResult> LogAsync(LogJamRequest request, CancellationToken ct = default)
    {
        var machineId = request.MachineId.Trim().ToUpperInvariant();
        var machine = await jams.FindMachineAsync(machineId, ct)
            ?? throw new FloorRuleException(nameof(request.MachineId), $"There is no machine '{request.MachineId}' on the floor.");

        var problem = request.Problem.Trim();
        if (!machine.CanHave(problem))
        {
            throw new FloorRuleException(nameof(request.Problem),
                $"'{problem}' isn't a problem for a {machine.Type}. Pick one of: {string.Join(", ", ProblemCatalog.For(machine.Type))}.");
        }

        var now = clock.UtcNow;
        var occurredAt = request.OccurredAt?.UtcDateTime ?? now;
        if (occurredAt > now + ClockSkew)
            throw new FloorRuleException(nameof(request.OccurredAt), "That time is in the future. Check the phone's clock.");
        if (occurredAt < now - MaxBackfill)
            throw new FloorRuleException(nameof(request.OccurredAt), $"Jams older than {MaxBackfill.TotalDays} days can't be added.");

        var day = clock.DayOf(occurredAt);
        var before = await jams.CountSameJamAsync(day, machine.Id, problem, ct);

        var jam = new JamEvent
        {
            MachineId = machine.Id,
            Problem = problem,
            OccurredAtUtc = occurredAt,
            FloorDay = day,
            Shift = clock.ShiftOf(occurredAt),
            DurationSeconds = request.DurationSeconds,
            FixUsed = string.IsNullOrWhiteSpace(request.FixUsed) ? null : request.FixUsed.Trim(),
            LoggedBy = string.IsNullOrWhiteSpace(request.LoggedBy) ? null : request.LoggedBy.Trim(),
        };
        await jams.AddAsync(jam, ct);

        var sameToday = before + 1;
        var repeat = IsRepeat(problem, sameToday);
        var message = repeat
            ? $"{Ordinal(sameToday)} {problem.ToLowerInvariant()} on {machine.Id} today. The quick fix isn't holding: check the real causes."
            : null;

        return new LogJamResult(JamDto.From(jam), sameToday, repeat, message);
    }

    /// <summary>
    /// The repeat-jam rule: the same jam on the same machine <see cref="FloorOptions.RepeatJamThreshold"/>
    /// or more times in one floor day. "Something broke" is a maintenance call, not a jam, so it never counts.
    /// </summary>
    public bool IsRepeat(string problem, int timesToday) =>
        problem != ProblemCatalog.SomethingBroke && timesToday >= RepeatAt;

    public async Task<bool> DeleteAsync(long id, CancellationToken ct = default)
    {
        var jam = await jams.FindAsync(id, ct);
        if (jam is null) return false;
        await jams.RemoveAsync(jam, ct);
        return true;
    }

    public async Task<IReadOnlyList<JamDto>> ListAsync(JamQuery query, CancellationToken ct = default) =>
        (await jams.ListAsync(query, ct)).Select(JamDto.From).ToList();

    internal static string Ordinal(int n)
    {
        var suffix = (n % 100) is >= 11 and <= 13 ? "th" : (n % 10) switch { 1 => "st", 2 => "nd", 3 => "rd", _ => "th" };
        return $"{n}{suffix}";
    }
}
