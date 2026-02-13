using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RRHHGM.Data;
using RRHHGM.Data.Entities;

namespace RRHHGM.Controllers;

[ApiController]
[Route("api/[controller]")]
public class NominaController : ControllerBase
{
    private readonly RRHHContext _context;

    public NominaController(RRHHContext context)
    {
        _context = context;
    }

    [HttpGet]
    public async Task<ActionResult<IEnumerable<Nomina>>> GetAll()
    {
        var data = await _context.Nominas
            .AsNoTracking()
            .ToListAsync();

        return Ok(data);
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<Nomina>> GetById(int id)
    {
        var item = await _context.Nominas
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.IdNomina == id);

        if (item is null)
            return NotFound(new { mensaje = "Nómina no encontrada" });

        return Ok(item);
    }

    [HttpPost]
    public async Task<ActionResult<Nomina>> Create([FromBody] Nomina model)
    {
        if (model is null)
            return BadRequest(new { mensaje = "Body inválido" });

        var exists = await _context.Nominas.AnyAsync(x => x.IdNomina == model.IdNomina);
        if (exists)
            return Conflict(new { mensaje = "Ya existe una Nómina con ese id" });

        var colaboradorExists = await _context.Colaboradors.AnyAsync(c =>
            c.IdColaborador == model.ColaboradorIdColaborador &&
            c.PersonaCedula1 == model.ColaboradorPersonaCedula1);

        if (!colaboradorExists)
            return BadRequest(new { mensaje = "El colaborador no existe (FK inválida)" });

        _context.Nominas.Add(model);
        await _context.SaveChangesAsync();

        return CreatedAtAction(nameof(GetById), new { id = model.IdNomina }, model);
    }

    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, [FromBody] Nomina model)
    {
        if (model is null)
            return BadRequest(new { mensaje = "Body inválido" });

        if (id != model.IdNomina)
            return BadRequest(new { mensaje = "El id de la ruta no coincide con el id del body" });

        var exists = await _context.Nominas.AnyAsync(x => x.IdNomina == id);
        if (!exists)
            return NotFound(new { mensaje = "Nómina no encontrada" });

        var colaboradorExists = await _context.Colaboradors.AnyAsync(c =>
            c.IdColaborador == model.ColaboradorIdColaborador &&
            c.PersonaCedula1 == model.ColaboradorPersonaCedula1);

        if (!colaboradorExists)
            return BadRequest(new { mensaje = "El colaborador no existe (FK inválida)" });

        _context.Entry(model).State = EntityState.Modified;

        try
        {
            await _context.SaveChangesAsync();
            return NoContent();
        }
        catch (DbUpdateException)
        {
            return BadRequest(new { mensaje = "No se pudo actualizar la Nómina" });
        }
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        var item = await _context.Nominas.FirstOrDefaultAsync(x => x.IdNomina == id);
        if (item is null)
            return NotFound(new { mensaje = "Nómina no encontrada" });

        _context.Nominas.Remove(item);

        try
        {
            await _context.SaveChangesAsync();
            return NoContent();
        }
        catch (DbUpdateException)
        {
            return BadRequest(new { mensaje = "No se pudo eliminar la Nómina" });
        }
    }
}
