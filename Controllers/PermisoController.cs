using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RRHHGM.Data;
using RRHHGM.Data.Entities;

namespace RRHHGM.Controllers;

[ApiController]
[Route("api/[controller]")]
public class PermisoController : ControllerBase
{
    private readonly RRHHContext _context;

    public PermisoController(RRHHContext context)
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
    public async Task<ActionResult<IEnumerable<Permiso>>> GetAll()
    {
        var data = await _context.Permisos
            .AsNoTracking()
            .ToListAsync();

        return Ok(data);
    }

    [HttpGet("{fechaInicio}/{fechaFinaliza}/{idColaborador:int}/{cedula:long}")]
    public async Task<ActionResult<Permiso>> GetById(string fechaInicio, string fechaFinaliza, int idColaborador, long cedula)
    {
        if (!TryNormalizeDate(fechaInicio, out var f1))
            return BadRequest(new { mensaje = "FechaInicio inválida. Use yyyy-MM-dd" });

        if (!TryNormalizeDate(fechaFinaliza, out var f2))
            return BadRequest(new { mensaje = "FechaFinaliza inválida. Use yyyy-MM-dd" });

        var item = await _context.Permisos
            .FromSqlInterpolated($@"
                SELECT *
                FROM rrhh.permiso
                WHERE FechaInicio = CONVERT(date, {f1})
                  AND FechaFinaliza = CONVERT(date, {f2})
                  AND Colaborador_idColaborador = {idColaborador}
                  AND Colaborador_Persona_Cedula1 = {cedula}")
            .AsNoTracking()
            .FirstOrDefaultAsync();

        if (item is null)
            return NotFound(new { mensaje = "Permiso no encontrado" });

        return Ok(item);
    }

    [HttpPost]
    public async Task<ActionResult<Permiso>> Create([FromBody] Permiso model)
    {
        if (model is null)
            return BadRequest(new { mensaje = "Body inválido" });

        var exists = await _context.Permisos.AnyAsync(x =>
            x.FechaInicio == model.FechaInicio &&
            x.FechaFinaliza == model.FechaFinaliza &&
            x.ColaboradorIdColaborador == model.ColaboradorIdColaborador &&
            x.ColaboradorPersonaCedula1 == model.ColaboradorPersonaCedula1);

        if (exists)
            return Conflict(new { mensaje = "Ya existe un Permiso con esa llave" });

        var colaboradorExists = await _context.Colaboradors.AnyAsync(c =>
            c.IdColaborador == model.ColaboradorIdColaborador &&
            c.PersonaCedula1 == model.ColaboradorPersonaCedula1);

        if (!colaboradorExists)
            return BadRequest(new { mensaje = "El colaborador no existe (FK inválida)" });

        var tipoPermisoExists = await _context.Tipopermisos.AnyAsync(t => t.IdPermiso == model.TipoPermisoIdPermiso);
        if (!tipoPermisoExists)
            return BadRequest(new { mensaje = "El tipo de permiso no existe (FK inválida)" });

        _context.Permisos.Add(model);

        try
        {
            await _context.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            return BadRequest(new { mensaje = "No se pudo crear el Permiso" });
        }

        var keyF1 = model.FechaInicio.ToString("yyyy-MM-dd");
        var keyF2 = model.FechaFinaliza.ToString("yyyy-MM-dd");

        return CreatedAtAction(
            nameof(GetById),
            new
            {
                fechaInicio = keyF1,
                fechaFinaliza = keyF2,
                idColaborador = model.ColaboradorIdColaborador,
                cedula = model.ColaboradorPersonaCedula1
            },
            model);
    }

    [HttpPut("{fechaInicio}/{fechaFinaliza}/{idColaborador:int}/{cedula:long}")]
    public async Task<IActionResult> Update(string fechaInicio, string fechaFinaliza, int idColaborador, long cedula, [FromBody] Permiso model)
    {
        if (model is null)
            return BadRequest(new { mensaje = "Body inválido" });

        if (!TryNormalizeDate(fechaInicio, out var f1))
            return BadRequest(new { mensaje = "FechaInicio inválida. Use yyyy-MM-dd" });

        if (!TryNormalizeDate(fechaFinaliza, out var f2))
            return BadRequest(new { mensaje = "FechaFinaliza inválida. Use yyyy-MM-dd" });

        var modelF1 = model.FechaInicio.ToString("yyyy-MM-dd");
        var modelF2 = model.FechaFinaliza.ToString("yyyy-MM-dd");

        if (modelF1 != f1 || modelF2 != f2)
            return BadRequest(new { mensaje = "Las fechas de la ruta no coinciden con las del body" });

        if (idColaborador != model.ColaboradorIdColaborador || cedula != model.ColaboradorPersonaCedula1)
            return BadRequest(new { mensaje = "La llave del colaborador de la ruta no coincide con el body" });

        var current = await _context.Permisos
            .FromSqlInterpolated($@"
                SELECT *
                FROM rrhh.permiso
                WHERE FechaInicio = CONVERT(date, {f1})
                  AND FechaFinaliza = CONVERT(date, {f2})
                  AND Colaborador_idColaborador = {idColaborador}
                  AND Colaborador_Persona_Cedula1 = {cedula}")
            .FirstOrDefaultAsync();

        if (current is null)
            return NotFound(new { mensaje = "Permiso no encontrado" });

        var colaboradorExists = await _context.Colaboradors.AnyAsync(c =>
            c.IdColaborador == model.ColaboradorIdColaborador &&
            c.PersonaCedula1 == model.ColaboradorPersonaCedula1);

        if (!colaboradorExists)
            return BadRequest(new { mensaje = "El colaborador no existe (FK inválida)" });

        var tipoPermisoExists = await _context.Tipopermisos.AnyAsync(t => t.IdPermiso == model.TipoPermisoIdPermiso);
        if (!tipoPermisoExists)
            return BadRequest(new { mensaje = "El tipo de permiso no existe (FK inválida)" });

        _context.Entry(current).State = EntityState.Detached;
        _context.Entry(model).State = EntityState.Modified;

        try
        {
            await _context.SaveChangesAsync();
            return NoContent();
        }
        catch (DbUpdateException)
        {
            return BadRequest(new { mensaje = "No se pudo actualizar el Permiso" });
        }
    }

    [HttpDelete("{fechaInicio}/{fechaFinaliza}/{idColaborador:int}/{cedula:long}")]
    public async Task<IActionResult> Delete(string fechaInicio, string fechaFinaliza, int idColaborador, long cedula)
    {
        if (!TryNormalizeDate(fechaInicio, out var f1))
            return BadRequest(new { mensaje = "FechaInicio inválida. Use yyyy-MM-dd" });

        if (!TryNormalizeDate(fechaFinaliza, out var f2))
            return BadRequest(new { mensaje = "FechaFinaliza inválida. Use yyyy-MM-dd" });

        var item = await _context.Permisos
            .FromSqlInterpolated($@"
                SELECT *
                FROM rrhh.permiso
                WHERE FechaInicio = CONVERT(date, {f1})
                  AND FechaFinaliza = CONVERT(date, {f2})
                  AND Colaborador_idColaborador = {idColaborador}
                  AND Colaborador_Persona_Cedula1 = {cedula}")
            .FirstOrDefaultAsync();

        if (item is null)
            return NotFound(new { mensaje = "Permiso no encontrado" });

        _context.Permisos.Remove(item);

        try
        {
            await _context.SaveChangesAsync();
            return NoContent();
        }
        catch (DbUpdateException)
        {
            return BadRequest(new { mensaje = "No se pudo eliminar el Permiso" });
        }
    }
}