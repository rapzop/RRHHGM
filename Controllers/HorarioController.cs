using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RRHHGM.Data;
using RRHHGM.Data.Entities;

namespace RRHHGM.Controllers;

[ApiController]
[Route("api/[controller]")]
public class HorarioController : ControllerBase
{
    private readonly RRHHContext _context;

    public HorarioController(RRHHContext context)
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
    public async Task<ActionResult<IEnumerable<Horario>>> GetAll()
    {
        var data = await _context.Horarios
            .AsNoTracking()
            .ToListAsync();

        return Ok(data);
    }

    [HttpGet("{fechaInicio}/{idColaborador:int}/{cedula:long}")]
    public async Task<ActionResult<Horario>> GetById(string fechaInicio, int idColaborador, long cedula)
    {
        if (!TryNormalizeDate(fechaInicio, out var normalized))
            return BadRequest(new { mensaje = "Fecha inválida. Use formato yyyy-MM-dd" });

        var item = await _context.Horarios
            .FromSqlInterpolated($@"
                SELECT *
                FROM rrhh.horario
                WHERE FechaInicio = CONVERT(date, {normalized})
                  AND Colaborador_idColaborador = {idColaborador}
                  AND Colaborador_Persona_Cedula1 = {cedula}")
            .AsNoTracking()
            .FirstOrDefaultAsync();

        if (item is null)
            return NotFound(new { mensaje = "Horario no encontrado" });

        return Ok(item);
    }

    [HttpPost]
    public async Task<ActionResult<Horario>> Create([FromBody] Horario model)
    {
        if (model is null)
            return BadRequest(new { mensaje = "Body inválido" });

        var exists = await _context.Horarios.AnyAsync(x =>
            x.FechaInicio == model.FechaInicio &&
            x.ColaboradorIdColaborador == model.ColaboradorIdColaborador &&
            x.ColaboradorPersonaCedula1 == model.ColaboradorPersonaCedula1);

        if (exists)
            return Conflict(new { mensaje = "Ya existe un Horario con esa llave" });

        var colaboradorExists = await _context.Colaboradors.AnyAsync(c =>
            c.IdColaborador == model.ColaboradorIdColaborador &&
            c.PersonaCedula1 == model.ColaboradorPersonaCedula1);

        if (!colaboradorExists)
            return BadRequest(new { mensaje = "El colaborador no existe (FK inválida)" });

        _context.Horarios.Add(model);

        try
        {
            await _context.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            return BadRequest(new { mensaje = "No se pudo crear el Horario" });
        }

        var fechaKey = model.FechaInicio.ToString("yyyy-MM-dd");

        return CreatedAtAction(
            nameof(GetById),
            new { fechaInicio = fechaKey, idColaborador = model.ColaboradorIdColaborador, cedula = model.ColaboradorPersonaCedula1 },
            model);
    }

    [HttpPut("{fechaInicio}/{idColaborador:int}/{cedula:long}")]
    public async Task<IActionResult> Update(string fechaInicio, int idColaborador, long cedula, [FromBody] Horario model)
    {
        if (model is null)
            return BadRequest(new { mensaje = "Body inválido" });

        if (!TryNormalizeDate(fechaInicio, out var normalized))
            return BadRequest(new { mensaje = "Fecha inválida. Use formato yyyy-MM-dd" });

        if (idColaborador != model.ColaboradorIdColaborador || cedula != model.ColaboradorPersonaCedula1)
            return BadRequest(new { mensaje = "La llave del colaborador en ruta no coincide con el body" });

        var modelFechaKey = model.FechaInicio.ToString("yyyy-MM-dd");
        if (modelFechaKey != normalized)
            return BadRequest(new { mensaje = "La fecha de la ruta no coincide con la fecha del body" });

        var current = await _context.Horarios
            .FromSqlInterpolated($@"
                SELECT *
                FROM rrhh.horario
                WHERE FechaInicio = CONVERT(date, {normalized})
                  AND Colaborador_idColaborador = {idColaborador}
                  AND Colaborador_Persona_Cedula1 = {cedula}")
            .FirstOrDefaultAsync();

        if (current is null)
            return NotFound(new { mensaje = "Horario no encontrado" });

        var colaboradorExists = await _context.Colaboradors.AnyAsync(c =>
            c.IdColaborador == model.ColaboradorIdColaborador &&
            c.PersonaCedula1 == model.ColaboradorPersonaCedula1);

        if (!colaboradorExists)
            return BadRequest(new { mensaje = "El colaborador no existe (FK inválida)" });

        _context.Entry(current).State = EntityState.Detached;
        _context.Entry(model).State = EntityState.Modified;

        try
        {
            await _context.SaveChangesAsync();
            return NoContent();
        }
        catch (DbUpdateException)
        {
            return BadRequest(new { mensaje = "No se pudo actualizar el Horario" });
        }
    }

    [HttpDelete("{fechaInicio}/{idColaborador:int}/{cedula:long}")]
    public async Task<IActionResult> Delete(string fechaInicio, int idColaborador, long cedula)
    {
        if (!TryNormalizeDate(fechaInicio, out var normalized))
            return BadRequest(new { mensaje = "Fecha inválida. Use formato yyyy-MM-dd" });

        var item = await _context.Horarios
            .FromSqlInterpolated($@"
                SELECT *
                FROM rrhh.horario
                WHERE FechaInicio = CONVERT(date, {normalized})
                  AND Colaborador_idColaborador = {idColaborador}
                  AND Colaborador_Persona_Cedula1 = {cedula}")
            .FirstOrDefaultAsync();

        if (item is null)
            return NotFound(new { mensaje = "Horario no encontrado" });

        _context.Horarios.Remove(item);

        try
        {
            await _context.SaveChangesAsync();
            return NoContent();
        }
        catch (DbUpdateException)
        {
            return BadRequest(new { mensaje = "No se pudo eliminar el Horario" });
        }
    }
}