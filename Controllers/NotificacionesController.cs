using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RRHHGM.Data;
using RRHHGM.Data.Entities;

namespace RRHHGM.Controllers;

[ApiController]
[Route("api/[controller]")]
public class NotificacionesController : ControllerBase
{
    private readonly RRHHContext _context;

    public NotificacionesController(RRHHContext context)
    {
        _context = context;
    }

    [HttpGet]
    public async Task<ActionResult<IEnumerable<Notificacione>>> GetAll()
    {
        var data = await _context.Notificaciones
            .AsNoTracking()
            .ToListAsync();

        return Ok(data);
    }

    [HttpGet("{idNotificacion:int}/{idColaborador:int}/{cedula:long}")]
    public async Task<ActionResult<Notificacione>> GetById(int idNotificacion, int idColaborador, long cedula)
    {
        var item = await _context.Notificaciones
            .AsNoTracking()
            .FirstOrDefaultAsync(x =>
                x.IdNotificacion == idNotificacion &&
                x.ColaboradorIdColaborador == idColaborador &&
                x.ColaboradorPersonaCedula1 == cedula);

        if (item is null)
            return NotFound(new { mensaje = "Notificación no encontrada" });

        return Ok(item);
    }

    [HttpPost]
    public async Task<ActionResult<Notificacione>> Create([FromBody] Notificacione model)
    {
        if (model is null)
            return BadRequest(new { mensaje = "Body inválido" });

        var exists = await _context.Notificaciones.AnyAsync(x =>
            x.IdNotificacion == model.IdNotificacion &&
            x.ColaboradorIdColaborador == model.ColaboradorIdColaborador &&
            x.ColaboradorPersonaCedula1 == model.ColaboradorPersonaCedula1);

        if (exists)
            return Conflict(new { mensaje = "Ya existe una Notificación con esa llave" });

        var colaboradorExists = await _context.Colaboradors.AnyAsync(c =>
            c.IdColaborador == model.ColaboradorIdColaborador &&
            c.PersonaCedula1 == model.ColaboradorPersonaCedula1);

        if (!colaboradorExists)
            return BadRequest(new { mensaje = "El colaborador no existe (FK inválida)" });

        _context.Notificaciones.Add(model);

        try
        {
            await _context.SaveChangesAsync();
            return CreatedAtAction(
                nameof(GetById),
                new { idNotificacion = model.IdNotificacion, idColaborador = model.ColaboradorIdColaborador, cedula = model.ColaboradorPersonaCedula1 },
                model
            );
        }
        catch (DbUpdateException)
        {
            return BadRequest(new { mensaje = "No se pudo crear la Notificación" });
        }
    }

    [HttpPut("{idNotificacion:int}/{idColaborador:int}/{cedula:long}")]
    public async Task<IActionResult> Update(int idNotificacion, int idColaborador, long cedula, [FromBody] Notificacione model)
    {
        if (model is null)
            return BadRequest(new { mensaje = "Body inválido" });

        if (idNotificacion != model.IdNotificacion ||
            idColaborador != model.ColaboradorIdColaborador ||
            cedula != model.ColaboradorPersonaCedula1)
        {
            return BadRequest(new { mensaje = "La llave de la ruta no coincide con la del body" });
        }

        var exists = await _context.Notificaciones.AnyAsync(x =>
            x.IdNotificacion == idNotificacion &&
            x.ColaboradorIdColaborador == idColaborador &&
            x.ColaboradorPersonaCedula1 == cedula);

        if (!exists)
            return NotFound(new { mensaje = "Notificación no encontrada" });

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
            return BadRequest(new { mensaje = "No se pudo actualizar la Notificación" });
        }
    }

    [HttpDelete("{idNotificacion:int}/{idColaborador:int}/{cedula:long}")]
    public async Task<IActionResult> Delete(int idNotificacion, int idColaborador, long cedula)
    {
        var item = await _context.Notificaciones.FirstOrDefaultAsync(x =>
            x.IdNotificacion == idNotificacion &&
            x.ColaboradorIdColaborador == idColaborador &&
            x.ColaboradorPersonaCedula1 == cedula);

        if (item is null)
            return NotFound(new { mensaje = "Notificación no encontrada" });

        _context.Notificaciones.Remove(item);

        try
        {
            await _context.SaveChangesAsync();
            return NoContent();
        }
        catch (DbUpdateException)
        {
            return BadRequest(new { mensaje = "No se pudo eliminar la Notificación" });
        }
    }
}
