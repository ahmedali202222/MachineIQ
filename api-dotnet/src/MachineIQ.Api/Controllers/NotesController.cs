using MachineIQ.Api.Contracts;
using MachineIQ.Api.Domain;
using MachineIQ.Api.Services;
using Microsoft.AspNetCore.Mvc;

namespace MachineIQ.Api.Controllers;

/// <summary>Shared crew notes on problems.</summary>
[ApiController]
[Route("api/notes")]
public class NotesController(NoteService notes) : ControllerBase
{
    [HttpGet]
    public Task<IReadOnlyList<NoteDto>> List(
        [FromQuery] MachineType? machineType,
        [FromQuery] string? problem,
        [FromQuery] string? machineId,
        CancellationToken ct) =>
        notes.ListAsync(machineType, problem, machineId?.ToUpperInvariant(), ct);

    [HttpPost]
    [ProducesResponseType<NoteDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<NoteDto>> Add(CreateNoteRequest request, CancellationToken ct)
    {
        var note = await notes.AddAsync(request, ct);
        return Created($"/api/notes/{note.Id}", note);
    }

    [HttpDelete("{id:long}")]
    public async Task<IActionResult> Delete(long id, CancellationToken ct) =>
        await notes.DeleteAsync(id, ct) ? NoContent() : NotFound();
}
