using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RRHHGM.Data;
using RRHHGM.Data.Entities;

namespace RRHHGM.Controllers;

[ApiController]
[Route("api/[controller]")]
public class MovimientosController : ControllerBase
{
    private readonly RRHHContext _context;

    public MovimientosController(RRHHContext context)
    {
        _context = context;
    }

    [HttpGet]
    public async Task<ActionResult<IEnumerable<Movimiento>>> GetAll()
    {
        var data = await _context.Movimientos
            .AsNoTracking()
            .ToListAsync();

        return Ok(data);
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<Movimiento>> GetById(int id)
    {
        var item = await _context.Movimientos
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.IdMovimientos == id);

        if (item is null)
            return NotFound(new { mensaje = "Movimiento no encontrado" });

        return Ok(item);
    }

    [HttpPost]
    public async Task<ActionResult<Movimiento>> Create([FromBody] Movimiento model)
    {
        if (model is null)
            return BadRequest(new { mensaje = "Body inválido" });

        var exists = await _context.Movimientos.AnyAsync(x => x.IdMovimientos == model.IdMovimientos);
        if (exists)
            return Conflict(new { mensaje = "Ya existe un Movimiento con ese id" });

        _context.Movimientos.Add(model);
        await _context.SaveChangesAsync();

        return CreatedAtAction(nameof(GetById), new { id = model.IdMovimientos }, model);
    }

    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, [FromBody] Movimiento model)
    {
        if (model is null)
            return BadRequest(new { mensaje = "Body inválido" });

        if (id != model.IdMovimientos)
            return BadRequest(new { mensaje = "El id de la ruta no coincide con el id del body" });

        var exists = await _context.Movimientos.AnyAsync(x => x.IdMovimientos == id);
        if (!exists)
            return NotFound(new { mensaje = "Movimiento no encontrado" });

        _context.Entry(model).State = EntityState.Modified;

        try
        {
            await _context.SaveChangesAsync();
            return NoContent();
        }
        catch (DbUpdateException)
        {
            return BadRequest(new { mensaje = "No se pudo actualizar el Movimiento" });
        }
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        var item = await _context.Movimientos.FirstOrDefaultAsync(x => x.IdMovimientos == id);
        if (item is null)
            return NotFound(new { mensaje = "Movimiento no encontrado" });

        _context.Movimientos.Remove(item);

        try
        {
            await _context.SaveChangesAsync();
            return NoContent();
        }
        catch (DbUpdateException)
        {
            return BadRequest(new { mensaje = "No se pudo eliminar. Puede estar relacionado con asistencia." });
        }
    }
}