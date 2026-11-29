using MachineIQ.Api.Contracts;
using MachineIQ.Api.Data;
using MachineIQ.Api.Services;
using Microsoft.AspNetCore.Mvc;

namespace MachineIQ.Api.Controllers;

/// <summary>Log jams from the phone helper and look them up.</summary>
[ApiController]
[Route("api/jams")]
public class JamsController(JamService jams) : ControllerBase
{
    /// <summary>Log a cleared jam. The response says whether it's now a repeat jam.</summary>
    [HttpPost]
    [ProducesResponseType<LogJamResult>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<LogJamResult>> Log(LogJamRequest request, CancellationToken ct)
    {
        var result = await jams.LogAsync(request, ct);
        return Created($"/api/jams/{result.Jam.Id}", result);
    }

    /// <summary>Recent jams, newest first. Filter by machine, problem and floor day range.</summary>
    [HttpGet]
    public Task<IReadOnlyList<JamDto>> List(
        [FromQuery] string? machineId,
        [FromQuery] string? problem,
        [FromQuery] DateOnly? from,
        [FromQuery] DateOnly? to,
        [FromQuery] int take = 100,
        CancellationToken ct = default) =>
        jams.ListAsync(new JamQuery(machineId?.ToUpperInvariant(), problem, from, to, take), ct);

    /// <summary>Remove a jam logged by mistake.</summary>
    [HttpDelete("{id:long}")]
    public async Task<IActionResult> Delete(long id, CancellationToken ct) =>
        await jams.DeleteAsync(id, ct) ? NoContent() : NotFound();
}
