namespace MachineIQ.Api.Domain;

public enum Shift
{
    First,
    Second,

    /// <summary>Logged outside both shifts (overtime, weekend work).</summary>
    Off,
}

/// <summary>One jam an operator cleared: which machine, what went wrong, how long, and what fixed it.</summary>
public class JamEvent
{
    public long Id { get; set; }

    public required string MachineId { get; set; }
    public Machine? Machine { get; set; }

    public required string Problem { get; set; }

    /// <summary>When the jam happened, in UTC.</summary>
    public DateTime OccurredAtUtc { get; set; }

    /// <summary>The floor's local calendar day (America/Detroit by default). Used for "today" and repeat jams.</summary>
    public DateOnly FloorDay { get; set; }

    public Shift Shift { get; set; }

    /// <summary>Seconds from opening the jam in the helper to tapping "Fixed it".</summary>
    public int DurationSeconds { get; set; }

    /// <summary>The step the operator said fixed it, if they tapped one.</summary>
    public string? FixUsed { get; set; }

    /// <summary>Which operator or phone logged it (free text, optional).</summary>
    public string? LoggedBy { get; set; }
}
