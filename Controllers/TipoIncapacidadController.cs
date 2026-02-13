using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RRHHGM.Data;
using RRHHGM.Data.Entities;

namespace RRHHGM.Controllers;

[ApiController]
[Route("api/[controller]")]
public class TipoIncapacidadController : ControllerBase
{
    private readonly RRHHContext _context;

    public TipoIncapacidadController(RRHHContext context)
    {
        _context = context;
    }

    [HttpGet]
    public async Task<ActionResult<IEnumerable<Tipoincapacidad>>> GetAll()
    {
        var data = await _context.Tipoincapacidads
            .AsNoTracking()
            .ToListAsync();

        return Ok(data);
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<Tipoincapacidad>> GetById(int id)
    {
        var item = await _context.Tipoincapacidads
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.IdIncapacidad == id);

        if (item is null)
            return NotFound(new { mensaje = "Tipo de incapacidad no encontrado" });

        return Ok(item);
    }

    [HttpPost]
    public async Task<ActionResult<Tipoincapacidad>> Create([FromBody] Tipoincapacidad model)
    {
        if (model is null)
            return BadRequest(new { mensaje = "Body inválido" });

        var exists = await _context.Tipoincapacidads.AnyAsync(x => x.IdIncapacidad == model.IdIncapacidad);
        if (exists)
            return Conflict(new { mensaje = "Ya existe un Tipo de incapacidad con ese id" });

        _context.Tipoincapacidads.Add(model);
        await _context.SaveChangesAsync();

        return CreatedAtAction(nameof(GetById), new { id = model.IdIncapacidad }, model);
    }

    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, [FromBody] Tipoincapacidad model)
    {
        if (model is null)
            return BadRequest(new { mensaje = "Body inválido" });

        if (id != model.IdIncapacidad)
            return BadRequest(new { mensaje = "El id de la ruta no coincide con el id del body" });

        var exists = await _context.Tipoincapacidads.AnyAsync(x => x.IdIncapacidad == id);
        if (!exists)
            return NotFound(new { mensaje = "Tipo de incapacidad no encontrado" });

        _context.Entry(model).State = EntityState.Modified;

        try
        {
            await _context.SaveChangesAsync();
            return NoContent();
        }
        catch (DbUpdateException)
        {
            return BadRequest(new { mensaje = "No se pudo actualizar el Tipo de incapacidad" });
        }
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        var item = await _context.Tipoincapacidads.FirstOrDefaultAsync(x => x.IdIncapacidad == id);
        if (item is null)
            return NotFound(new { mensaje = "Tipo de incapacidad no encontrado" });

        _context.Tipoincapacidads.Remove(item);

        try
        {
            await _context.SaveChangesAsync();
            return NoContent();
        }
        catch (DbUpdateException)
        {
            return BadRequest(new { mensaje = "No se pudo eliminar. Puede estar relacionado con incapacidades." });
        }
    }
}