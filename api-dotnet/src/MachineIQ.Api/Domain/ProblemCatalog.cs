namespace MachineIQ.Api.Domain;

/// <summary>
/// The problems an operator can pick for each kind of machine. Kept in step with
/// frontend/src/floor/machineGuide.js so the phone helper and the API agree.
/// </summary>
public static class ProblemCatalog
{
    /// <summary>Used when something is physically broken and needs maintenance, on any machine.</summary>
    public const string SomethingBroke = "Something broke";

    private static readonly IReadOnlyDictionary<MachineType, IReadOnlyList<string>> Problems =
        new Dictionary<MachineType, IReadOnlyList<string>>
        {
            [MachineType.FlowMaster] =
                ["Front table jam", "Accumulator jam", "Doubles", "Envelope jam", "Failed to feed", SomethingBroke],
            [MachineType.Inserter] =
                ["Front table jam", "Camera read fail", "Accumulator jam", "Doubles", "Envelope jam", "Failed to feed", SomethingBroke],
            [MachineType.Inkjet] =
                ["Camera read fail", "Bad print / smear", "Nozzle clog", "Low ink", SomethingBroke],
        };

    public static IReadOnlyList<string> For(MachineType type) => Problems[type];

    public static IReadOnlyDictionary<MachineType, IReadOnlyList<string>> All => Problems;

    /// <summary>The machines on the floor: FM-01..FM-09 and the two inkjet → inserter lines.</summary>
    public static IReadOnlyList<Machine> FloorMachines { get; } =
    [
        .. Enumerable.Range(1, 9).Select(i => new Machine { Id = $"FM-{i:00}", Type = MachineType.FlowMaster }),
        new Machine { Id = "INK-01", Type = MachineType.Inkjet, Note = "Line 1 inkjet", FeedsMachineId = "INS-01" },
        new Machine { Id = "INS-01", Type = MachineType.Inserter, Note = "Line 1 FlowMaster" },
        new Machine { Id = "INK-02", Type = MachineType.Inkjet, Note = "Line 2 inkjet", FeedsMachineId = "INS-02" },
        new Machine { Id = "INS-02", Type = MachineType.Inserter, Note = "Line 2 FlowMaster" },
    ];
}
