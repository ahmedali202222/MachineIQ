using MachineIQ.Api.Services;
using Microsoft.Extensions.Options;

namespace MachineIQ.Api.Tests;

/// <summary>A clock the tests can set, so "today" and shifts are predictable.</summary>
public class FixedTimeProvider(DateTimeOffset now) : TimeProvider
{
    public DateTimeOffset Now { get; set; } = now;
    public override DateTimeOffset GetUtcNow() => Now;
}

internal static class TestClock
{
    /// <summary>Tue 24 Nov 2026, 10:00 in Detroit (EST, UTC-5): first shift.</summary>
    public static readonly DateTimeOffset TuesdayMorning = new(2026, 11, 24, 15, 0, 0, TimeSpan.Zero);

    public static FloorClock At(DateTimeOffset utc, FloorOptions? options = null) =>
        new(Options.Create(options ?? new FloorOptions()), new FixedTimeProvider(utc));
}
