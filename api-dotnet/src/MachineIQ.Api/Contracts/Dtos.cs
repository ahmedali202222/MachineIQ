using System.ComponentModel.DataAnnotations;
using MachineIQ.Api.Domain;

namespace MachineIQ.Api.Contracts;

// What the API sends and receives. Kept separate from the EF entities so the database
// can change without breaking the phone helper.

public record MachineDto(string Id, MachineType Type, string? Note, string? FeedsMachineId, IReadOnlyList<string> Problems)
{
    public static MachineDto From(Machine m) => new(m.Id, m.Type, m.Note, m.FeedsMachineId, ProblemCatalog.For(m.Type));
}

public class LogJamRequest
{
    [Required, MaxLength(16)]
    public string MachineId { get; set; } = "";

    [Required, MaxLength(64)]
    public string Problem { get; set; } = "";

    /// <summary>Seconds from opening the jam to "Fixed it". Up to 12 hours.</summary>
    [Range(0, 12 * 60 * 60)]
    public int DurationSeconds { get; set; }

    [MaxLength(200)]
    public string? FixUsed { get; set; }

    /// <summary>When it happened. Leave empty for "now"; set it when a phone syncs jams it saved offline.</summary>
    public DateTimeOffset? OccurredAt { get; set; }

    [MaxLength(64)]
    public string? LoggedBy { get; set; }
}

public record JamDto(
    long Id,
    string MachineId,
    string Problem,
    DateTimeOffset OccurredAt,
    DateOnly FloorDay,
    Shift Shift,
    int DurationSeconds,
    string? FixUsed,
    string? LoggedBy)
{
    public static JamDto From(JamEvent j) => new(
        j.Id, j.MachineId, j.Problem,
        new DateTimeOffset(DateTime.SpecifyKind(j.OccurredAtUtc, DateTimeKind.Utc)),
        j.FloorDay, j.Shift, j.DurationSeconds, j.FixUsed, j.LoggedBy);
}

/// <param name="SameJamToday">How many times this jam has hit this machine today, including this one.</param>
/// <param name="RepeatAlert">True once the quick fix isn't holding (3rd time by default).</param>
public record LogJamResult(JamDto Jam, int SameJamToday, bool RepeatAlert, string? Message);

public record CountRow(string Name, int Jams, int Seconds);

/// <param name="Days">Days in the range where this jam hit this machine the repeat-threshold number of times or more.</param>
public record RepeatRow(string MachineId, string Problem, int Days);

public record TopFixRow(string Problem, string Fix, int Times);

public record SummaryDto(
    DateOnly From,
    DateOnly To,
    string? MachineId,
    int TotalJams,
    int TotalSeconds,
    IReadOnlyList<CountRow> ByProblem,
    IReadOnlyList<CountRow> ByMachine,
    IReadOnlyList<CountRow> ByShift,
    IReadOnlyList<RepeatRow> RepeatJams,
    IReadOnlyList<TopFixRow> TopFixes);

public record RepeatNowRow(string MachineId, string Problem, int Times);

public record TodayDto(
    DateOnly Day,
    Shift CurrentShift,
    int TotalJams,
    int TotalSeconds,
    JamDto? Longest,
    IReadOnlyList<CountRow> ByMachine,
    IReadOnlyList<RepeatNowRow> RepeatingNow);

public class CreateNoteRequest
{
    [Required]
    public MachineType? MachineType { get; set; }

    [Required, MaxLength(64)]
    public string Problem { get; set; } = "";

    [MaxLength(16)]
    public string? MachineId { get; set; }

    [Required, MaxLength(500)]
    public string Text { get; set; } = "";

    [MaxLength(64)]
    public string? Author { get; set; }
}

public record NoteDto(long Id, MachineType MachineType, string Problem, string? MachineId, string Text, string? Author, DateTimeOffset CreatedAt)
{
    public static NoteDto From(FloorNote n) => new(
        n.Id, n.MachineType, n.Problem, n.MachineId, n.Text, n.Author,
        new DateTimeOffset(DateTime.SpecifyKind(n.CreatedAtUtc, DateTimeKind.Utc)));
}
