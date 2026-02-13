using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RRHHGM.Data;
using RRHHGM.Data.Entities;

namespace RRHHGM.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AguinaldoController : ControllerBase
{
    private readonly RRHHContext _context;

    public AguinaldoController(RRHHContext context)
    {
        _context = context;
    }

    [HttpGet]
    public async Task<ActionResult<IEnumerable<Aguinaldo>>> GetAll()
    {
        var data = await _context.Aguinaldos
            .AsNoTracking()
            .ToListAsync();

        return Ok(data);
    }

    [HttpGet("{ano:int}/{idColaborador:int}/{cedula:long}")]
    public async Task<ActionResult<Aguinaldo>> GetById(int ano, int idColaborador, long cedula)
    {
        var item = await _context.Aguinaldos
            .AsNoTracking()
            .FirstOrDefaultAsync(x =>
                x.Ano == ano &&
                x.ColaboradorIdColaborador == idColaborador &&
                x.ColaboradorPersonaCedula1 == cedula);

        if (item is null)
            return NotFound(new { mensaje = "Aguinaldo no encontrado" });

        return Ok(item);
    }

    [HttpPost]
    public async Task<ActionResult<Aguinaldo>> Create([FromBody] Aguinaldo model)
    {
        if (model is null)
            return BadRequest(new { mensaje = "Body inválido" });

        var exists = await _context.Aguinaldos.AnyAsync(x =>
            x.Ano == model.Ano &&
            x.ColaboradorIdColaborador == model.ColaboradorIdColaborador &&
            x.ColaboradorPersonaCedula1 == model.ColaboradorPersonaCedula1);

        if (exists)
            return Conflict(new { mensaje = "Ya existe un Aguinaldo con esa llave" });

        var colaboradorExists = await _context.Colaboradors.AnyAsync(c =>
            c.IdColaborador == model.ColaboradorIdColaborador &&
            c.PersonaCedula1 == model.ColaboradorPersonaCedula1);

        if (!colaboradorExists)
            return BadRequest(new { mensaje = "El colaborador no existe (FK inválida)" });

        _context.Aguinaldos.Add(model);
        await _context.SaveChangesAsync();

        return CreatedAtAction(
            nameof(GetById),
            new
            {
                ano = model.Ano,
                idColaborador = model.ColaboradorIdColaborador,
                cedula = model.ColaboradorPersonaCedula1
            },
            model);
    }

    [HttpPut("{ano:int}/{idColaborador:int}/{cedula:long}")]
    public async Task<IActionResult> Update(int ano, int idColaborador, long cedula, [FromBody] Aguinaldo model)
    {
        if (model is null)
            return BadRequest(new { mensaje = "Body inválido" });

        if (ano != model.Ano ||
            idColaborador != model.ColaboradorIdColaborador ||
            cedula != model.ColaboradorPersonaCedula1)
        {
            return BadRequest(new { mensaje = "La llave de la ruta no coincide con la del body" });
        }

        var exists = await _context.Aguinaldos.AnyAsync(x =>
            x.Ano == ano &&
            x.ColaboradorIdColaborador == idColaborador &&
            x.ColaboradorPersonaCedula1 == cedula);

        if (!exists)
            return NotFound(new { mensaje = "Aguinaldo no encontrado" });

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
            return BadRequest(new { mensaje = "No se pudo actualizar el Aguinaldo" });
        }
    }

    [HttpDelete("{ano:int}/{idColaborador:int}/{cedula:long}")]
    public async Task<IActionResult> Delete(int ano, int idColaborador, long cedula)
    {
        var item = await _context.Aguinaldos.FirstOrDefaultAsync(x =>
            x.Ano == ano &&
            x.ColaboradorIdColaborador == idColaborador &&
            x.ColaboradorPersonaCedula1 == cedula);

        if (item is null)
            return NotFound(new { mensaje = "Aguinaldo no encontrado" });

        _context.Aguinaldos.Remove(item);

        try
        {
            await _context.SaveChangesAsync();
            return NoContent();
        }
        catch (DbUpdateException)
        {
            return BadRequest(new { mensaje = "No se pudo eliminar el Aguinaldo" });
        }
    }
}