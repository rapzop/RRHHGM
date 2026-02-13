using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RRHHGM.Data;
using RRHHGM.Data.Entities;

namespace RRHHGM.Controllers;

[ApiController]
[Route("api/[controller]")]
public class TipoPermisoController : ControllerBase
{
    private readonly RRHHContext _context;

    public TipoPermisoController(RRHHContext context)
    {
        _context = context;
    }

    [HttpGet]
    public async Task<ActionResult<IEnumerable<Tipopermiso>>> GetAll()
    {
        var data = await _context.Tipopermisos
            .AsNoTracking()
            .ToListAsync();

        return Ok(data);
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<Tipopermiso>> GetById(int id)
    {
        var item = await _context.Tipopermisos
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.IdPermiso == id);

        if (item is null)
            return NotFound(new { mensaje = "Tipo de permiso no encontrado" });

        return Ok(item);
    }

    [HttpPost]
    public async Task<ActionResult<Tipopermiso>> Create([FromBody] Tipopermiso model)
    {
        if (model is null)
            return BadRequest(new { mensaje = "Body inválido" });

        var exists = await _context.Tipopermisos.AnyAsync(x => x.IdPermiso == model.IdPermiso);
        if (exists)
            return Conflict(new { mensaje = "Ya existe un Tipo de permiso con ese id" });

        _context.Tipopermisos.Add(model);
        await _context.SaveChangesAsync();

        return CreatedAtAction(nameof(GetById), new { id = model.IdPermiso }, model);
    }

    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, [FromBody] Tipopermiso model)
    {
        if (model is null)
            return BadRequest(new { mensaje = "Body inválido" });

        if (id != model.IdPermiso)
            return BadRequest(new { mensaje = "El id de la ruta no coincide con el id del body" });

        var exists = await _context.Tipopermisos.AnyAsync(x => x.IdPermiso == id);
        if (!exists)
            return NotFound(new { mensaje = "Tipo de permiso no encontrado" });

        _context.Entry(model).State = EntityState.Modified;

        try
        {
            await _context.SaveChangesAsync();
            return NoContent();
        }
        catch (DbUpdateException)
        {
            return BadRequest(new { mensaje = "No se pudo actualizar el Tipo de permiso" });
        }
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        var item = await _context.Tipopermisos.FirstOrDefaultAsync(x => x.IdPermiso == id);
        if (item is null)
            return NotFound(new { mensaje = "Tipo de permiso no encontrado" });

        _context.Tipopermisos.Remove(item);

        try
        {
            await _context.SaveChangesAsync();
            return NoContent();
        }
        catch (DbUpdateException)
        {
            return BadRequest(new { mensaje = "No se pudo eliminar. Puede estar relacionado con permisos." });
        }
    }
}