using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RRHHGM.Data;
using RRHHGM.Data.Entities;

namespace RRHHGM.Controllers;

[ApiController]
[Route("api/[controller]")]
public class TiposCorreoElectronicoController : ControllerBase
{
    private readonly RRHHContext _context;

    public TiposCorreoElectronicoController(RRHHContext context)
    {
        _context = context;
    }

    [HttpGet]
    public async Task<ActionResult<IEnumerable<Tiposcorreoelectronico>>> GetAll()
    {
        var data = await _context.Tiposcorreoelectronicos
            .AsNoTracking()
            .ToListAsync();

        return Ok(data);
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<Tiposcorreoelectronico>> GetById(int id)
    {
        var item = await _context.Tiposcorreoelectronicos
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.IdTiposCorreoElectronico == id);

        if (item is null)
            return NotFound(new { mensaje = "Tipo de correo no encontrado" });

        return Ok(item);
    }

    [HttpPost]
    public async Task<ActionResult<Tiposcorreoelectronico>> Create([FromBody] Tiposcorreoelectronico model)
    {
        if (model is null)
            return BadRequest(new { mensaje = "Body inválido" });

        var exists = await _context.Tiposcorreoelectronicos.AnyAsync(x => x.IdTiposCorreoElectronico == model.IdTiposCorreoElectronico);
        if (exists)
            return Conflict(new { mensaje = "Ya existe un Tipo de correo con ese id" });

        _context.Tiposcorreoelectronicos.Add(model);
        await _context.SaveChangesAsync();

        return CreatedAtAction(nameof(GetById), new { id = model.IdTiposCorreoElectronico }, model);
    }

    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, [FromBody] Tiposcorreoelectronico model)
    {
        if (model is null)
            return BadRequest(new { mensaje = "Body inválido" });

        if (id != model.IdTiposCorreoElectronico)
            return BadRequest(new { mensaje = "El id de la ruta no coincide con el id del body" });

        var exists = await _context.Tiposcorreoelectronicos.AnyAsync(x => x.IdTiposCorreoElectronico == id);
        if (!exists)
            return NotFound(new { mensaje = "Tipo de correo no encontrado" });

        _context.Entry(model).State = EntityState.Modified;

        try
        {
            await _context.SaveChangesAsync();
            return NoContent();
        }
        catch (DbUpdateException)
        {
            return BadRequest(new { mensaje = "No se pudo actualizar el Tipo de correo" });
        }
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        var item = await _context.Tiposcorreoelectronicos.FirstOrDefaultAsync(x => x.IdTiposCorreoElectronico == id);
        if (item is null)
            return NotFound(new { mensaje = "Tipo de correo no encontrado" });

        _context.Tiposcorreoelectronicos.Remove(item);

        try
        {
            await _context.SaveChangesAsync();
            return NoContent();
        }
        catch (DbUpdateException)
        {
            return BadRequest(new { mensaje = "No se pudo eliminar. Puede estar relacionado con correos." });
        }
    }
}
