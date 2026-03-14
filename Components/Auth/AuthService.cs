using System;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.EntityFrameworkCore;
using RRHHGM.Data;

namespace RRHHGM.Components.Auth;

public sealed class AuthService
{
    private readonly IDbContextFactory<RRHHContext> _dbFactory;
    private readonly CustomAuthStateProvider _authStateProvider;

    public AuthService(IDbContextFactory<RRHHContext> dbFactory, AuthenticationStateProvider authStateProvider)
    {
        _dbFactory = dbFactory;
        _authStateProvider = (CustomAuthStateProvider)authStateProvider;
    }

    public async Task<(bool Ok, string? Error, string? Rol)> LoginAsync(string username, string password)
    {
        if (string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(password))
            return (false, "Debe ingresar usuario y contraseña.", null);

        await using var db = await _dbFactory.CreateDbContextAsync();

        var user = await db.Usuarios
            .Include(u => u.RolIdrolcolaboradorNavigation)
            .Include(u => u.Colaborador)
            .FirstOrDefaultAsync(u => u.NombreUsuario == username);

        if (user is null)
            return (false, "Usuario no encontrado.", null);

        // Password 
        if (user.Contrasena != password)
            return (false, "Contraseña incorrecta.", null);

        var rolNombre = user.RolIdrolcolaboradorNavigation?.NombreRol ?? "Colaborador";

        //  roles Admin y Colaborador.
        if (rolNombre.Equals("Supervisor", StringComparison.OrdinalIgnoreCase))
            rolNombre = "Colaborador";

        // Restricción por fecha de ingreso y estado.
        var colab = user.Colaborador;
        if (colab is null)
        {
            
            if (!rolNombre.Equals("Admin", StringComparison.OrdinalIgnoreCase))
                return (false, "El usuario no tiene un colaborador asociado.", null);
        }
        else
        {
            var hoy = GetHoyCostaRica();
            var fechaIngreso = colab.FechaIngreso;

            // Si por alguna razón quedó la fecha en default, se fuerza corrección por administración.
            if (fechaIngreso == default)
                return (false, "Fecha de ingreso inválida. Corrija la fecha de ingreso del colaborador.", null);

            // No debe poder iniciar sesión antes del día de ingreso.
            if (fechaIngreso > hoy)
                return (false, $"Este usuario se habilita el {fechaIngreso:dd/MM/yyyy}.", null);

            // Estado:
            // - Si está ACTIVO, permite entrar.
            // - Si está INACTIVO:
            //      * SOLO se activa automáticamente si HOY es EXACTAMENTE el día de ingreso.
            //      * Si la fecha de ingreso ya pasó y sigue inactivo  NO se reactiva.
            var estado = colab.Estado;
            var activo = estado is { Length: > 0 } && estado[0] == (byte)'A';

            if (!activo)
            {
                if (fechaIngreso == hoy)
                {
                    colab.Estado = new[] { (byte)'A' };
                    await db.SaveChangesAsync();
                }
                else
                {
                    return (false, "Usuario inactivo. Contacte a administración.", null);
                }
            }
        }

        await _authStateProvider.SignInAsync(new UserSession
        {
            IdUsuario = user.Idusuario,
            NombreUsuario = user.NombreUsuario,
            Rol = rolNombre,
            RolId = user.RolIdrolcolaborador
        });

        return (true, null, rolNombre);
    }

    public Task LogoutAsync() => _authStateProvider.SignOutAsync();

    private static DateOnly GetHoyCostaRica()
    {
        
        try
        {
            var tz = TimeZoneInfo.FindSystemTimeZoneById("Central America Standard Time");
            var nowCr = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, tz);
            return DateOnly.FromDateTime(nowCr);
        }
        catch
        {
            // Fallback: usa hora local del servidor.
            return DateOnly.FromDateTime(DateTime.Now);
        }
    }
}
