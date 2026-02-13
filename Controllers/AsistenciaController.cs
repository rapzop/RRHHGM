using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RRHHGM.Data;
using RRHHGM.Data.Entities;

namespace RRHHGM.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AsistenciaController : ControllerBase
{
    private readonly RRHHContext _context;

    public AsistenciaController(RRHHContext context)
    {
        _context = context;
    }

    private static bool TryNormalizeDate(string input, out string normalized)
    {
        if (DateOnly.TryParse(input, out var d1))
        {
            normalized = d1.ToString("yyyy-MM-dd");
            return true;
        }

        if (DateTime.TryParse(input, out var dt))
        {
            normalized = dt.Date.ToString("yyyy-MM-dd");
            return true;
        }

        normalized = string.Empty;
        return false;
    }

    [HttpGet]
    public async Task<ActionResult<IEnumerable<Asistencium>>> GetAll()
    {
        var data = await _context.Asistencia
            .AsNoTracking()
            .ToListAsync();

        return Ok(data);
    }

    [HttpGet("{fecha}/{idColaborador:int}/{cedula:long}")]
    public async Task<ActionResult<Asistencium>> GetById(string fecha, int idColaborador, long cedula)
    {
        if (!TryNormalizeDate(fecha, out var normalized))
            return BadRequest(new { mensaje = "Fecha inválida. Use formato yyyy-MM-dd" });

        var item = await _context.Asistencia
            .FromSqlInterpolated($@"
                SELECT *
                FROM rrhh.asistencia
                WHERE Fecha = CONVERT(date, {normalized})
                  AND Colaborador_idColaborador = {idColaborador}
                  AND Colaborador_Persona_Cedula1 = {cedula}")
            .AsNoTracking()
            .FirstOrDefaultAsync();

        if (item is null)
            return NotFound(new { mensaje = "Asistencia no encontrada" });

        return Ok(item);
    }

    [HttpPost]
    public async Task<ActionResult<Asistencium>> Create([FromBody] Asistencium model)
    {
        if (model is null)
            return BadRequest(new { mensaje = "Body inválido" });

        var exists = await _context.Asistencia.AnyAsync(x =>
            x.Fecha == model.Fecha &&
            x.ColaboradorIdColaborador == model.ColaboradorIdColaborador &&
            x.ColaboradorPersonaCedula1 == model.ColaboradorPersonaCedula1);

        if (exists)
            return Conflict(new { mensaje = "Ya existe una Asistencia con esa llave" });

        var colaboradorExists = await _context.Colaboradors.AnyAsync(c =>
            c.IdColaborador == model.ColaboradorIdColaborador &&
            c.PersonaCedula1 == model.ColaboradorPersonaCedula1);

        if (!colaboradorExists)
            return BadRequest(new { mensaje = "El colaborador no existe (FK inválida)" });

        var movimientoExists = await _context.Movimientos.AnyAsync(m =>
            m.IdMovimientos == model.MovimientosIdMovimientos);

        if (!movimientoExists)
            return BadRequest(new { mensaje = "El movimiento no existe (FK inválida)" });

        _context.Asistencia.Add(model);

        try
        {
            await _context.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            return BadRequest(new { mensaje = "No se pudo crear la Asistencia" });
        }

        var fechaKey = model.Fecha.ToString("yyyy-MM-dd");

        return CreatedAtAction(
            nameof(GetById),
            new { fecha = fechaKey, idColaborador = model.ColaboradorIdColaborador, cedula = model.ColaboradorPersonaCedula1 },
            model);
    }

    [HttpPut("{fecha}/{idColaborador:int}/{cedula:long}")]
    public async Task<IActionResult> Update(string fecha, int idColaborador, long cedula, [FromBody] Asistencium model)
    {
        if (model is null)
            return BadRequest(new { mensaje = "Body inválido" });

        if (!TryNormalizeDate(fecha, out var normalized))
            return BadRequest(new { mensaje = "Fecha inválida. Use formato yyyy-MM-dd" });

        if (idColaborador != model.ColaboradorIdColaborador || cedula != model.ColaboradorPersonaCedula1)
            return BadRequest(new { mensaje = "La llave del colaborador en ruta no coincide con el body" });

        var modelFechaKey = model.Fecha.ToString("yyyy-MM-dd");
        if (modelFechaKey != normalized)
            return BadRequest(new { mensaje = "La fecha de la ruta no coincide con la fecha del body" });

        var current = await _context.Asistencia
            .FromSqlInterpolated($@"
                SELECT *
                FROM rrhh.asistencia
                WHERE Fecha = CONVERT(date, {normalized})
                  AND Colaborador_idColaborador = {idColaborador}
                  AND Colaborador_Persona_Cedula1 = {cedula}")
            .FirstOrDefaultAsync();

        if (current is null)
            return NotFound(new { mensaje = "Asistencia no encontrada" });

        var movimientoExists = await _context.Movimientos.AnyAsync(m =>
            m.IdMovimientos == model.MovimientosIdMovimientos);

        if (!movimientoExists)
            return BadRequest(new { mensaje = "El movimiento no existe (FK inválida)" });

        _context.Entry(current).State = EntityState.Detached;
        _context.Entry(model).State = EntityState.Modified;

        try
        {
            await _context.SaveChangesAsync();
            return NoContent();
        }
        catch (DbUpdateException)
        {
            return BadRequest(new { mensaje = "No se pudo actualizar la Asistencia" });
        }
    }

    [HttpDelete("{fecha}/{idColaborador:int}/{cedula:long}")]
    public async Task<IActionResult> Delete(string fecha, int idColaborador, long cedula)
    {
        if (!TryNormalizeDate(fecha, out var normalized))
            return BadRequest(new { mensaje = "Fecha inválida. Use formato yyyy-MM-dd" });

        var item = await _context.Asistencia
            .FromSqlInterpolated($@"
                SELECT *
                FROM rrhh.asistencia
                WHERE Fecha = CONVERT(date, {normalized})
                  AND Colaborador_idColaborador = {idColaborador}
                  AND Colaborador_Persona_Cedula1 = {cedula}")
            .FirstOrDefaultAsync();

        if (item is null)
            return NotFound(new { mensaje = "Asistencia no encontrada" });

        _context.Asistencia.Remove(item);

        try
        {
            await _context.SaveChangesAsync();
            return NoContent();
        }
        catch (DbUpdateException)
        {
            return BadRequest(new { mensaje = "No se pudo eliminar la Asistencia" });
        }
    }
}
