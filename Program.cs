using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using RRHHGM.Components;
using RRHHGM.Components.Asistencia;
using RRHHGM.Components.Auth;
using RRHHGM.Components.HorasExtras;
using RRHHGM.Components.Vacaciones;
using RRHHGM.Data;


var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddScoped<AsistenciaService>();
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

builder.Services.AddDbContext<RRHHContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("RRHH")),
    ServiceLifetime.Transient);

builder.Services.AddAuthorizationCore();
builder.Services.AddCascadingAuthenticationState();
builder.Services.AddScoped<AuthenticationStateProvider, CustomAuthStateProvider>();
builder.Services.AddScoped<AuthService>();
//Asistencia
builder.Services.AddScoped<RRHHGM.Components.Asistencia.AsistenciaService>();
//Nomina
builder.Services.AddScoped<RRHHGM.Components.Nomina.NominaService>();
//Permisos
builder.Services.AddScoped<RRHHGM.Components.Permisos.PermisoService>();
//Vacaciones
builder.Services.AddScoped<RRHHGM.Components.Vacaciones.VacacionesService>();
//Incapacidades
builder.Services.AddScoped<RRHHGM.Components.Incapacidades.IncapacidadesService>();
//Horas Extras
builder.Services.AddScoped<HorasExtrasService>();
//
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}
else
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}

app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseHttpsRedirection();
app.UseAntiforgery();

app.MapControllers();

app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();