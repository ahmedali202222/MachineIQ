using MachineIQ.Api.Domain;

namespace MachineIQ.Api.Tests;

public class FloorClockTests
{
    private static DateTime Utc(int y, int mo, int d, int h, int mi) => new(y, mo, d, h, mi, 0, DateTimeKind.Utc);

    [Theory]
    // Summer (EDT, UTC-4)
    [InlineData(2026, 7, 15, 9, 59, Shift.Off)]     // 05:59 local
    [InlineData(2026, 7, 15, 10, 0, Shift.First)]   // 06:00 local
    [InlineData(2026, 7, 15, 17, 59, Shift.First)]  // 13:59 local
    [InlineData(2026, 7, 15, 18, 0, Shift.Second)]  // 14:00 local
    [InlineData(2026, 7, 16, 1, 59, Shift.Second)]  // 21:59 local
    [InlineData(2026, 7, 16, 2, 0, Shift.Off)]      // 22:00 local
    // Winter (EST, UTC-5)
    [InlineData(2026, 1, 15, 11, 0, Shift.First)]   // 06:00 local
    [InlineData(2026, 1, 15, 19, 0, Shift.Second)]  // 14:00 local
    public void Shift_follows_floor_local_time_through_daylight_saving(int y, int mo, int d, int h, int mi, Shift expected)
    {
        var clock = TestClock.At(TestClock.TuesdayMorning);
        Assert.Equal(expected, clock.ShiftOf(Utc(y, mo, d, h, mi)));
    }

    [Fact]
    public void Late_evening_jam_counts_for_the_local_day_not_the_UTC_day()
    {
        var clock = TestClock.At(TestClock.TuesdayMorning);
        // 03:30 UTC on Jan 16 is 22:30 on Jan 15 in Detroit.
        Assert.Equal(new DateOnly(2026, 1, 15), clock.DayOf(Utc(2026, 1, 16, 3, 30)));
    }

    [Fact]
    public void Today_uses_the_floor_time_zone()
    {
        // 02:00 UTC Wed 25 Nov is still Tue 24 Nov (21:00) on the floor.
        var clock = TestClock.At(new DateTimeOffset(2026, 11, 25, 2, 0, 0, TimeSpan.Zero));
        Assert.Equal(new DateOnly(2026, 11, 24), clock.Today);
    }

    [Fact]
    public void Shift_times_can_be_changed_in_settings()
    {
        var clock = TestClock.At(TestClock.TuesdayMorning, new() { FirstShiftStart = new(5, 0), SecondShiftStart = new(13, 0), SecondShiftEnd = new(21, 0) });
        Assert.Equal(Shift.First, clock.ShiftOf(Utc(2026, 1, 15, 10, 30)));   // 05:30 EST
        Assert.Equal(Shift.Second, clock.ShiftOf(Utc(2026, 1, 15, 18, 30)));  // 13:30 EST
    }
}
