using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RRHHGM.Data;
using RRHHGM.Data.Entities;

namespace RRHHGM.Controllers;

[ApiController]
[Route("api/[controller]")]
public class IncapacidadesController : ControllerBase
{
    private readonly RRHHContext _context;

    public IncapacidadesController(RRHHContext context)
    {
        _context = context;
    }

    private static bool TryParseDateOnly(string input, out DateOnly date)
    {
        if (DateOnly.TryParse(input, out date))
            return true;

        if (DateTime.TryParse(input, out var dt))
        {
            date = DateOnly.FromDateTime(dt);
            return true;
        }

        date = default;
        return false;
    }

    [HttpGet]
    public async Task<ActionResult<IEnumerable<Incapacidade>>> GetAll()
    {
        var data = await _context.Incapacidades
            .AsNoTracking()
            .ToListAsync();

        return Ok(data);
    }

    [HttpGet("{fechaInicio}/{fechaFinaliza}/{idColaborador:int}/{cedula:long}")]
    public async Task<ActionResult<Incapacidade>> GetById(string fechaInicio, string fechaFinaliza, int idColaborador, long cedula)
    {
        if (!TryParseDateOnly(fechaInicio, out var f1))
            return BadRequest(new { mensaje = "fechaInicio inválida. Use yyyy-MM-dd" });

        if (!TryParseDateOnly(fechaFinaliza, out var f2))
            return BadRequest(new { mensaje = "fechaFinaliza inválida. Use yyyy-MM-dd" });

        var item = await _context.Incapacidades
            .AsNoTracking()
            .FirstOrDefaultAsync(x =>
                x.FechaInicio == f1 &&
                x.FechaFinaliza == f2 &&
                x.ColaboradorIdColaborador == idColaborador &&
                x.ColaboradorPersonaCedula1 == cedula);

        if (item is null)
            return NotFound(new { mensaje = "Incapacidad no encontrada" });

        return Ok(item);
    }

    [HttpPost]
    public async Task<ActionResult<Incapacidade>> Create([FromBody] Incapacidade model)
    {
        if (model is null)
            return BadRequest(new { mensaje = "Body inválido" });

        var exists = await _context.Incapacidades.AnyAsync(x =>
            x.FechaInicio == model.FechaInicio &&
            x.FechaFinaliza == model.FechaFinaliza &&
            x.ColaboradorIdColaborador == model.ColaboradorIdColaborador &&
            x.ColaboradorPersonaCedula1 == model.ColaboradorPersonaCedula1);

        if (exists)
            return Conflict(new { mensaje = "Ya existe una Incapacidad con esa llave" });

        var colaboradorExists = await _context.Colaboradors.AnyAsync(c =>
            c.IdColaborador == model.ColaboradorIdColaborador &&
            c.PersonaCedula1 == model.ColaboradorPersonaCedula1);

        if (!colaboradorExists)
            return BadRequest(new { mensaje = "El colaborador no existe (FK inválida)" });

        var tipoExists = await _context.Tipoincapacidads.AnyAsync(t => t.IdIncapacidad == model.TipoIncapacidadIdIncapacidad);
        if (!tipoExists)
            return BadRequest(new { mensaje = "El tipo de incapacidad no existe (FK inválida)" });

        _context.Incapacidades.Add(model);

        try
        {
            await _context.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            return BadRequest(new { mensaje = "No se pudo crear la Incapacidad" });
        }

        return CreatedAtAction(
            nameof(GetById),
            new
            {
                fechaInicio = model.FechaInicio.ToString("yyyy-MM-dd"),
                fechaFinaliza = model.FechaFinaliza.ToString("yyyy-MM-dd"),
                idColaborador = model.ColaboradorIdColaborador,
                cedula = model.ColaboradorPersonaCedula1
            },
            model);
    }

    [HttpPut("{fechaInicio}/{fechaFinaliza}/{idColaborador:int}/{cedula:long}")]
    public async Task<IActionResult> Update(string fechaInicio, string fechaFinaliza, int idColaborador, long cedula, [FromBody] Incapacidade model)
    {
        if (model is null)
            return BadRequest(new { mensaje = "Body inválido" });

        if (!TryParseDateOnly(fechaInicio, out var f1))
            return BadRequest(new { mensaje = "fechaInicio inválida. Use yyyy-MM-dd" });

        if (!TryParseDateOnly(fechaFinaliza, out var f2))
            return BadRequest(new { mensaje = "fechaFinaliza inválida. Use yyyy-MM-dd" });

        if (model.FechaInicio != f1 || model.FechaFinaliza != f2)
            return BadRequest(new { mensaje = "Las fechas de la ruta no coinciden con las del body" });

        if (model.ColaboradorIdColaborador != idColaborador || model.ColaboradorPersonaCedula1 != cedula)
            return BadRequest(new { mensaje = "La llave del colaborador en la ruta no coincide con el body" });

        var item = await _context.Incapacidades.FirstOrDefaultAsync(x =>
            x.FechaInicio == f1 &&
            x.FechaFinaliza == f2 &&
            x.ColaboradorIdColaborador == idColaborador &&
            x.ColaboradorPersonaCedula1 == cedula);

        if (item is null)
            return NotFound(new { mensaje = "Incapacidad no encontrada" });

        var tipoExists = await _context.Tipoincapacidads.AnyAsync(t => t.IdIncapacidad == model.TipoIncapacidadIdIncapacidad);
        if (!tipoExists)
            return BadRequest(new { mensaje = "El tipo de incapacidad no existe (FK inválida)" });

        item.TipoIncapacidadIdIncapacidad = model.TipoIncapacidadIdIncapacidad;
        item.Motivo = model.Motivo;
        item.DocumentoAdjunto = model.DocumentoAdjunto;
        item.Estado = model.Estado;

        try
        {
            await _context.SaveChangesAsync();
            return NoContent();
        }
        catch (DbUpdateException)
        {
            return BadRequest(new { mensaje = "No se pudo actualizar la Incapacidad" });
        }
    }

    [HttpDelete("{fechaInicio}/{fechaFinaliza}/{idColaborador:int}/{cedula:long}")]
    public async Task<IActionResult> Delete(string fechaInicio, string fechaFinaliza, int idColaborador, long cedula)
    {
        if (!TryParseDateOnly(fechaInicio, out var f1))
            return BadRequest(new { mensaje = "fechaInicio inválida. Use yyyy-MM-dd" });

        if (!TryParseDateOnly(fechaFinaliza, out var f2))
            return BadRequest(new { mensaje = "fechaFinaliza inválida. Use yyyy-MM-dd" });

        var item = await _context.Incapacidades.FirstOrDefaultAsync(x =>
            x.FechaInicio == f1 &&
            x.FechaFinaliza == f2 &&
            x.ColaboradorIdColaborador == idColaborador &&
            x.ColaboradorPersonaCedula1 == cedula);

        if (item is null)
            return NotFound(new { mensaje = "Incapacidad no encontrada" });

        _context.Incapacidades.Remove(item);

        try
        {
            await _context.SaveChangesAsync();
            return NoContent();
        }
        catch (DbUpdateException)
        {
            return BadRequest(new { mensaje = "No se pudo eliminar la Incapacidad" });
        }
    }
}