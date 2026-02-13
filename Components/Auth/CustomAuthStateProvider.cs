using System.Security.Claims;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Server.ProtectedBrowserStorage;

namespace RRHHGM.Components.Auth;

public sealed class CustomAuthStateProvider : AuthenticationStateProvider
{
    private const string SessionKey = "RRHHGM.Auth.User";
    private readonly ProtectedSessionStorage _sessionStorage;

    public CustomAuthStateProvider(ProtectedSessionStorage sessionStorage)
    {
        _sessionStorage = sessionStorage;
    }

    public override async Task<AuthenticationState> GetAuthenticationStateAsync()
    {
        try
        {
            var result = await _sessionStorage.GetAsync<UserSession>(SessionKey);
            if (!result.Success || result.Value is null)
                return new AuthenticationState(new ClaimsPrincipal(new ClaimsIdentity()));

            var user = result.Value;

            var claims = new List<Claim>
            {
                new(ClaimTypes.NameIdentifier, user.IdUsuario.ToString()),
                new(ClaimTypes.Name, user.NombreUsuario),
                new(ClaimTypes.Role, user.Rol),
                new("RolId", user.RolId.ToString())
            };

            var identity = new ClaimsIdentity(claims, authenticationType: "SessionAuth");
            return new AuthenticationState(new ClaimsPrincipal(identity));
        }
        catch
        {
            return new AuthenticationState(new ClaimsPrincipal(new ClaimsIdentity()));
        }
    }

    public async Task SignInAsync(UserSession user)
    {
        await _sessionStorage.SetAsync(SessionKey, user);
        NotifyAuthenticationStateChanged(GetAuthenticationStateAsync());
    }

    public async Task SignOutAsync()
    {
        await _sessionStorage.DeleteAsync(SessionKey);
        NotifyAuthenticationStateChanged(GetAuthenticationStateAsync());
    }
}