namespace MachineIQ.Api.Domain;

/// <summary>
/// A crew note on a problem, shared by everyone on the floor
/// (e.g. "FM-05: the left suction cup is worn, use the spare in the cabinet").
/// </summary>
public class FloorNote
{
    public long Id { get; set; }

    public MachineType MachineType { get; set; }
    public required string Problem { get; set; }

    /// <summary>Set when the note is about one machine rather than every machine of this type.</summary>
    public string? MachineId { get; set; }

    public required string Text { get; set; }
    public string? Author { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}
