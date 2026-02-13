using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RRHHGM.Data;
using RRHHGM.Data.Entities;

namespace RRHHGM.Controllers;

[ApiController]
[Route("api/[controller]")]
public class DistritoController : ControllerBase
{
    private readonly RRHHContext _context;

    public DistritoController(RRHHContext context)
    {
        _context = context;
    }

    [HttpGet]
    public async Task<ActionResult<IEnumerable<Distrito>>> GetAll()
    {
        var data = await _context.Distritos
            .AsNoTracking()
            .ToListAsync();

        return Ok(data);
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<Distrito>> GetById(int id)
    {
        var item = await _context.Distritos
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.IsDistrito == id);

        if (item is null)
            return NotFound(new { mensaje = "Distrito no encontrado" });

        return Ok(item);
    }

    [HttpPost]
    public async Task<ActionResult<Distrito>> Create([FromBody] Distrito model)
    {
        if (model is null)
            return BadRequest(new { mensaje = "Body inválido" });

        var exists = await _context.Distritos.AnyAsync(x => x.IsDistrito == model.IsDistrito);
        if (exists)
            return Conflict(new { mensaje = "Ya existe un Distrito con ese id" });

        var cantonExists = await _context.Cantons.AnyAsync(c => c.IdCanton == model.CantonIdCanton);
        if (!cantonExists)
            return BadRequest(new { mensaje = "Canton_idCanton no existe (FK inválida)" });

        _context.Distritos.Add(model);
        await _context.SaveChangesAsync();

        return CreatedAtAction(nameof(GetById), new { id = model.IsDistrito }, model);
    }

    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, [FromBody] Distrito model)
    {
        if (model is null)
            return BadRequest(new { mensaje = "Body inválido" });

        if (id != model.IsDistrito)
            return BadRequest(new { mensaje = "El id de la ruta no coincide con el id del body" });

        var exists = await _context.Distritos.AnyAsync(x => x.IsDistrito == id);
        if (!exists)
            return NotFound(new { mensaje = "Distrito no encontrado" });

        var cantonExists = await _context.Cantons.AnyAsync(c => c.IdCanton == model.CantonIdCanton);
        if (!cantonExists)
            return BadRequest(new { mensaje = "Canton_idCanton no existe (FK inválida)" });

        _context.Entry(model).State = EntityState.Modified;

        try
        {
            await _context.SaveChangesAsync();
            return NoContent();
        }
        catch (DbUpdateException)
        {
            return BadRequest(new { mensaje = "No se pudo actualizar el Distrito" });
        }
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        var item = await _context.Distritos.FirstOrDefaultAsync(x => x.IsDistrito == id);
        if (item is null)
            return NotFound(new { mensaje = "Distrito no encontrado" });

        _context.Distritos.Remove(item);

        try
        {
            await _context.SaveChangesAsync();
            return NoContent();
        }
        catch (DbUpdateException)
        {
            return BadRequest(new { mensaje = "No se pudo eliminar. Puede estar relacionado con direcciones." });
        }
    }
}