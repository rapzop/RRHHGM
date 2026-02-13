using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RRHHGM.Data;
using RRHHGM.Data.Entities;

namespace RRHHGM.Controllers;

[ApiController]
[Route("api/[controller]")]
public class HorasExtrasController : ControllerBase
{
    private readonly RRHHContext _context;

    public HorasExtrasController(RRHHContext context)
    {
        _context = context;
    }

    private static bool TryParseDateTime(string input, out DateTime value)
    {
        if (DateTime.TryParse(input, out value))
            return true;

        if (DateOnly.TryParse(input, out var d))
        {
            value = new DateTime(d.Year, d.Month, d.Day);
            return true;
        }

        value = default;
        return false;
    }

    [HttpGet]
    public async Task<ActionResult<IEnumerable<Horesextra>>> GetAll()
    {
        var data = await _context.Horesextras
            .AsNoTracking()
            .ToListAsync();

        return Ok(data);
    }

    [HttpGet("{fechaSolicitud}/{idColaborador:int}/{cedula:long}")]
    public async Task<ActionResult<Horesextra>> GetById(string fechaSolicitud, int idColaborador, long cedula)
    {
        if (!TryParseDateTime(fechaSolicitud, out var fecha))
            return BadRequest(new { mensaje = "fechaSolicitud inválida. Use yyyy-MM-dd o yyyy-MM-ddTHH:mm:ss" });

        var item = await _context.Horesextras
            .AsNoTracking()
            .FirstOrDefaultAsync(x =>
                x.FechaSolicitud == fecha &&
                x.ColaboradorIdColaborador == idColaborador &&
                x.ColaboradorPersonaCedula1 == cedula);

        if (item is null)
            return NotFound(new { mensaje = "Hora extra no encontrada" });

        return Ok(item);
    }

    [HttpPost]
    public async Task<ActionResult<Horesextra>> Create([FromBody] Horesextra model)
    {
        if (model is null)
            return BadRequest(new { mensaje = "Body inválido" });

        var exists = await _context.Horesextras.AnyAsync(x =>
            x.FechaSolicitud == model.FechaSolicitud &&
            x.ColaboradorIdColaborador == model.ColaboradorIdColaborador &&
            x.ColaboradorPersonaCedula1 == model.ColaboradorPersonaCedula1);

        if (exists)
            return Conflict(new { mensaje = "Ya existe una Hora Extra con esa llave" });

        var colaboradorExists = await _context.Colaboradors.AnyAsync(c =>
            c.IdColaborador == model.ColaboradorIdColaborador &&
            c.PersonaCedula1 == model.ColaboradorPersonaCedula1);

        if (!colaboradorExists)
            return BadRequest(new { mensaje = "El colaborador no existe (FK inválida)" });

        _context.Horesextras.Add(model);

        try
        {
            await _context.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            return BadRequest(new { mensaje = "No se pudo crear la Hora Extra" });
        }

        return CreatedAtAction(
            nameof(GetById),
            new
            {
                fechaSolicitud = model.FechaSolicitud.ToString("yyyy-MM-ddTHH:mm:ss"),
                idColaborador = model.ColaboradorIdColaborador,
                cedula = model.ColaboradorPersonaCedula1
            },
            model);
    }

    [HttpPut("{fechaSolicitud}/{idColaborador:int}/{cedula:long}")]
    public async Task<IActionResult> Update(string fechaSolicitud, int idColaborador, long cedula, [FromBody] Horesextra model)
    {
        if (model is null)
            return BadRequest(new { mensaje = "Body inválido" });

        if (!TryParseDateTime(fechaSolicitud, out var fecha))
            return BadRequest(new { mensaje = "fechaSolicitud inválida. Use yyyy-MM-dd o yyyy-MM-ddTHH:mm:ss" });

        if (model.FechaSolicitud != fecha)
            return BadRequest(new { mensaje = "La fechaSolicitud de la ruta no coincide con la del body" });

        if (model.ColaboradorIdColaborador != idColaborador || model.ColaboradorPersonaCedula1 != cedula)
            return BadRequest(new { mensaje = "La llave del colaborador en la ruta no coincide con el body" });

        var exists = await _context.Horesextras.AnyAsync(x =>
            x.FechaSolicitud == fecha &&
            x.ColaboradorIdColaborador == idColaborador &&
            x.ColaboradorPersonaCedula1 == cedula);

        if (!exists)
            return NotFound(new { mensaje = "Hora extra no encontrada" });

        var colaboradorExists = await _context.Colaboradors.AnyAsync(c =>
            c.IdColaborador == model.ColaboradorIdColaborador &&
            c.PersonaCedula1 == model.ColaboradorPersonaCedula1);

        if (!colaboradorExists)
            return BadRequest(new { mensaje = "El colaborador no existe (FK inválida)" });

        _context.Entry(model).State = EntityState.Modified;

        try
        {
            await _context.SaveChangesAsync();
            return NoContent();
        }
        catch (DbUpdateException)
        {
            return BadRequest(new { mensaje = "No se pudo actualizar la Hora Extra" });
        }
    }

    [HttpDelete("{fechaSolicitud}/{idColaborador:int}/{cedula:long}")]
    public async Task<IActionResult> Delete(string fechaSolicitud, int idColaborador, long cedula)
    {
        if (!TryParseDateTime(fechaSolicitud, out var fecha))
            return BadRequest(new { mensaje = "fechaSolicitud inválida. Use yyyy-MM-dd o yyyy-MM-ddTHH:mm:ss" });

        var item = await _context.Horesextras.FirstOrDefaultAsync(x =>
            x.FechaSolicitud == fecha &&
            x.ColaboradorIdColaborador == idColaborador &&
            x.ColaboradorPersonaCedula1 == cedula);

        if (item is null)
            return NotFound(new { mensaje = "Hora extra no encontrada" });

        _context.Horesextras.Remove(item);

        try
        {
            await _context.SaveChangesAsync();
            return NoContent();
        }
        catch (DbUpdateException)
        {
            return BadRequest(new { mensaje = "No se pudo eliminar la Hora Extra" });
        }
    }
}