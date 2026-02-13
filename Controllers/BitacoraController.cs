using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RRHHGM.Data;
using RRHHGM.Data.Entities;

namespace RRHHGM.Controllers;

[ApiController]
[Route("api/[controller]")]
public class BitacoraController : ControllerBase
{
    private readonly RRHHContext _context;

    public BitacoraController(RRHHContext context)
    {
        _context = context;
    }

    [HttpGet]
    public async Task<ActionResult<IEnumerable<Bitacora>>> GetAll()
    {
        var data = await _context.Bitacoras
            .AsNoTracking()
            .ToListAsync();

        return Ok(data);
    }

    [HttpGet("{idBitacora:int}/{usuarioId:int}/{colaboradorId:int}/{cedula:long}")]
    public async Task<ActionResult<Bitacora>> GetById(int idBitacora, int usuarioId, int colaboradorId, long cedula)
    {
        var item = await _context.Bitacoras
            .AsNoTracking()
            .FirstOrDefaultAsync(x =>
                x.IdBitacora == idBitacora &&
                x.UsuarioIdusuario == usuarioId &&
                x.UsuarioColaboradorIdColaborador1 == colaboradorId &&
                x.UsuarioColaboradorPersonaCedula1 == cedula);

        if (item is null)
            return NotFound(new { mensaje = "Bitácora no encontrada" });

        return Ok(item);
    }

    [HttpPost]
    public async Task<ActionResult<Bitacora>> Create([FromBody] Bitacora model)
    {
        if (model is null)
            return BadRequest(new { mensaje = "Body inválido" });

        var exists = await _context.Bitacoras.AnyAsync(x =>
            x.IdBitacora == model.IdBitacora &&
            x.UsuarioIdusuario == model.UsuarioIdusuario &&
            x.UsuarioColaboradorIdColaborador1 == model.UsuarioColaboradorIdColaborador1 &&
            x.UsuarioColaboradorPersonaCedula1 == model.UsuarioColaboradorPersonaCedula1);

        if (exists)
            return Conflict(new { mensaje = "Ya existe una Bitácora con esa llave" });

        var usuario = await _context.Usuarios
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.Idusuario == model.UsuarioIdusuario);

        if (usuario is null)
            return BadRequest(new { mensaje = "Usuario_idusuario no existe (FK inválida)" });

        if (usuario.ColaboradorIdColaborador1 != model.UsuarioColaboradorIdColaborador1 ||
            usuario.ColaboradorPersonaCedula1 != model.UsuarioColaboradorPersonaCedula1)
        {
            return BadRequest(new { mensaje = "Los datos del colaborador no coinciden con el usuario indicado" });
        }

        _context.Bitacoras.Add(model);

        try
        {
            await _context.SaveChangesAsync();
            return CreatedAtAction(
                nameof(GetById),
                new
                {
                    idBitacora = model.IdBitacora,
                    usuarioId = model.UsuarioIdusuario,
                    colaboradorId = model.UsuarioColaboradorIdColaborador1,
                    cedula = model.UsuarioColaboradorPersonaCedula1
                },
                model
            );
        }
        catch (DbUpdateException)
        {
            return BadRequest(new { mensaje = "No se pudo crear la Bitácora" });
        }
    }

    [HttpPut("{idBitacora:int}/{usuarioId:int}/{colaboradorId:int}/{cedula:long}")]
    public async Task<IActionResult> Update(int idBitacora, int usuarioId, int colaboradorId, long cedula, [FromBody] Bitacora model)
    {
        if (model is null)
            return BadRequest(new { mensaje = "Body inválido" });

        if (idBitacora != model.IdBitacora ||
            usuarioId != model.UsuarioIdusuario ||
            colaboradorId != model.UsuarioColaboradorIdColaborador1 ||
            cedula != model.UsuarioColaboradorPersonaCedula1)
        {
            return BadRequest(new { mensaje = "La llave de la ruta no coincide con la del body" });
        }

        var entity = await _context.Bitacoras.FirstOrDefaultAsync(x =>
            x.IdBitacora == idBitacora &&
            x.UsuarioIdusuario == usuarioId &&
            x.UsuarioColaboradorIdColaborador1 == colaboradorId &&
            x.UsuarioColaboradorPersonaCedula1 == cedula);

        if (entity is null)
            return NotFound(new { mensaje = "Bitácora no encontrada" });

        entity.Accion = model.Accion;
        entity.Descripcion = model.Descripcion;
        entity.Fecha = model.Fecha;

        try
        {
            await _context.SaveChangesAsync();
            return NoContent();
        }
        catch (DbUpdateException)
        {
            return BadRequest(new { mensaje = "No se pudo actualizar la Bitácora" });
        }
    }

    [HttpDelete("{idBitacora:int}/{usuarioId:int}/{colaboradorId:int}/{cedula:long}")]
    public async Task<IActionResult> Delete(int idBitacora, int usuarioId, int colaboradorId, long cedula)
    {
        var item = await _context.Bitacoras.FirstOrDefaultAsync(x =>
            x.IdBitacora == idBitacora &&
            x.UsuarioIdusuario == usuarioId &&
            x.UsuarioColaboradorIdColaborador1 == colaboradorId &&
            x.UsuarioColaboradorPersonaCedula1 == cedula);

        if (item is null)
            return NotFound(new { mensaje = "Bitácora no encontrada" });

        _context.Bitacoras.Remove(item);

        try
        {
            await _context.SaveChangesAsync();
            return NoContent();
        }
        catch (DbUpdateException)
        {
            return BadRequest(new { mensaje = "No se pudo eliminar la Bitácora" });
        }
    }
}