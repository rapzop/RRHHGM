using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RRHHGM.Data;
using RRHHGM.Data.Entities;

namespace RRHHGM.Controllers;

[ApiController]
[Route("api/[controller]")]
public class CantonController : ControllerBase
{
    private readonly RRHHContext _context;

    public CantonController(RRHHContext context)
    {
        _context = context;
    }

    [HttpGet]
    public async Task<ActionResult<IEnumerable<Canton>>> GetAll()
    {
        var data = await _context.Cantons
            .AsNoTracking()
            .ToListAsync();

        return Ok(data);
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<Canton>> GetById(int id)
    {
        var item = await _context.Cantons
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.IdCanton == id);

        if (item is null)
            return NotFound(new { mensaje = "Cantón no encontrado" });

        return Ok(item);
    }

    [HttpPost]
    public async Task<ActionResult<Canton>> Create([FromBody] Canton model)
    {
        if (model is null)
            return BadRequest(new { mensaje = "Body inválido" });

        var exists = await _context.Cantons.AnyAsync(x => x.IdCanton == model.IdCanton);
        if (exists)
            return Conflict(new { mensaje = "Ya existe un Cantón con ese id" });

        var provinciaExists = await _context.Provincia.AnyAsync(p => p.IdProvincia == model.ProvinciaIdProvincia);
        if (!provinciaExists)
            return BadRequest(new { mensaje = "Provincia_idProvincia no existe (FK inválida)" });

        _context.Cantons.Add(model);
        await _context.SaveChangesAsync();

        return CreatedAtAction(nameof(GetById), new { id = model.IdCanton }, model);
    }

    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, [FromBody] Canton model)
    {
        if (model is null)
            return BadRequest(new { mensaje = "Body inválido" });

        if (id != model.IdCanton)
            return BadRequest(new { mensaje = "El id de la ruta no coincide con el id del body" });

        var exists = await _context.Cantons.AnyAsync(x => x.IdCanton == id);
        if (!exists)
            return NotFound(new { mensaje = "Cantón no encontrado" });

        var provinciaExists = await _context.Provincia.AnyAsync(p => p.IdProvincia == model.ProvinciaIdProvincia);
        if (!provinciaExists)
            return BadRequest(new { mensaje = "Provincia_idProvincia no existe (FK inválida)" });

        _context.Entry(model).State = EntityState.Modified;

        try
        {
            await _context.SaveChangesAsync();
            return NoContent();
        }
        catch (DbUpdateException)
        {
            return BadRequest(new { mensaje = "No se pudo actualizar el Cantón" });
        }
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        var item = await _context.Cantons.FirstOrDefaultAsync(x => x.IdCanton == id);
        if (item is null)
            return NotFound(new { mensaje = "Cantón no encontrado" });

        _context.Cantons.Remove(item);

        try
        {
            await _context.SaveChangesAsync();
            return NoContent();
        }
        catch (DbUpdateException)
        {
            return BadRequest(new { mensaje = "No se pudo eliminar. Puede estar relacionado con distritos." });
        }
    }
}