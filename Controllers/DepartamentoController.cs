using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RRHHGM.Data;
using RRHHGM.Data.Entities;

namespace RRHHGM.Controllers;

[ApiController]
[Route("api/[controller]")]
public class DepartamentoController : ControllerBase
{
    private readonly RRHHContext _context;

    public DepartamentoController(RRHHContext context)
    {
        _context = context;
    }

    [HttpGet]
    public async Task<ActionResult<IEnumerable<Departamento>>> GetAll()
    {
        var data = await _context.Departamentos
            .AsNoTracking()
            .ToListAsync();

        return Ok(data);
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<Departamento>> GetById(int id)
    {
        var item = await _context.Departamentos
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.IdDepartamento == id);

        if (item is null)
            return NotFound(new { mensaje = "Departamento no encontrado" });

        return Ok(item);
    }

    [HttpPost]
    public async Task<ActionResult<Departamento>> Create([FromBody] Departamento model)
    {
        if (model is null)
            return BadRequest(new { mensaje = "Body inválido" });

        var exists = await _context.Departamentos.AnyAsync(x => x.IdDepartamento == model.IdDepartamento);
        if (exists)
            return Conflict(new { mensaje = "Ya existe un Departamento con ese id" });

        _context.Departamentos.Add(model);
        await _context.SaveChangesAsync();

        return CreatedAtAction(nameof(GetById), new { id = model.IdDepartamento }, model);
    }

    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, [FromBody] Departamento model)
    {
        if (model is null)
            return BadRequest(new { mensaje = "Body inválido" });

        if (id != model.IdDepartamento)
            return BadRequest(new { mensaje = "El id de la ruta no coincide con el id del body" });

        var exists = await _context.Departamentos.AnyAsync(x => x.IdDepartamento == id);
        if (!exists)
            return NotFound(new { mensaje = "Departamento no encontrado" });

        _context.Entry(model).State = EntityState.Modified;

        try
        {
            await _context.SaveChangesAsync();
            return NoContent();
        }
        catch (DbUpdateException)
        {
            return BadRequest(new { mensaje = "No se pudo actualizar el Departamento" });
        }
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        var item = await _context.Departamentos.FirstOrDefaultAsync(x => x.IdDepartamento == id);
        if (item is null)
            return NotFound(new { mensaje = "Departamento no encontrado" });

        _context.Departamentos.Remove(item);

        try
        {
            await _context.SaveChangesAsync();
            return NoContent();
        }
        catch (DbUpdateException)
        {
            return BadRequest(new { mensaje = "No se pudo eliminar. Puede estar relacionado con colaboradores." });
        }
    }
}