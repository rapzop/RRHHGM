using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RRHHGM.Data;

namespace RRHHGM.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AuthController : ControllerBase
{
    private readonly RRHHContext _context;

    public AuthController(RRHHContext context)
    {
        _context = context;
    }

    [HttpPost("login")]
    public async Task<IActionResult> Login([FromBody] JsonElement body)
    {
        if (!body.TryGetProperty("nombreUsuario", out var nombreUsuarioProp) ||
            !body.TryGetProperty("contrasena", out var contrasenaProp))
        {
            return BadRequest(new
            {
                mensaje = "Faltan campos. Se requiere: nombreUsuario y contrasena"
            });
        }

        var nombreUsuario = (nombreUsuarioProp.GetString() ?? string.Empty).Trim();
        var contrasena = contrasenaProp.GetString() ?? string.Empty;

        if (string.IsNullOrWhiteSpace(nombreUsuario) || string.IsNullOrWhiteSpace(contrasena))
        {
            return BadRequest(new { mensaje = "nombreUsuario y contrasena no pueden ir vacíos" });
        }

        var usuario = await _context.Usuarios
            .Include(u => u.RolIdrolcolaboradorNavigation)
            .FirstOrDefaultAsync(u => u.NombreUsuario == nombreUsuario);

        if (usuario is null)
        {
            return Unauthorized(new { mensaje = "Usuario o contraseña incorrectos" });
        }

        // Para el proyecto académico, se valida directo contra el valor guardado.
        // Si luego quieres hash, lo cambiamos.
        if (usuario.Contrasena != contrasena)
        {
            return Unauthorized(new { mensaje = "Usuario o contraseña incorrectos" });
        }

        return Ok(new
        {
            idusuario = usuario.Idusuario,
            nombreUsuario = usuario.NombreUsuario,
            rolId = usuario.RolIdrolcolaborador,
            rolNombre = usuario.RolIdrolcolaboradorNavigation?.NombreRol,
            colaboradorId = usuario.ColaboradorIdColaborador1,
            personaCedula = usuario.ColaboradorPersonaCedula1
        });
    }
}