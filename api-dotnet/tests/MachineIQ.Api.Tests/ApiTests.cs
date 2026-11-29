using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using MachineIQ.Api.Contracts;
using MachineIQ.Api.Domain;
using Microsoft.AspNetCore.Mvc;

namespace MachineIQ.Api.Tests;

/// <summary>End-to-end: HTTP request → controller → service → EF Core → real database → JSON back.</summary>
public class ApiTests : IClassFixture<ApiFactory>, IAsyncLifetime
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    private readonly ApiFactory _factory;
    private readonly HttpClient _http;

    public ApiTests(ApiFactory factory)
    {
        _factory = factory;
        _http = factory.CreateClient();
    }

    // Every test starts from an empty jam log at the same moment.
    public async Task InitializeAsync()
    {
        _factory.Time.Now = TestClock.TuesdayMorning;
        foreach (var jam in await Get<List<JamDto>>("/api/jams?take=1000"))
            (await _http.DeleteAsync($"/api/jams/{jam.Id}")).EnsureSuccessStatusCode();
        foreach (var note in await Get<List<NoteDto>>("/api/notes"))
            (await _http.DeleteAsync($"/api/notes/{note.Id}")).EnsureSuccessStatusCode();
    }

    public Task DisposeAsync() => Task.CompletedTask;

    private async Task<T> Get<T>(string url)
    {
        var response = await _http.GetAsync(url);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<T>(Json))!;
    }

    private async Task<LogJamResult> LogJam(string machine, string problem, int secs = 60, string? fix = null, DateTimeOffset? at = null)
    {
        var response = await _http.PostAsJsonAsync("/api/jams",
            new LogJamRequest { MachineId = machine, Problem = problem, DurationSeconds = secs, FixUsed = fix, OccurredAt = at }, Json);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<LogJamResult>(Json))!;
    }

    [Fact]
    public async Task Lists_the_13_machines_on_the_floor_with_their_problems()
    {
        var machines = await Get<List<MachineDto>>("/api/machines");

        Assert.Equal(13, machines.Count);
        Assert.Equal(9, machines.Count(m => m.Type == MachineType.FlowMaster));
        var ink = Assert.Single(machines, m => m.Id == "INK-01");
        Assert.Equal("INS-01", ink.FeedsMachineId);
        Assert.Contains("Nozzle clog", ink.Problems);
    }

    [Fact]
    public async Task Unknown_machine_is_404()
    {
        Assert.Equal(HttpStatusCode.NotFound, (await _http.GetAsync("/api/machines/FM-42")).StatusCode);
        Assert.Equal("FM-03", (await Get<MachineDto>("/api/machines/fm-03")).Id);
    }

    [Fact]
    public async Task Logging_the_same_jam_three_times_returns_the_repeat_alert()
    {
        await LogJam("FM-05", "Front table jam");
        var second = await LogJam("FM-05", "Front table jam");
        var third = await LogJam("FM-05", "Front table jam");

        Assert.False(second.RepeatAlert);
        Assert.True(third.RepeatAlert);
        Assert.Equal(3, third.SameJamToday);
        Assert.Equal(Shift.First, third.Jam.Shift);
        Assert.Equal(new DateOnly(2026, 11, 24), third.Jam.FloorDay);
    }

    [Fact]
    public async Task Wrong_problem_for_the_machine_is_a_400_that_says_which_field()
    {
        var response = await _http.PostAsJsonAsync("/api/jams", new { machineId = "FM-01", problem = "Nozzle clog", durationSeconds = 30 });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>(Json);
        Assert.Contains("Problem", problem!.Errors.Keys);
    }

    [Fact]
    public async Task Missing_fields_and_bad_durations_are_rejected_by_validation()
    {
        var response = await _http.PostAsJsonAsync("/api/jams", new { machineId = "", problem = "Doubles", durationSeconds = -5 });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>(Json);
        Assert.Contains("MachineId", problem!.Errors.Keys);
        Assert.Contains("DurationSeconds", problem.Errors.Keys);
    }

    [Fact]
    public async Task Jams_can_be_filtered_and_deleted()
    {
        var keep = await LogJam("FM-02", "Doubles");
        var remove = await LogJam("FM-02", "Envelope jam");
        await LogJam("FM-03", "Doubles");

        var fm2 = await Get<List<JamDto>>("/api/jams?machineId=fm-02");
        Assert.Equal(2, fm2.Count);
        Assert.Equal(remove.Jam.Id, fm2[0].Id); // newest first

        Assert.Equal(HttpStatusCode.NoContent, (await _http.DeleteAsync($"/api/jams/{remove.Jam.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _http.DeleteAsync($"/api/jams/{remove.Jam.Id}")).StatusCode);
        Assert.Equal(keep.Jam.Id, Assert.Single(await Get<List<JamDto>>("/api/jams?machineId=FM-02")).Id);
    }

    [Fact]
    public async Task Today_report_shows_totals_longest_jam_and_what_is_repeating()
    {
        await LogJam("FM-05", "Front table jam", 100);
        await LogJam("FM-05", "Front table jam", 200);
        await LogJam("FM-05", "Front table jam", 150);
        await LogJam("INK-02", "Nozzle clog", 600);
        await LogJam("FM-01", "Doubles", 50, at: TestClock.TuesdayMorning.AddDays(-1)); // yesterday: not counted

        var today = await Get<TodayDto>("/api/reports/today");

        Assert.Equal(4, today.TotalJams);
        Assert.Equal(1050, today.TotalSeconds);
        Assert.Equal("INK-02", today.Longest!.MachineId);
        Assert.Equal("INK-02", today.ByMachine[0].Name); // most downtime first
        var repeat = Assert.Single(today.RepeatingNow);
        Assert.Equal(("FM-05", "Front table jam", 3), (repeat.MachineId, repeat.Problem, repeat.Times));
    }

    [Fact]
    public async Task Summary_groups_downtime_and_finds_repeat_days_and_top_fixes()
    {
        var now = TestClock.TuesdayMorning;
        // Monday: FM-05 front table jam 3 times (a repeat day), fixed by resetting the table twice.
        await LogJam("FM-05", "Front table jam", 120, "Reset the front table", now.AddDays(-1));
        await LogJam("FM-05", "Front table jam", 120, "Reset the front table", now.AddDays(-1));
        await LogJam("FM-05", "Front table jam", 120, "Pull the jammed piece", now.AddDays(-1));
        // Tuesday: same jam 3 times again, plus an envelope jam on second shift.
        await LogJam("FM-05", "Front table jam", 60, at: now);
        await LogJam("FM-05", "Front table jam", 60, at: now);
        await LogJam("FM-05", "Front table jam", 60, at: now);
        _factory.Time.Now = now.AddHours(5); // 15:00 on the floor
        await LogJam("FM-07", "Envelope jam", 900, "Fresh box of envelopes");

        var week = await Get<SummaryDto>("/api/reports/summary?days=7");

        Assert.Equal(7, week.TotalJams);
        Assert.Equal(1440, week.TotalSeconds);
        Assert.Equal(new DateOnly(2026, 11, 18), week.From);
        Assert.Equal("Envelope jam", week.ByProblem[0].Name);   // 900 s beats 540 s
        Assert.Equal(6, week.ByMachine.Single(r => r.Name == "FM-05").Jams);
        Assert.Equal(1, week.ByShift.Single(r => r.Name == "Second").Jams);

        var repeat = Assert.Single(week.RepeatJams);
        Assert.Equal(("FM-05", "Front table jam", 2), (repeat.MachineId, repeat.Problem, repeat.Days));

        var topFix = week.TopFixes.Single(f => f.Problem == "Front table jam");
        Assert.Equal(("Reset the front table", 2), (topFix.Fix, topFix.Times));

        var oneMachine = await Get<SummaryDto>("/api/reports/summary?days=1&machineId=FM-07");
        Assert.Equal(1, oneMachine.TotalJams);
        Assert.Empty(oneMachine.RepeatJams);
    }

    [Fact]
    public async Task Summary_days_must_be_in_range()
    {
        Assert.Equal(HttpStatusCode.BadRequest, (await _http.GetAsync("/api/reports/summary?days=0")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await _http.GetAsync("/api/reports/summary?days=400")).StatusCode);
    }

    [Fact]
    public async Task Crew_notes_are_shared_and_machine_notes_include_the_general_ones()
    {
        async Task<HttpResponseMessage> Add(object note) => await _http.PostAsJsonAsync("/api/notes", note);

        Assert.Equal(HttpStatusCode.Created, (await Add(new { machineType = "FlowMaster", problem = "Doubles", text = "Fan the stack first" })).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await Add(new { machineType = "FlowMaster", problem = "Doubles", machineId = "fm-05", text = "FM-05 separator is worn", author = "Ack" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Add(new { machineType = "Inkjet", problem = "Doubles", text = "wrong machine type" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Add(new { machineType = "Inkjet", problem = "Low ink", machineId = "FM-01", text = "FM-01 isn't an inkjet" })).StatusCode);

        var fm5 = await Get<List<NoteDto>>("/api/notes?problem=Doubles&machineId=FM-05");
        var fm6 = await Get<List<NoteDto>>("/api/notes?problem=Doubles&machineId=FM-06");

        Assert.Equal(2, fm5.Count);
        Assert.Equal("FM-05", fm5.Single(n => n.Author == "Ack").MachineId);
        Assert.Equal("Fan the stack first", Assert.Single(fm6).Text);
    }

    [Fact]
    public async Task Health_check_reaches_the_database()
    {
        var response = await _http.GetAsync("/health");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Healthy", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Publishes_an_OpenAPI_description()
    {
        var doc = await _http.GetStringAsync("/openapi/v1.json");
        Assert.Contains("/api/jams", doc);
    }
}
