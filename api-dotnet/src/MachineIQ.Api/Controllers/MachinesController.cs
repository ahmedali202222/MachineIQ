using MachineIQ.Api.Contracts;
using MachineIQ.Api.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace MachineIQ.Api.Controllers;

/// <summary>The machines on the floor and the problems each one can have.</summary>
[ApiController]
[Route("api/machines")]
public class MachinesController(MachineIqDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<IEnumerable<MachineDto>> List(CancellationToken ct)
    {
        var machines = await db.Machines.AsNoTracking().OrderBy(m => m.Id).ToListAsync(ct);
        return machines.Select(MachineDto.From);
    }

    [HttpGet("{id}")]
    public async Task<ActionResult<MachineDto>> Get(string id, CancellationToken ct)
    {
        var key = id.ToUpperInvariant();
        var machine = await db.Machines.AsNoTracking().FirstOrDefaultAsync(m => m.Id == key, ct);
        return machine is null ? NotFound() : MachineDto.From(machine);
    }
}
