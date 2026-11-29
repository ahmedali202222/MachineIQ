using MachineIQ.Api.Contracts;
using MachineIQ.Api.Services;
using Microsoft.AspNetCore.Mvc;

namespace MachineIQ.Api.Controllers;

/// <summary>Downtime reports: today on the floor, and summaries over a range of days.</summary>
[ApiController]
[Route("api/reports")]
public class ReportsController(ReportService reports) : ControllerBase
{
    [HttpGet("today")]
    public Task<TodayDto> Today(CancellationToken ct) => reports.TodayAsync(ct);

    /// <summary>The last <paramref name="days"/> floor days (1 to 366), for the whole floor or one machine.</summary>
    [HttpGet("summary")]
    public async Task<ActionResult<SummaryDto>> Summary([FromQuery] int days = 7, [FromQuery] string? machineId = null, CancellationToken ct = default)
    {
        if (days is < 1 or > 366)
        {
            ModelState.AddModelError(nameof(days), "Pick between 1 and 366 days.");
            return ValidationProblem(ModelState);
        }
        return await reports.SummaryAsync(days, machineId?.ToUpperInvariant(), ct);
    }
}
