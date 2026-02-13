using System.Globalization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RRHHGM.Data;
using RRHHGM.Data.Entities;

namespace RRHHGM.Controllers;

[ApiController]
[Route("api/[controller]")]
public class VacacionesController : ControllerBase
{
    private readonly RRHHContext _context;

    public VacacionesController(RRHHContext context)
    {
        _context = context;
    }

    private static bool TryParseDateOnly(string value, out DateOnly date)
    {
        if (DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out date))
            return true;

        return DateOnly.TryParse(value, out date);
    }

    [HttpGet]
    public async Task<ActionResult<IEnumerable<Vacacione>>> GetAll()
    {
        var data = await _context.Vacaciones
            .AsNoTracking()
            .ToListAsync();

        return Ok(data);
    }

    [HttpGet("{fechaInicio}/{fechaFin}/{colaboradorId:int}/{cedula:long}")]
    public async Task<ActionResult<Vacacione>> GetById(string fechaInicio, string fechaFin, int colaboradorId, long cedula)
    {
        if (!TryParseDateOnly(fechaInicio, out var fi) || !TryParseDateOnly(fechaFin, out var ff))
            return BadRequest(new { mensaje = "Formato de fecha inválido. Use yyyy-MM-dd" });

        var item = await _context.Vacaciones
            .AsNoTracking()
            .FirstOrDefaultAsync(x =>
                x.FechaInicio == fi &&
                x.FechaFin == ff &&
                x.ColaboradorIdColaborador == colaboradorId &&
                x.ColaboradorPersonaCedula == cedula);

        if (item is null)
            return NotFound(new { mensaje = "Vacación no encontrada" });

        return Ok(item);
    }

    [HttpPost]
    public async Task<ActionResult<Vacacione>> Create([FromBody] Vacacione model)
    {
        if (model is null)
            return BadRequest(new { mensaje = "Body inválido" });

        var exists = await _context.Vacaciones.AnyAsync(x =>
            x.FechaInicio == model.FechaInicio &&
            x.FechaFin == model.FechaFin &&
            x.ColaboradorIdColaborador == model.ColaboradorIdColaborador &&
            x.ColaboradorPersonaCedula == model.ColaboradorPersonaCedula);

        if (exists)
            return Conflict(new { mensaje = "Ya existe un registro de vacaciones con esa llave" });

        var colaboradorExists = await _context.Colaboradors.AnyAsync(c =>
            c.IdColaborador == model.ColaboradorIdColaborador &&
            c.PersonaCedula1 == model.ColaboradorPersonaCedula);

        if (!colaboradorExists)
            return BadRequest(new { mensaje = "Colaborador no existe (FK inválida)" });

        _context.Vacaciones.Add(model);

        try
        {
            await _context.SaveChangesAsync();

            return CreatedAtAction(
                nameof(GetById),
                new
                {
                    fechaInicio = model.FechaInicio.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                    fechaFin = model.FechaFin.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                    colaboradorId = model.ColaboradorIdColaborador,
                    cedula = model.ColaboradorPersonaCedula
                },
                model
            );
        }
        catch (DbUpdateException)
        {
            return BadRequest(new { mensaje = "No se pudo crear el registro de vacaciones" });
        }
    }

    [HttpPut("{fechaInicio}/{fechaFin}/{colaboradorId:int}/{cedula:long}")]
    public async Task<IActionResult> Update(string fechaInicio, string fechaFin, int colaboradorId, long cedula, [FromBody] Vacacione model)
    {
        if (model is null)
            return BadRequest(new { mensaje = "Body inválido" });

        if (!TryParseDateOnly(fechaInicio, out var fi) || !TryParseDateOnly(fechaFin, out var ff))
            return BadRequest(new { mensaje = "Formato de fecha inválido. Use yyyy-MM-dd" });

        if (model.FechaInicio != fi ||
            model.FechaFin != ff ||
            model.ColaboradorIdColaborador != colaboradorId ||
            model.ColaboradorPersonaCedula != cedula)
        {
            return BadRequest(new { mensaje = "La llave de la ruta no coincide con la del body" });
        }

        var exists = await _context.Vacaciones.AnyAsync(x =>
            x.FechaInicio == fi &&
            x.FechaFin == ff &&
            x.ColaboradorIdColaborador == colaboradorId &&
            x.ColaboradorPersonaCedula == cedula);

        if (!exists)
            return NotFound(new { mensaje = "Vacación no encontrada" });

        _context.Entry(model).State = EntityState.Modified;

        try
        {
            await _context.SaveChangesAsync();
            return NoContent();
        }
        catch (DbUpdateException)
        {
            return BadRequest(new { mensaje = "No se pudo actualizar el registro de vacaciones" });
        }
    }

    [HttpDelete("{fechaInicio}/{fechaFin}/{colaboradorId:int}/{cedula:long}")]
    public async Task<IActionResult> Delete(string fechaInicio, string fechaFin, int colaboradorId, long cedula)
    {
        if (!TryParseDateOnly(fechaInicio, out var fi) || !TryParseDateOnly(fechaFin, out var ff))
            return BadRequest(new { mensaje = "Formato de fecha inválido. Use yyyy-MM-dd" });

        var item = await _context.Vacaciones.FirstOrDefaultAsync(x =>
            x.FechaInicio == fi &&
            x.FechaFin == ff &&
            x.ColaboradorIdColaborador == colaboradorId &&
            x.ColaboradorPersonaCedula == cedula);

        if (item is null)
            return NotFound(new { mensaje = "Vacación no encontrada" });

        _context.Vacaciones.Remove(item);

        try
        {
            await _context.SaveChangesAsync();
            return NoContent();
        }
        catch (DbUpdateException)
        {
            return BadRequest(new { mensaje = "No se pudo eliminar el registro de vacaciones" });
        }
    }
}