using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RRHHGM.Data;
using RRHHGM.Data.Entities;

namespace RRHHGM.Controllers;

[ApiController]
[Route("api/[controller]")]
public class ColaboradorController : ControllerBase
{
    private readonly RRHHContext _context;

    public ColaboradorController(RRHHContext context)
    {
        _context = context;
    }

    [HttpGet]
    public async Task<ActionResult<IEnumerable<Colaborador>>> GetAll()
    {
        var data = await _context.Colaboradors
            .AsNoTracking()
            .ToListAsync();

        return Ok(data);
    }

    [HttpGet("{idColaborador:int}/{cedula:long}")]
    public async Task<ActionResult<Colaborador>> GetById(int idColaborador, long cedula)
    {
        var item = await _context.Colaboradors
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.IdColaborador == idColaborador && x.PersonaCedula1 == cedula);

        if (item is null)
            return NotFound(new { mensaje = "Colaborador no encontrado" });

        return Ok(item);
    }

    [HttpPost]
    public async Task<ActionResult<Colaborador>> Create([FromBody] Colaborador model)
    {
        if (model is null)
            return BadRequest(new { mensaje = "Body inválido" });

        var exists = await _context.Colaboradors.AnyAsync(x =>
            x.IdColaborador == model.IdColaborador && x.PersonaCedula1 == model.PersonaCedula1);

        if (exists)
            return Conflict(new { mensaje = "Ya existe un Colaborador con esa llave (idColaborador + cédula)" });

        var personaExists = await _context.Personas.AnyAsync(p => p.Cedula == model.PersonaCedula1);
        if (!personaExists)
            return BadRequest(new { mensaje = "Persona_Cedula1 no existe (FK inválida)" });

        var puestoExists = await _context.Puestos.AnyAsync(p => p.IdPuesto == model.PuestoIdPuesto);
        if (!puestoExists)
            return BadRequest(new { mensaje = "Puesto_idPuesto no existe (FK inválida)" });

        var deptoExists = await _context.Departamentos.AnyAsync(d => d.IdDepartamento == model.DepartamentoIdDepartamento);
        if (!deptoExists)
            return BadRequest(new { mensaje = "Departamento_idDepartamento no existe (FK inválida)" });

        _context.Colaboradors.Add(model);
        await _context.SaveChangesAsync();

        return CreatedAtAction(nameof(GetById),
            new { idColaborador = model.IdColaborador, cedula = model.PersonaCedula1 },
            model);
    }

    [HttpPut("{idColaborador:int}/{cedula:long}")]
    public async Task<IActionResult> Update(int idColaborador, long cedula, [FromBody] Colaborador model)
    {
        if (model is null)
            return BadRequest(new { mensaje = "Body inválido" });

        if (idColaborador != model.IdColaborador || cedula != model.PersonaCedula1)
            return BadRequest(new { mensaje = "La llave de la ruta no coincide con la del body" });

        var exists = await _context.Colaboradors.AnyAsync(x => x.IdColaborador == idColaborador && x.PersonaCedula1 == cedula);
        if (!exists)
            return NotFound(new { mensaje = "Colaborador no encontrado" });

        var personaExists = await _context.Personas.AnyAsync(p => p.Cedula == model.PersonaCedula1);
        if (!personaExists)
            return BadRequest(new { mensaje = "Persona_Cedula1 no existe (FK inválida)" });

        var puestoExists = await _context.Puestos.AnyAsync(p => p.IdPuesto == model.PuestoIdPuesto);
        if (!puestoExists)
            return BadRequest(new { mensaje = "Puesto_idPuesto no existe (FK inválida)" });

        var deptoExists = await _context.Departamentos.AnyAsync(d => d.IdDepartamento == model.DepartamentoIdDepartamento);
        if (!deptoExists)
            return BadRequest(new { mensaje = "Departamento_idDepartamento no existe (FK inválida)" });

        _context.Entry(model).State = EntityState.Modified;

        try
        {
            await _context.SaveChangesAsync();
            return NoContent();
        }
        catch (DbUpdateException)
        {
            return BadRequest(new { mensaje = "No se pudo actualizar el Colaborador" });
        }
    }

    [HttpDelete("{idColaborador:int}/{cedula:long}")]
    public async Task<IActionResult> Delete(int idColaborador, long cedula)
    {
        var item = await _context.Colaboradors
            .FirstOrDefaultAsync(x => x.IdColaborador == idColaborador && x.PersonaCedula1 == cedula);

        if (item is null)
            return NotFound(new { mensaje = "Colaborador no encontrado" });

        _context.Colaboradors.Remove(item);

        try
        {
            await _context.SaveChangesAsync();
            return NoContent();
        }
        catch (DbUpdateException)
        {
            return BadRequest(new { mensaje = "No se pudo eliminar. Puede estar relacionado con usuarios, horarios, etc." });
        }
    }
}