namespace RRHHGM.Components.Auth;

public sealed class UserSession
{
    public int IdUsuario { get; set; }
    public string NombreUsuario { get; set; } = string.Empty;
    public string Rol { get; set; } = "Colaborador";
    public int RolId { get; set; }
}