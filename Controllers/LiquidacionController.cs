using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RRHHGM.Data;
using RRHHGM.Data.Entities;

namespace RRHHGM.Controllers;

[ApiController]
[Route("api/[controller]")]
public class LiquidacionController : ControllerBase
{
    private readonly RRHHContext _context;

    public LiquidacionController(RRHHContext context)
    {
        _context = context;
    }

    [HttpGet]
    public async Task<ActionResult<IEnumerable<Liquidacion>>> GetAll()
    {
        var data = await _context.Liquidacions
            .AsNoTracking()
            .ToListAsync();

        return Ok(data);
    }

    [HttpGet("{idLiquidacion:int}/{idColaborador:int}/{cedula:long}")]
    public async Task<ActionResult<Liquidacion>> GetById(int idLiquidacion, int idColaborador, long cedula)
    {
        var item = await _context.Liquidacions
            .AsNoTracking()
            .FirstOrDefaultAsync(x =>
                x.IdLiquidacion == idLiquidacion &&
                x.ColaboradorIdColaborador == idColaborador &&
                x.ColaboradorPersonaCedula1 == cedula);

        if (item is null)
            return NotFound(new { mensaje = "Liquidación no encontrada" });

        return Ok(item);
    }

    [HttpPost]
    public async Task<ActionResult<Liquidacion>> Create([FromBody] Liquidacion model)
    {
        if (model is null)
            return BadRequest(new { mensaje = "Body inválido" });

        var exists = await _context.Liquidacions.AnyAsync(x =>
            x.IdLiquidacion == model.IdLiquidacion &&
            x.ColaboradorIdColaborador == model.ColaboradorIdColaborador &&
            x.ColaboradorPersonaCedula1 == model.ColaboradorPersonaCedula1);

        if (exists)
            return Conflict(new { mensaje = "Ya existe una Liquidación con esa llave" });

        var colaboradorExists = await _context.Colaboradors.AnyAsync(c =>
            c.IdColaborador == model.ColaboradorIdColaborador &&
            c.PersonaCedula1 == model.ColaboradorPersonaCedula1);

        if (!colaboradorExists)
            return BadRequest(new { mensaje = "El colaborador no existe (FK inválida)" });

        var tipoLiquidacionExists = await _context.Tipoliquidacions.AnyAsync(t =>
            t.IdLiquidacion == model.TipoLiquidacionIdLiquidacion);

        if (!tipoLiquidacionExists)
            return BadRequest(new { mensaje = "TipoLiquidacion_idLiquidacion no existe (FK inválida)" });

        _context.Liquidacions.Add(model);

        try
        {
            await _context.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            return BadRequest(new { mensaje = "No se pudo crear la Liquidación" });
        }

        return CreatedAtAction(
            nameof(GetById),
            new
            {
                idLiquidacion = model.IdLiquidacion,
                idColaborador = model.ColaboradorIdColaborador,
                cedula = model.ColaboradorPersonaCedula1
            },
            model);
    }

    [HttpPut("{idLiquidacion:int}/{idColaborador:int}/{cedula:long}")]
    public async Task<IActionResult> Update(int idLiquidacion, int idColaborador, long cedula, [FromBody] Liquidacion model)
    {
        if (model is null)
            return BadRequest(new { mensaje = "Body inválido" });

        if (idLiquidacion != model.IdLiquidacion)
            return BadRequest(new { mensaje = "El idLiquidacion de la ruta no coincide con el del body" });

        if (idColaborador != model.ColaboradorIdColaborador || cedula != model.ColaboradorPersonaCedula1)
            return BadRequest(new { mensaje = "La llave del colaborador en la ruta no coincide con el body" });

        var exists = await _context.Liquidacions.AnyAsync(x =>
            x.IdLiquidacion == idLiquidacion &&
            x.ColaboradorIdColaborador == idColaborador &&
            x.ColaboradorPersonaCedula1 == cedula);

        if (!exists)
            return NotFound(new { mensaje = "Liquidación no encontrada" });

        var colaboradorExists = await _context.Colaboradors.AnyAsync(c =>
            c.IdColaborador == model.ColaboradorIdColaborador &&
            c.PersonaCedula1 == model.ColaboradorPersonaCedula1);

        if (!colaboradorExists)
            return BadRequest(new { mensaje = "El colaborador no existe (FK inválida)" });

        var tipoLiquidacionExists = await _context.Tipoliquidacions.AnyAsync(t =>
            t.IdLiquidacion == model.TipoLiquidacionIdLiquidacion);

        if (!tipoLiquidacionExists)
            return BadRequest(new { mensaje = "TipoLiquidacion_idLiquidacion no existe (FK inválida)" });

        _context.Entry(model).State = EntityState.Modified;

        try
        {
            await _context.SaveChangesAsync();
            return NoContent();
        }
        catch (DbUpdateException)
        {
            return BadRequest(new { mensaje = "No se pudo actualizar la Liquidación" });
        }
    }

    [HttpDelete("{idLiquidacion:int}/{idColaborador:int}/{cedula:long}")]
    public async Task<IActionResult> Delete(int idLiquidacion, int idColaborador, long cedula)
    {
        var item = await _context.Liquidacions.FirstOrDefaultAsync(x =>
            x.IdLiquidacion == idLiquidacion &&
            x.ColaboradorIdColaborador == idColaborador &&
            x.ColaboradorPersonaCedula1 == cedula);

        if (item is null)
            return NotFound(new { mensaje = "Liquidación no encontrada" });

        _context.Liquidacions.Remove(item);

        try
        {
            await _context.SaveChangesAsync();
            return NoContent();
        }
        catch (DbUpdateException)
        {
            return BadRequest(new { mensaje = "No se pudo eliminar la Liquidación" });
        }
    }
}
