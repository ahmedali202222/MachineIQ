namespace MachineIQ.Api.Domain;

/// <summary>The kinds of machine on the mail floor. Each kind has its own list of problems.</summary>
public enum MachineType
{
    FlowMaster,
    Inserter,
    Inkjet,
}

/// <summary>A machine on the floor, e.g. FM-05 or INK-01.</summary>
public class Machine
{
    public required string Id { get; init; }
    public MachineType Type { get; init; }

    /// <summary>Optional label shown under the id, e.g. "Line 1 inkjet".</summary>
    public string? Note { get; init; }

    /// <summary>For an inkjet: the inserter it prints envelopes for (INK-01 feeds INS-01).</summary>
    public string? FeedsMachineId { get; init; }

    public bool CanHave(string problem) => ProblemCatalog.For(Type).Contains(problem);
}
