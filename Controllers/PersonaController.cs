using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RRHHGM.Data;
using RRHHGM.Data.Entities;

namespace RRHHGM.Controllers;

[ApiController]
[Route("api/[controller]")]
public class PersonaController : ControllerBase
{
    private readonly RRHHContext _context;

    public PersonaController(RRHHContext context)
    {
        _context = context;
    }

    [HttpGet]
    public async Task<ActionResult<IEnumerable<Persona>>> GetAll()
    {
        var data = await _context.Personas
            .AsNoTracking()
            .ToListAsync();

        return Ok(data);
    }

    [HttpGet("{cedula:long}")]
    public async Task<ActionResult<Persona>> GetByCedula(long cedula)
    {
        var item = await _context.Personas
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.Cedula == cedula);

        if (item is null)
            return NotFound(new { mensaje = "Persona no encontrada" });

        return Ok(item);
    }

    [HttpPost]
    public async Task<ActionResult<Persona>> Create([FromBody] Persona model)
    {
        if (model is null)
            return BadRequest(new { mensaje = "Body inválido" });

        var exists = await _context.Personas.AnyAsync(x => x.Cedula == model.Cedula);
        if (exists)
            return Conflict(new { mensaje = "Ya existe una Persona con esa cédula" });

        _context.Personas.Add(model);
        await _context.SaveChangesAsync();

        return CreatedAtAction(nameof(GetByCedula), new { cedula = model.Cedula }, model);
    }

    [HttpPut("{cedula:long}")]
    public async Task<IActionResult> Update(long cedula, [FromBody] Persona model)
    {
        if (model is null)
            return BadRequest(new { mensaje = "Body inválido" });

        if (cedula != model.Cedula)
            return BadRequest(new { mensaje = "La cédula de la ruta no coincide con la del body" });

        var exists = await _context.Personas.AnyAsync(x => x.Cedula == cedula);
        if (!exists)
            return NotFound(new { mensaje = "Persona no encontrada" });

        _context.Entry(model).State = EntityState.Modified;

        try
        {
            await _context.SaveChangesAsync();
            return NoContent();
        }
        catch (DbUpdateException)
        {
            return BadRequest(new { mensaje = "No se pudo actualizar la Persona" });
        }
    }

    [HttpDelete("{cedula:long}")]
    public async Task<IActionResult> Delete(long cedula)
    {
        var item = await _context.Personas.FirstOrDefaultAsync(x => x.Cedula == cedula);
        if (item is null)
            return NotFound(new { mensaje = "Persona no encontrada" });

        _context.Personas.Remove(item);

        try
        {
            await _context.SaveChangesAsync();
            return NoContent();
        }
        catch (DbUpdateException)
        {
            return BadRequest(new { mensaje = "No se pudo eliminar. Puede estar relacionada con colaborador, dirección, teléfono o correo." });
        }
    }
}