using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RRHHGM.Data;
using RRHHGM.Data.Entities;

namespace RRHHGM.Controllers;

[ApiController]
[Route("api/[controller]")]
public class UsuarioController : ControllerBase
{
    private readonly RRHHContext _context;

    public UsuarioController(RRHHContext context)
    {
        _context = context;
    }

    [HttpGet]
    public async Task<ActionResult<IEnumerable<Usuario>>> GetAll()
    {
        var data = await _context.Usuarios
            .AsNoTracking()
            .ToListAsync();

        return Ok(data);
    }

    [HttpGet("{idusuario:int}/{idColaborador:int}/{cedula:long}")]
    public async Task<ActionResult<Usuario>> GetById(int idusuario, int idColaborador, long cedula)
    {
        var item = await _context.Usuarios
            .AsNoTracking()
            .FirstOrDefaultAsync(x =>
                x.Idusuario == idusuario &&
                x.ColaboradorIdColaborador1 == idColaborador &&
                x.ColaboradorPersonaCedula1 == cedula);

        if (item is null)
            return NotFound(new { mensaje = "Usuario no encontrado" });

        return Ok(item);
    }

    [HttpPost]
    public async Task<ActionResult<Usuario>> Create([FromBody] Usuario model)
    {
        if (model is null)
            return BadRequest(new { mensaje = "Body inválido" });

        var existsPk = await _context.Usuarios.AnyAsync(x =>
            x.Idusuario == model.Idusuario &&
            x.ColaboradorIdColaborador1 == model.ColaboradorIdColaborador1 &&
            x.ColaboradorPersonaCedula1 == model.ColaboradorPersonaCedula1);

        if (existsPk)
            return Conflict(new { mensaje = "Ya existe un Usuario con esa llave primaria" });

        var existsId = await _context.Usuarios.AnyAsync(x => x.Idusuario == model.Idusuario);
        if (existsId)
            return Conflict(new { mensaje = "Ya existe un Usuario con ese idusuario" });

        var existsNombre = await _context.Usuarios.AnyAsync(x => x.NombreUsuario == model.NombreUsuario);
        if (existsNombre)
            return Conflict(new { mensaje = "Ya existe un Usuario con ese nombre de usuario" });

        var rolExists = await _context.Rols.AnyAsync(r => r.Idrolcolaborador == model.RolIdrolcolaborador);
        if (!rolExists)
            return BadRequest(new { mensaje = "Rol_idrolcolaborador no existe (FK inválida)" });

        var colaboradorExists = await _context.Colaboradors.AnyAsync(c =>
            c.IdColaborador == model.ColaboradorIdColaborador1 &&
            c.PersonaCedula1 == model.ColaboradorPersonaCedula1);

        if (!colaboradorExists)
            return BadRequest(new { mensaje = "Colaborador no existe (FK inválida)" });

        _context.Usuarios.Add(model);
        await _context.SaveChangesAsync();

        return CreatedAtAction(
            nameof(GetById),
            new { idusuario = model.Idusuario, idColaborador = model.ColaboradorIdColaborador1, cedula = model.ColaboradorPersonaCedula1 },
            model
        );
    }

    [HttpPut("{idusuario:int}/{idColaborador:int}/{cedula:long}")]
    public async Task<IActionResult> Update(int idusuario, int idColaborador, long cedula, [FromBody] Usuario model)
    {
        if (model is null)
            return BadRequest(new { mensaje = "Body inválido" });

        if (idusuario != model.Idusuario || idColaborador != model.ColaboradorIdColaborador1 || cedula != model.ColaboradorPersonaCedula1)
            return BadRequest(new { mensaje = "La llave de la ruta no coincide con la del body" });

        var item = await _context.Usuarios.FirstOrDefaultAsync(x =>
            x.Idusuario == idusuario &&
            x.ColaboradorIdColaborador1 == idColaborador &&
            x.ColaboradorPersonaCedula1 == cedula);

        if (item is null)
            return NotFound(new { mensaje = "Usuario no encontrado" });

        var nombreOcupado = await _context.Usuarios.AnyAsync(x =>
            x.NombreUsuario == model.NombreUsuario &&
            !(x.Idusuario == idusuario && x.ColaboradorIdColaborador1 == idColaborador && x.ColaboradorPersonaCedula1 == cedula));

        if (nombreOcupado)
            return Conflict(new { mensaje = "Nombre de usuario ya está en uso" });

        var rolExists = await _context.Rols.AnyAsync(r => r.Idrolcolaborador == model.RolIdrolcolaborador);
        if (!rolExists)
            return BadRequest(new { mensaje = "Rol_idrolcolaborador no existe (FK inválida)" });

        item.NombreUsuario = model.NombreUsuario;
        item.Contrasena = model.Contrasena;
        item.RolIdrolcolaborador = model.RolIdrolcolaborador;

        try
        {
            await _context.SaveChangesAsync();
            return NoContent();
        }
        catch (DbUpdateException)
        {
            return BadRequest(new { mensaje = "No se pudo actualizar el Usuario" });
        }
    }

    [HttpDelete("{idusuario:int}/{idColaborador:int}/{cedula:long}")]
    public async Task<IActionResult> Delete(int idusuario, int idColaborador, long cedula)
    {
        var item = await _context.Usuarios.FirstOrDefaultAsync(x =>
            x.Idusuario == idusuario &&
            x.ColaboradorIdColaborador1 == idColaborador &&
            x.ColaboradorPersonaCedula1 == cedula);

        if (item is null)
            return NotFound(new { mensaje = "Usuario no encontrado" });

        _context.Usuarios.Remove(item);

        try
        {
            await _context.SaveChangesAsync();
            return NoContent();
        }
        catch (DbUpdateException)
        {
            return BadRequest(new { mensaje = "No se pudo eliminar. Puede estar relacionado con bitácora." });
        }
    }
}