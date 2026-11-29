using MachineIQ.Api.Contracts;
using MachineIQ.Api.Data;
using MachineIQ.Api.Domain;
using MachineIQ.Api.Services;
using Microsoft.Extensions.Options;

namespace MachineIQ.Api.Tests;

/// <summary>The jam rules, tested against an in-memory list instead of a database.</summary>
public class JamServiceTests
{
    private sealed class FakeJamRepository : IJamRepository
    {
        public List<JamEvent> Saved { get; } = [];

        public Task<Machine?> FindMachineAsync(string machineId, CancellationToken ct = default) =>
            Task.FromResult(ProblemCatalog.FloorMachines.FirstOrDefault(m => m.Id == machineId));

        public Task<int> CountSameJamAsync(DateOnly day, string machineId, string problem, CancellationToken ct = default) =>
            Task.FromResult(Saved.Count(j => j.FloorDay == day && j.MachineId == machineId && j.Problem == problem));

        public Task AddAsync(JamEvent jam, CancellationToken ct = default)
        {
            jam.Id = Saved.Count + 1;
            Saved.Add(jam);
            return Task.CompletedTask;
        }

        public Task<JamEvent?> FindAsync(long id, CancellationToken ct = default) => Task.FromResult(Saved.FirstOrDefault(j => j.Id == id));

        public Task RemoveAsync(JamEvent jam, CancellationToken ct = default)
        {
            Saved.Remove(jam);
            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<JamEvent>> ListAsync(JamQuery query, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<JamEvent>>(Saved);
    }

    private readonly FakeJamRepository _repo = new();
    private readonly JamService _service;

    public JamServiceTests()
    {
        var options = Options.Create(new FloorOptions());
        _service = new JamService(_repo, TestClock.At(TestClock.TuesdayMorning), options);
    }

    private static LogJamRequest Jam(string machine = "FM-05", string problem = "Front table jam", int secs = 120, DateTimeOffset? at = null) =>
        new() { MachineId = machine, Problem = problem, DurationSeconds = secs, OccurredAt = at };

    [Fact]
    public async Task Third_same_jam_on_the_same_machine_in_a_day_raises_the_repeat_alert()
    {
        var first = await _service.LogAsync(Jam());
        var second = await _service.LogAsync(Jam());
        var third = await _service.LogAsync(Jam());

        Assert.False(first.RepeatAlert);
        Assert.False(second.RepeatAlert);
        Assert.True(third.RepeatAlert);
        Assert.Equal(3, third.SameJamToday);
        Assert.Equal("3rd front table jam on FM-05 today. The quick fix isn't holding: check the real causes.", third.Message);
    }

    [Fact]
    public async Task Different_machine_or_different_problem_does_not_count_toward_a_repeat()
    {
        await _service.LogAsync(Jam("FM-05", "Front table jam"));
        await _service.LogAsync(Jam("FM-05", "Doubles"));
        var other = await _service.LogAsync(Jam("FM-06", "Front table jam"));
        var same = await _service.LogAsync(Jam("FM-05", "Front table jam"));

        Assert.Equal(1, other.SameJamToday);
        Assert.Equal(2, same.SameJamToday);
        Assert.False(same.RepeatAlert);
    }

    [Fact]
    public async Task Jams_from_yesterday_do_not_count_toward_todays_repeat()
    {
        var yesterday = TestClock.TuesdayMorning.AddDays(-1);
        await _service.LogAsync(Jam(at: yesterday));
        await _service.LogAsync(Jam(at: yesterday));
        var today = await _service.LogAsync(Jam());

        Assert.Equal(1, today.SameJamToday);
        Assert.False(today.RepeatAlert);
    }

    [Fact]
    public async Task Something_broke_is_a_maintenance_call_and_never_a_repeat_jam()
    {
        LogJamResult? last = null;
        for (var i = 0; i < 4; i++) last = await _service.LogAsync(Jam(problem: ProblemCatalog.SomethingBroke));

        Assert.Equal(4, last!.SameJamToday);
        Assert.False(last.RepeatAlert);
    }

    [Fact]
    public async Task Machine_ids_are_matched_without_caring_about_case_or_spaces()
    {
        var result = await _service.LogAsync(Jam(machine: " fm-05 "));
        Assert.Equal("FM-05", result.Jam.MachineId);
    }

    [Fact]
    public async Task Records_the_floor_day_shift_and_fix()
    {
        var result = await _service.LogAsync(new LogJamRequest
        {
            MachineId = "INK-01", Problem = "Nozzle clog", DurationSeconds = 300, FixUsed = "  Purge the head  ", LoggedBy = "",
        });

        Assert.Equal(new DateOnly(2026, 11, 24), result.Jam.FloorDay);
        Assert.Equal(Shift.First, result.Jam.Shift);
        Assert.Equal("Purge the head", result.Jam.FixUsed);
        Assert.Null(result.Jam.LoggedBy);
    }

    [Fact]
    public async Task Unknown_machine_is_rejected()
    {
        var ex = await Assert.ThrowsAsync<FloorRuleException>(() => _service.LogAsync(Jam(machine: "FM-99")));
        Assert.Equal(nameof(LogJamRequest.MachineId), ex.Field);
        Assert.Empty(_repo.Saved);
    }

    [Theory]
    [InlineData("FM-01", "Nozzle clog")]      // inkjet problem on a FlowMaster
    [InlineData("INK-01", "Front table jam")] // FlowMaster problem on an inkjet
    [InlineData("FM-01", "Made up jam")]
    public async Task Problem_must_belong_to_that_kind_of_machine(string machine, string problem)
    {
        var ex = await Assert.ThrowsAsync<FloorRuleException>(() => _service.LogAsync(Jam(machine, problem)));
        Assert.Equal(nameof(LogJamRequest.Problem), ex.Field);
    }

    [Fact]
    public async Task Jams_in_the_future_are_rejected()
    {
        var ex = await Assert.ThrowsAsync<FloorRuleException>(() => _service.LogAsync(Jam(at: TestClock.TuesdayMorning.AddHours(1))));
        Assert.Equal(nameof(LogJamRequest.OccurredAt), ex.Field);
    }

    [Fact]
    public async Task Offline_jams_can_be_synced_up_to_a_week_late_but_no_more()
    {
        await _service.LogAsync(Jam(at: TestClock.TuesdayMorning.AddDays(-6)));
        await Assert.ThrowsAsync<FloorRuleException>(() => _service.LogAsync(Jam(at: TestClock.TuesdayMorning.AddDays(-8))));
        Assert.Single(_repo.Saved);
    }

    [Fact]
    public void Repeat_threshold_comes_from_settings()
    {
        var strict = new JamService(_repo, TestClock.At(TestClock.TuesdayMorning), Options.Create(new FloorOptions { RepeatJamThreshold = 2 }));
        Assert.True(strict.IsRepeat("Doubles", 2));
        Assert.False(_service.IsRepeat("Doubles", 2));
    }

    [Theory]
    [InlineData(1, "1st")]
    [InlineData(2, "2nd")]
    [InlineData(3, "3rd")]
    [InlineData(4, "4th")]
    [InlineData(11, "11th")]
    [InlineData(12, "12th")]
    [InlineData(13, "13th")]
    [InlineData(21, "21st")]
    [InlineData(22, "22nd")]
    [InlineData(111, "111th")]
    public void Ordinal_words(int n, string expected) => Assert.Equal(expected, JamService.Ordinal(n));
}
