using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RRHHGM.Data;
using RRHHGM.Data.Entities;

namespace RRHHGM.Controllers;

[ApiController]
[Route("api/[controller]")]
public class DireccionController : ControllerBase
{
    private readonly RRHHContext _context;

    public DireccionController(RRHHContext context)
    {
        _context = context;
    }

    [HttpGet]
    public async Task<ActionResult<IEnumerable<Direccion>>> GetAll()
    {
        var data = await _context.Direccions
            .AsNoTracking()
            .ToListAsync();

        return Ok(data);
    }

    [HttpGet("{personaCedula:long}/{idDireccion:int}")]
    public async Task<ActionResult<Direccion>> GetByKey(long personaCedula, int idDireccion)
    {
        var item = await _context.Direccions
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.PersonaCedula == personaCedula && x.IdDireccion == idDireccion);

        if (item is null)
            return NotFound(new { mensaje = "Dirección no encontrada" });

        return Ok(item);
    }

    [HttpGet("persona/{personaCedula:long}")]
    public async Task<ActionResult<IEnumerable<Direccion>>> GetByPersona(long personaCedula)
    {
        var data = await _context.Direccions
            .AsNoTracking()
            .Where(x => x.PersonaCedula == personaCedula)
            .ToListAsync();

        return Ok(data);
    }

    [HttpPost]
    public async Task<ActionResult<Direccion>> Create([FromBody] Direccion model)
    {
        if (model is null)
            return BadRequest(new { mensaje = "Body inválido" });

        var exists = await _context.Direccions.AnyAsync(x =>
            x.PersonaCedula == model.PersonaCedula && x.IdDireccion == model.IdDireccion);

        if (exists)
            return Conflict(new { mensaje = "Ya existe una Dirección con esa llave (Persona_Cedula + idDireccion)" });

        var personaExists = await _context.Personas.AnyAsync(p => p.Cedula == model.PersonaCedula);
        if (!personaExists)
            return BadRequest(new { mensaje = "Persona_Cedula no existe (FK inválida)" });

        var distritoExists = await _context.Distritos.AnyAsync(d => d.IsDistrito == model.DistritoIsDistrito);
        if (!distritoExists)
            return BadRequest(new { mensaje = "Distrito_isDistrito no existe (FK inválida)" });

        _context.Direccions.Add(model);
        await _context.SaveChangesAsync();

        return CreatedAtAction(nameof(GetByKey),
            new { personaCedula = model.PersonaCedula, idDireccion = model.IdDireccion },
            model);
    }

    [HttpPut("{personaCedula:long}/{idDireccion:int}")]
    public async Task<IActionResult> Update(long personaCedula, int idDireccion, [FromBody] Direccion model)
    {
        if (model is null)
            return BadRequest(new { mensaje = "Body inválido" });

        if (personaCedula != model.PersonaCedula || idDireccion != model.IdDireccion)
            return BadRequest(new { mensaje = "La llave de la ruta no coincide con la del body" });

        var exists = await _context.Direccions.AnyAsync(x =>
            x.PersonaCedula == personaCedula && x.IdDireccion == idDireccion);

        if (!exists)
            return NotFound(new { mensaje = "Dirección no encontrada" });

        var personaExists = await _context.Personas.AnyAsync(p => p.Cedula == model.PersonaCedula);
        if (!personaExists)
            return BadRequest(new { mensaje = "Persona_Cedula no existe (FK inválida)" });

        var distritoExists = await _context.Distritos.AnyAsync(d => d.IsDistrito == model.DistritoIsDistrito);
        if (!distritoExists)
            return BadRequest(new { mensaje = "Distrito_isDistrito no existe (FK inválida)" });

        _context.Entry(model).State = EntityState.Modified;

        try
        {
            await _context.SaveChangesAsync();
            return NoContent();
        }
        catch (DbUpdateException)
        {
            return BadRequest(new { mensaje = "No se pudo actualizar la Dirección" });
        }
    }

    [HttpDelete("{personaCedula:long}/{idDireccion:int}")]
    public async Task<IActionResult> Delete(long personaCedula, int idDireccion)
    {
        var item = await _context.Direccions
            .FirstOrDefaultAsync(x => x.PersonaCedula == personaCedula && x.IdDireccion == idDireccion);

        if (item is null)
            return NotFound(new { mensaje = "Dirección no encontrada" });

        _context.Direccions.Remove(item);

        try
        {
            await _context.SaveChangesAsync();
            return NoContent();
        }
        catch (DbUpdateException)
        {
            return BadRequest(new { mensaje = "No se pudo eliminar la Dirección" });
        }
    }
}