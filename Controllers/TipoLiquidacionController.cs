using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RRHHGM.Data;
using RRHHGM.Data.Entities;

namespace RRHHGM.Controllers;

[ApiController]
[Route("api/[controller]")]
public class TipoLiquidacionController : ControllerBase
{
    private readonly RRHHContext _context;

    public TipoLiquidacionController(RRHHContext context)
    {
        _context = context;
    }

    [HttpGet]
    public async Task<ActionResult<IEnumerable<Tipoliquidacion>>> GetAll()
    {
        var data = await _context.Tipoliquidacions
            .AsNoTracking()
            .ToListAsync();

        return Ok(data);
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<Tipoliquidacion>> GetById(int id)
    {
        var item = await _context.Tipoliquidacions
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.IdLiquidacion == id);

        if (item is null)
            return NotFound(new { mensaje = "Tipo de liquidación no encontrado" });

        return Ok(item);
    }

    [HttpPost]
    public async Task<ActionResult<Tipoliquidacion>> Create([FromBody] Tipoliquidacion model)
    {
        if (model is null)
            return BadRequest(new { mensaje = "Body inválido" });

        var exists = await _context.Tipoliquidacions.AnyAsync(x => x.IdLiquidacion == model.IdLiquidacion);
        if (exists)
            return Conflict(new { mensaje = "Ya existe un Tipo de liquidación con ese id" });

        _context.Tipoliquidacions.Add(model);
        await _context.SaveChangesAsync();

        return CreatedAtAction(nameof(GetById), new { id = model.IdLiquidacion }, model);
    }

    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, [FromBody] Tipoliquidacion model)
    {
        if (model is null)
            return BadRequest(new { mensaje = "Body inválido" });

        if (id != model.IdLiquidacion)
            return BadRequest(new { mensaje = "El id de la ruta no coincide con el id del body" });

        var exists = await _context.Tipoliquidacions.AnyAsync(x => x.IdLiquidacion == id);
        if (!exists)
            return NotFound(new { mensaje = "Tipo de liquidación no encontrado" });

        _context.Entry(model).State = EntityState.Modified;

        try
        {
            await _context.SaveChangesAsync();
            return NoContent();
        }
        catch (DbUpdateException)
        {
            return BadRequest(new { mensaje = "No se pudo actualizar el Tipo de liquidación" });
        }
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        var item = await _context.Tipoliquidacions.FirstOrDefaultAsync(x => x.IdLiquidacion == id);
        if (item is null)
            return NotFound(new { mensaje = "Tipo de liquidación no encontrado" });

        _context.Tipoliquidacions.Remove(item);

        try
        {
            await _context.SaveChangesAsync();
            return NoContent();
        }
        catch (DbUpdateException)
        {
            return BadRequest(new { mensaje = "No se pudo eliminar. Puede estar relacionado con liquidaciones." });
        }
    }
}