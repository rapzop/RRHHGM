using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RRHHGM.Data;
using RRHHGM.Data.Entities;

namespace RRHHGM.Controllers;

[ApiController]
[Route("api/[controller]")]
public class CorreoElectronicoController : ControllerBase
{
    private readonly RRHHContext _context;

    public CorreoElectronicoController(RRHHContext context)
    {
        _context = context;
    }

    [HttpGet]
    public async Task<ActionResult<IEnumerable<CorreoElectronico>>> GetAll()
    {
        var data = await _context.CorreoElectronicos
            .AsNoTracking()
            .ToListAsync();

        return Ok(data);
    }

    [HttpGet("{personaCedula:long}/{correo}")]
    public async Task<ActionResult<CorreoElectronico>> GetByKey(long personaCedula, string correo)
    {
        var item = await _context.CorreoElectronicos
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.PersonaCedula == personaCedula && x.CorreoElectronico1 == correo);

        if (item is null)
            return NotFound(new { mensaje = "Correo electrónico no encontrado" });

        return Ok(item);
    }

    [HttpGet("persona/{personaCedula:long}")]
    public async Task<ActionResult<IEnumerable<CorreoElectronico>>> GetByPersona(long personaCedula)
    {
        var data = await _context.CorreoElectronicos
            .AsNoTracking()
            .Where(x => x.PersonaCedula == personaCedula)
            .ToListAsync();

        return Ok(data);
    }

    [HttpPost]
    public async Task<ActionResult<CorreoElectronico>> Create([FromBody] CorreoElectronico model)
    {
        if (model is null)
            return BadRequest(new { mensaje = "Body inválido" });

        var exists = await _context.CorreoElectronicos.AnyAsync(x =>
            x.PersonaCedula == model.PersonaCedula && x.CorreoElectronico1 == model.CorreoElectronico1);

        if (exists)
            return Conflict(new { mensaje = "Ya existe un correo con esa llave (Persona_Cedula + CorreoElectronico)" });

        var personaExists = await _context.Personas.AnyAsync(p => p.Cedula == model.PersonaCedula);
        if (!personaExists)
            return BadRequest(new { mensaje = "Persona_Cedula no existe (FK inválida)" });

        var tipoExists = await _context.Tiposcorreoelectronicos.AnyAsync(t =>
            t.IdTiposCorreoElectronico == model.TiposCorreoElectronicoIdTiposCorreoElectronico);

        if (!tipoExists)
            return BadRequest(new { mensaje = "TiposCorreoElectronico_idTiposCorreoElectronico no existe (FK inválida)" });

        _context.CorreoElectronicos.Add(model);
        await _context.SaveChangesAsync();

        return CreatedAtAction(nameof(GetByKey),
            new { personaCedula = model.PersonaCedula, correo = model.CorreoElectronico1 },
            model);
    }

    [HttpPut("{personaCedula:long}/{correo}")]
    public async Task<IActionResult> Update(long personaCedula, string correo, [FromBody] CorreoElectronico model)
    {
        if (model is null)
            return BadRequest(new { mensaje = "Body inválido" });

        if (personaCedula != model.PersonaCedula || correo != model.CorreoElectronico1)
            return BadRequest(new { mensaje = "La llave de la ruta no coincide con la del body" });

        var exists = await _context.CorreoElectronicos.AnyAsync(x =>
            x.PersonaCedula == personaCedula && x.CorreoElectronico1 == correo);

        if (!exists)
            return NotFound(new { mensaje = "Correo electrónico no encontrado" });

        var personaExists = await _context.Personas.AnyAsync(p => p.Cedula == model.PersonaCedula);
        if (!personaExists)
            return BadRequest(new { mensaje = "Persona_Cedula no existe (FK inválida)" });

        var tipoExists = await _context.Tiposcorreoelectronicos.AnyAsync(t =>
            t.IdTiposCorreoElectronico == model.TiposCorreoElectronicoIdTiposCorreoElectronico);

        if (!tipoExists)
            return BadRequest(new { mensaje = "TiposCorreoElectronico_idTiposCorreoElectronico no existe (FK inválida)" });

        _context.Entry(model).State = EntityState.Modified;

        try
        {
            await _context.SaveChangesAsync();
            return NoContent();
        }
        catch (DbUpdateException)
        {
            return BadRequest(new { mensaje = "No se pudo actualizar el correo electrónico" });
        }
    }

    [HttpDelete("{personaCedula:long}/{correo}")]
    public async Task<IActionResult> Delete(long personaCedula, string correo)
    {
        var item = await _context.CorreoElectronicos
            .FirstOrDefaultAsync(x => x.PersonaCedula == personaCedula && x.CorreoElectronico1 == correo);

        if (item is null)
            return NotFound(new { mensaje = "Correo electrónico no encontrado" });

        _context.CorreoElectronicos.Remove(item);

        try
        {
            await _context.SaveChangesAsync();
            return NoContent();
        }
        catch (DbUpdateException)
        {
            return BadRequest(new { mensaje = "No se pudo eliminar el correo electrónico" });
        }
    }
}