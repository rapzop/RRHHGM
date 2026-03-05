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

        // Password normal (simple) para proyecto académico
        if (user.Contrasena != password)
            return (false, "Contraseña incorrecta.", null);

        // Restricción por fecha de ingreso y activación automática
        if (user.Colaborador is null)
            return (false, "El usuario no tiene un colaborador asociado.", null);

        var hoy = DateOnly.FromDateTime(DateTime.Today);
        var fechaIngreso = user.Colaborador.FechaIngreso;

        if (fechaIngreso > hoy)
            return (false, $"Este usuario se habilita el {fechaIngreso:dd/MM/yyyy}.", null);

        var estado = user.Colaborador.Estado;
        var activo = estado is { Length: > 0 } && estado[0] == (byte)'A';

        // Si ya llegó el día de ingreso y aún está inactivo, se activa automáticamente.
        if (!activo)
        {
            user.Colaborador.Estado = new byte[] { (byte)'A' };
            await db.SaveChangesAsync();
        }

        var rolNombre = user.RolIdrolcolaboradorNavigation?.NombreRol ?? "Colaborador";

        // SOLO 2 roles: Admin y Colaborador
        if (rolNombre.Equals("Supervisor", StringComparison.OrdinalIgnoreCase))
            rolNombre = "Colaborador";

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
}