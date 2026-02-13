using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RRHHGM.Data;
using RRHHGM.Data.Entities;

namespace RRHHGM.Controllers;

[ApiController]
[Route("api/[controller]")]
public class TelefonoController : ControllerBase
{
    private readonly RRHHContext _context;

    public TelefonoController(RRHHContext context)
    {
        _context = context;
    }

    [HttpGet]
    public async Task<ActionResult<IEnumerable<Telefono>>> GetAll()
    {
        var data = await _context.Telefonos
            .AsNoTracking()
            .ToListAsync();

        return Ok(data);
    }

    [HttpGet("{personaCedula:long}/{numeroTelefono}")]
    public async Task<ActionResult<Telefono>> GetByKey(long personaCedula, string numeroTelefono)
    {
        var item = await _context.Telefonos
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.PersonaCedula == personaCedula && x.NumeroTelefono == numeroTelefono);

        if (item is null)
            return NotFound(new { mensaje = "Teléfono no encontrado" });

        return Ok(item);
    }

    [HttpGet("persona/{personaCedula:long}")]
    public async Task<ActionResult<IEnumerable<Telefono>>> GetByPersona(long personaCedula)
    {
        var data = await _context.Telefonos
            .AsNoTracking()
            .Where(x => x.PersonaCedula == personaCedula)
            .ToListAsync();

        return Ok(data);
    }

    [HttpPost]
    public async Task<ActionResult<Telefono>> Create([FromBody] Telefono model)
    {
        if (model is null)
            return BadRequest(new { mensaje = "Body inválido" });

        var personaExists = await _context.Personas.AnyAsync(p => p.Cedula == model.PersonaCedula);
        if (!personaExists)
            return BadRequest(new { mensaje = "Persona_Cedula no existe (FK inválida)" });

        var tipoExists = await _context.Tipostelefonos.AnyAsync(t => t.IdTiposTelefono == model.TiposTelefonoIdTiposTelefono);
        if (!tipoExists)
            return BadRequest(new { mensaje = "TiposTelefono_idTiposTelefono no existe (FK inválida)" });

        var numeroExists = await _context.Telefonos.AnyAsync(x => x.NumeroTelefono == model.NumeroTelefono);
        if (numeroExists)
            return Conflict(new { mensaje = "Ese número ya está registrado" });

        if (!string.IsNullOrWhiteSpace(model.TelefonoEmergencia))
        {
            var emergenciaExists = await _context.Telefonos.AnyAsync(x => x.TelefonoEmergencia == model.TelefonoEmergencia);
            if (emergenciaExists)
                return Conflict(new { mensaje = "Ese teléfono de emergencia ya está registrado" });
        }

        _context.Telefonos.Add(model);
        await _context.SaveChangesAsync();

        return CreatedAtAction(nameof(GetByKey),
            new { personaCedula = model.PersonaCedula, numeroTelefono = model.NumeroTelefono },
            model);
    }

    [HttpPut("{personaCedula:long}/{numeroTelefono}")]
    public async Task<IActionResult> Update(long personaCedula, string numeroTelefono, [FromBody] Telefono model)
    {
        if (model is null)
            return BadRequest(new { mensaje = "Body inválido" });

        if (personaCedula != model.PersonaCedula || numeroTelefono != model.NumeroTelefono)
            return BadRequest(new { mensaje = "La llave de la ruta no coincide con la del body" });

        var exists = await _context.Telefonos.AnyAsync(x => x.PersonaCedula == personaCedula && x.NumeroTelefono == numeroTelefono);
        if (!exists)
            return NotFound(new { mensaje = "Teléfono no encontrado" });

        var personaExists = await _context.Personas.AnyAsync(p => p.Cedula == model.PersonaCedula);
        if (!personaExists)
            return BadRequest(new { mensaje = "Persona_Cedula no existe (FK inválida)" });

        var tipoExists = await _context.Tipostelefonos.AnyAsync(t => t.IdTiposTelefono == model.TiposTelefonoIdTiposTelefono);
        if (!tipoExists)
            return BadRequest(new { mensaje = "TiposTelefono_idTiposTelefono no existe (FK inválida)" });

        if (!string.IsNullOrWhiteSpace(model.TelefonoEmergencia))
        {
            var emergenciaExists = await _context.Telefonos.AnyAsync(x =>
                x.TelefonoEmergencia == model.TelefonoEmergencia &&
                !(x.PersonaCedula == model.PersonaCedula && x.NumeroTelefono == model.NumeroTelefono));

            if (emergenciaExists)
                return Conflict(new { mensaje = "Ese teléfono de emergencia ya está registrado" });
        }

        _context.Entry(model).State = EntityState.Modified;

        try
        {
            await _context.SaveChangesAsync();
            return NoContent();
        }
        catch (DbUpdateException)
        {
            return BadRequest(new { mensaje = "No se pudo actualizar el Teléfono" });
        }
    }

    [HttpDelete("{personaCedula:long}/{numeroTelefono}")]
    public async Task<IActionResult> Delete(long personaCedula, string numeroTelefono)
    {
        var item = await _context.Telefonos
            .FirstOrDefaultAsync(x => x.PersonaCedula == personaCedula && x.NumeroTelefono == numeroTelefono);

        if (item is null)
            return NotFound(new { mensaje = "Teléfono no encontrado" });

        _context.Telefonos.Remove(item);

        try
        {
            await _context.SaveChangesAsync();
            return NoContent();
        }
        catch (DbUpdateException)
        {
            return BadRequest(new { mensaje = "No se pudo eliminar el Teléfono" });
        }
    }
}