namespace MachineIQ.Api.Services;

/// <summary>How the floor runs. Bound from the "Floor" section of appsettings.json.</summary>
public class FloorOptions
{
    public const string Section = "Floor";

    /// <summary>IANA time zone of the floor. "Today" and shifts are worked out in this zone.</summary>
    public string TimeZone { get; set; } = "America/Detroit";

    public TimeOnly FirstShiftStart { get; set; } = new(6, 0);
    public TimeOnly SecondShiftStart { get; set; } = new(14, 0);
    public TimeOnly SecondShiftEnd { get; set; } = new(22, 0);

    /// <summary>The same jam on the same machine this many times in a day means the quick fix isn't holding.</summary>
    public int RepeatJamThreshold { get; set; } = 3;
}
