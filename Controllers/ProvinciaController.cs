using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RRHHGM.Data;
using RRHHGM.Data.Entities;

namespace RRHHGM.Controllers;

[ApiController]
[Route("api/[controller]")]
public class ProvinciaController : ControllerBase
{
    private readonly RRHHContext _context;

    public ProvinciaController(RRHHContext context)
    {
        _context = context;
    }

    [HttpGet]
    public async Task<ActionResult<IEnumerable<Provincium>>> GetAll()
    {
        var data = await _context.Provincia
            .AsNoTracking()
            .ToListAsync();

        return Ok(data);
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<Provincium>> GetById(int id)
    {
        var item = await _context.Provincia
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.IdProvincia == id);

        if (item is null)
            return NotFound(new { mensaje = "Provincia no encontrada" });

        return Ok(item);
    }

    [HttpPost]
    public async Task<ActionResult<Provincium>> Create([FromBody] Provincium model)
    {
        if (model is null)
            return BadRequest(new { mensaje = "Body inválido" });

        var exists = await _context.Provincia.AnyAsync(x => x.IdProvincia == model.IdProvincia);
        if (exists)
            return Conflict(new { mensaje = "Ya existe una Provincia con ese id" });

        _context.Provincia.Add(model);
        await _context.SaveChangesAsync();

        return CreatedAtAction(nameof(GetById), new { id = model.IdProvincia }, model);
    }

    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, [FromBody] Provincium model)
    {
        if (model is null)
            return BadRequest(new { mensaje = "Body inválido" });

        if (id != model.IdProvincia)
            return BadRequest(new { mensaje = "El id de la ruta no coincide con el id del body" });

        var exists = await _context.Provincia.AnyAsync(x => x.IdProvincia == id);
        if (!exists)
            return NotFound(new { mensaje = "Provincia no encontrada" });

        _context.Entry(model).State = EntityState.Modified;

        try
        {
            await _context.SaveChangesAsync();
            return NoContent();
        }
        catch (DbUpdateException)
        {
            return BadRequest(new { mensaje = "No se pudo actualizar la Provincia" });
        }
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        var item = await _context.Provincia.FirstOrDefaultAsync(x => x.IdProvincia == id);
        if (item is null)
            return NotFound(new { mensaje = "Provincia no encontrada" });

        _context.Provincia.Remove(item);

        try
        {
            await _context.SaveChangesAsync();
            return NoContent();
        }
        catch (DbUpdateException)
        {
            return BadRequest(new { mensaje = "No se pudo eliminar. Puede estar relacionada con cantones." });
        }
    }
}