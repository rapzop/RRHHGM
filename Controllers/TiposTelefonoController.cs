using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RRHHGM.Data;
using RRHHGM.Data.Entities;

namespace RRHHGM.Controllers;

[ApiController]
[Route("api/[controller]")]
public class TiposTelefonoController : ControllerBase
{
    private readonly RRHHContext _context;

    public TiposTelefonoController(RRHHContext context)
    {
        _context = context;
    }

    [HttpGet]
    public async Task<ActionResult<IEnumerable<Tipostelefono>>> GetAll()
    {
        var data = await _context.Tipostelefonos
            .AsNoTracking()
            .ToListAsync();

        return Ok(data);
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<Tipostelefono>> GetById(int id)
    {
        var item = await _context.Tipostelefonos
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.IdTiposTelefono == id);

        if (item is null)
            return NotFound(new { mensaje = "Tipo de teléfono no encontrado" });

        return Ok(item);
    }

    [HttpPost]
    public async Task<ActionResult<Tipostelefono>> Create([FromBody] Tipostelefono model)
    {
        if (model is null)
            return BadRequest(new { mensaje = "Body inválido" });

        var exists = await _context.Tipostelefonos.AnyAsync(x => x.IdTiposTelefono == model.IdTiposTelefono);
        if (exists)
            return Conflict(new { mensaje = "Ya existe un Tipo de teléfono con ese id" });

        _context.Tipostelefonos.Add(model);
        await _context.SaveChangesAsync();

        return CreatedAtAction(nameof(GetById), new { id = model.IdTiposTelefono }, model);
    }

    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, [FromBody] Tipostelefono model)
    {
        if (model is null)
            return BadRequest(new { mensaje = "Body inválido" });

        if (id != model.IdTiposTelefono)
            return BadRequest(new { mensaje = "El id de la ruta no coincide con el id del body" });

        var exists = await _context.Tipostelefonos.AnyAsync(x => x.IdTiposTelefono == id);
        if (!exists)
            return NotFound(new { mensaje = "Tipo de teléfono no encontrado" });

        _context.Entry(model).State = EntityState.Modified;

        try
        {
            await _context.SaveChangesAsync();
            return NoContent();
        }
        catch (DbUpdateException)
        {
            return BadRequest(new { mensaje = "No se pudo actualizar el Tipo de teléfono" });
        }
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        var item = await _context.Tipostelefonos.FirstOrDefaultAsync(x => x.IdTiposTelefono == id);
        if (item is null)
            return NotFound(new { mensaje = "Tipo de teléfono no encontrado" });

        _context.Tipostelefonos.Remove(item);

        try
        {
            await _context.SaveChangesAsync();
            return NoContent();
        }
        catch (DbUpdateException)
        {
            return BadRequest(new { mensaje = "No se pudo eliminar. Puede estar relacionado con teléfonos." });
        }
    }
}