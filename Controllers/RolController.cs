using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RRHHGM.Data;
using RRHHGM.Data.Entities;

namespace RRHHGM.Controllers;

[ApiController]
[Route("api/[controller]")]
public class RolController : ControllerBase
{
    private readonly RRHHContext _context;

    public RolController(RRHHContext context)
    {
        _context = context;
    }

    [HttpGet]
    public async Task<ActionResult<IEnumerable<Rol>>> GetAll()
    {
        var data = await _context.Rols
            .AsNoTracking()
            .ToListAsync();

        return Ok(data);
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<Rol>> GetById(int id)
    {
        var item = await _context.Rols
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.Idrolcolaborador == id);

        if (item is null)
            return NotFound(new { mensaje = "Rol no encontrado" });

        return Ok(item);
    }

    [HttpPost]
    public async Task<ActionResult<Rol>> Create([FromBody] Rol model)
    {
        if (model is null)
            return BadRequest(new { mensaje = "Body inválido" });

        var exists = await _context.Rols.AnyAsync(x => x.Idrolcolaborador == model.Idrolcolaborador);
        if (exists)
            return Conflict(new { mensaje = "Ya existe un Rol con ese id" });

        _context.Rols.Add(model);
        await _context.SaveChangesAsync();

        return CreatedAtAction(nameof(GetById), new { id = model.Idrolcolaborador }, model);
    }

    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, [FromBody] Rol model)
    {
        if (model is null)
            return BadRequest(new { mensaje = "Body inválido" });

        if (id != model.Idrolcolaborador)
            return BadRequest(new { mensaje = "El id de la ruta no coincide con el id del body" });

        var exists = await _context.Rols.AnyAsync(x => x.Idrolcolaborador == id);
        if (!exists)
            return NotFound(new { mensaje = "Rol no encontrado" });

        _context.Entry(model).State = EntityState.Modified;

        try
        {
            await _context.SaveChangesAsync();
            return NoContent();
        }
        catch (DbUpdateException)
        {
            return BadRequest(new { mensaje = "No se pudo actualizar el Rol" });
        }
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        var item = await _context.Rols.FirstOrDefaultAsync(x => x.Idrolcolaborador == id);
        if (item is null)
            return NotFound(new { mensaje = "Rol no encontrado" });

        _context.Rols.Remove(item);

        try
        {
            await _context.SaveChangesAsync();
            return NoContent();
        }
        catch (DbUpdateException)
        {
            return BadRequest(new { mensaje = "No se pudo eliminar. Puede estar relacionado con usuarios u otras tablas." });
        }
    }
}