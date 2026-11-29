using MachineIQ.Api.Domain;
using Microsoft.Extensions.Options;

namespace MachineIQ.Api.Services;

/// <summary>
/// Turns UTC times into floor time: the local day and which shift it falls in.
/// Takes a <see cref="TimeProvider"/> so tests can pin "now".
/// </summary>
public class FloorClock
{
    private readonly FloorOptions _options;
    private readonly TimeZoneInfo _zone;
    private readonly TimeProvider _time;

    public FloorClock(IOptions<FloorOptions> options, TimeProvider time)
    {
        _options = options.Value;
        _zone = TimeZoneInfo.FindSystemTimeZoneById(_options.TimeZone);
        _time = time;
    }

    public DateTime UtcNow => _time.GetUtcNow().UtcDateTime;

    public DateOnly Today => DayOf(UtcNow);

    public DateTime ToLocal(DateTime utc) =>
        TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), _zone);

    public DateOnly DayOf(DateTime utc) => DateOnly.FromDateTime(ToLocal(utc));

    public Shift ShiftOf(DateTime utc)
    {
        var time = TimeOnly.FromDateTime(ToLocal(utc));
        if (time >= _options.FirstShiftStart && time < _options.SecondShiftStart) return Shift.First;
        if (time >= _options.SecondShiftStart && time < _options.SecondShiftEnd) return Shift.Second;
        return Shift.Off;
    }
}
