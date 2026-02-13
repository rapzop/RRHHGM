using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RRHHGM.Data;
using RRHHGM.Data.Entities;

namespace RRHHGM.Controllers;

[ApiController]
[Route("api/[controller]")]
public class EvaluacionRendimientoController : ControllerBase
{
    private readonly RRHHContext _context;

    public EvaluacionRendimientoController(RRHHContext context)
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
    public async Task<ActionResult<IEnumerable<Evaluacionrendimiento>>> GetAll()
    {
        var data = await _context.Evaluacionrendimientos
            .AsNoTracking()
            .ToListAsync();

        return Ok(data);
    }

    [HttpGet("{fechaEvaluacion}/{idColaborador:int}/{cedula:long}")]
    public async Task<ActionResult<Evaluacionrendimiento>> GetById(string fechaEvaluacion, int idColaborador, long cedula)
    {
        if (!TryNormalizeDate(fechaEvaluacion, out var normalized))
            return BadRequest(new { mensaje = "Fecha inválida. Use formato yyyy-MM-dd" });

        var item = await _context.Evaluacionrendimientos
            .FromSqlInterpolated($@"
                SELECT *
                FROM rrhh.evaluacionrendimiento
                WHERE Fecha_Evaluacion = CONVERT(date, {normalized})
                  AND Colaborador_idColaborador = {idColaborador}
                  AND Colaborador_Persona_Cedula1 = {cedula}")
            .AsNoTracking()
            .FirstOrDefaultAsync();

        if (item is null)
            return NotFound(new { mensaje = "Evaluación de rendimiento no encontrada" });

        return Ok(item);
    }

    [HttpPost]
    public async Task<ActionResult<Evaluacionrendimiento>> Create([FromBody] Evaluacionrendimiento model)
    {
        if (model is null)
            return BadRequest(new { mensaje = "Body inválido" });

        var exists = await _context.Evaluacionrendimientos.AnyAsync(x =>
            x.FechaEvaluacion == model.FechaEvaluacion &&
            x.ColaboradorIdColaborador == model.ColaboradorIdColaborador &&
            x.ColaboradorPersonaCedula1 == model.ColaboradorPersonaCedula1);

        if (exists)
            return Conflict(new { mensaje = "Ya existe una evaluación con esa llave" });

        var colaboradorExists = await _context.Colaboradors.AnyAsync(c =>
            c.IdColaborador == model.ColaboradorIdColaborador &&
            c.PersonaCedula1 == model.ColaboradorPersonaCedula1);

        if (!colaboradorExists)
            return BadRequest(new { mensaje = "El colaborador no existe (FK inválida)" });

        _context.Evaluacionrendimientos.Add(model);

        try
        {
            await _context.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            return BadRequest(new { mensaje = "No se pudo crear la evaluación" });
        }

        var fechaKey = model.FechaEvaluacion.ToString("yyyy-MM-dd");

        return CreatedAtAction(
            nameof(GetById),
            new
            {
                fechaEvaluacion = fechaKey,
                idColaborador = model.ColaboradorIdColaborador,
                cedula = model.ColaboradorPersonaCedula1
            },
            model);
    }

    [HttpPut("{fechaEvaluacion}/{idColaborador:int}/{cedula:long}")]
    public async Task<IActionResult> Update(string fechaEvaluacion, int idColaborador, long cedula, [FromBody] Evaluacionrendimiento model)
    {
        if (model is null)
            return BadRequest(new { mensaje = "Body inválido" });

        if (!TryNormalizeDate(fechaEvaluacion, out var normalized))
            return BadRequest(new { mensaje = "Fecha inválida. Use formato yyyy-MM-dd" });

        if (idColaborador != model.ColaboradorIdColaborador || cedula != model.ColaboradorPersonaCedula1)
            return BadRequest(new { mensaje = "La llave del colaborador en ruta no coincide con el body" });

        var modelFechaKey = model.FechaEvaluacion.ToString("yyyy-MM-dd");
        if (modelFechaKey != normalized)
            return BadRequest(new { mensaje = "La fecha de la ruta no coincide con la fecha del body" });

        var current = await _context.Evaluacionrendimientos
            .FromSqlInterpolated($@"
                SELECT *
                FROM rrhh.evaluacionrendimiento
                WHERE Fecha_Evaluacion = CONVERT(date, {normalized})
                  AND Colaborador_idColaborador = {idColaborador}
                  AND Colaborador_Persona_Cedula1 = {cedula}")
            .FirstOrDefaultAsync();

        if (current is null)
            return NotFound(new { mensaje = "Evaluación de rendimiento no encontrada" });

        _context.Entry(current).State = EntityState.Detached;
        _context.Entry(model).State = EntityState.Modified;

        try
        {
            await _context.SaveChangesAsync();
            return NoContent();
        }
        catch (DbUpdateException)
        {
            return BadRequest(new { mensaje = "No se pudo actualizar la evaluación" });
        }
    }

    [HttpDelete("{fechaEvaluacion}/{idColaborador:int}/{cedula:long}")]
    public async Task<IActionResult> Delete(string fechaEvaluacion, int idColaborador, long cedula)
    {
        if (!TryNormalizeDate(fechaEvaluacion, out var normalized))
            return BadRequest(new { mensaje = "Fecha inválida. Use formato yyyy-MM-dd" });

        var item = await _context.Evaluacionrendimientos
            .FromSqlInterpolated($@"
                SELECT *
                FROM rrhh.evaluacionrendimiento
                WHERE Fecha_Evaluacion = CONVERT(date, {normalized})
                  AND Colaborador_idColaborador = {idColaborador}
                  AND Colaborador_Persona_Cedula1 = {cedula}")
            .FirstOrDefaultAsync();

        if (item is null)
            return NotFound(new { mensaje = "Evaluación de rendimiento no encontrada" });

        _context.Evaluacionrendimientos.Remove(item);

        try
        {
            await _context.SaveChangesAsync();
            return NoContent();
        }
        catch (DbUpdateException)
        {
            return BadRequest(new { mensaje = "No se pudo eliminar la evaluación" });
        }
    }
}