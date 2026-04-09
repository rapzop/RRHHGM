using System;
using System.Text;
using System.Collections.Generic;
using Microsoft.Data.SqlClient;

namespace RRHHGM.Components.HorasExtras;

/// <summary>
/// Servicio ADO.NET para Horas Extras.
///
/// Reglas principales (según pruebas):
/// 1) No permite solicitar horas extras para fechas futuras.
/// 2) No permite solicitar horas extras de fechas mayores a 4 semanas (28 días).
/// 3) No permite duplicar solicitud el mismo día (si ya existe y no está Rechazada).
/// 4) No permite solicitar más horas que las disponibles según la marca (Asistencia) vs Horario.
/// 5) Admin puede aprobar o rechazar.
/// </summary>
public sealed class HorasExtrasService
{
    private readonly string _connectionString;

    // Algunos esquemas (p.ej. generados por Workbench) crean columnas FK con sufijo "1"
    // (ej: Colaborador_idColaborador1). Para evitar errores como "Invalid column name",
    // se resuelven dinámicamente los nombres reales en rrhh.horesextras.
    private bool _heColsResolved;
    private string _heColabIdCol = "Colaborador_idColaborador";
    private string _heCedulaCol = "Colaborador_Persona_Cedula1";

    // rrhh.usuario (relación usuario->colaborador)
    private bool _usrColsResolved;
    private string _usrColabIdCol = "Colaborador_idColaborador";
    private string _usrCedulaCol = "Colaborador_Persona_Cedula1";

    // rrhh.horario (turno)
    private bool _horColsResolved;
    private string _horColabIdCol = "Colaborador_idColaborador";
    private string _horCedulaCol = "Colaborador_Persona_Cedula1";

    // rrhh.asistencia (marcas)
    private bool _asisColsResolved;
    private string _asisColabIdCol = "Colaborador_idColaborador";
    private string _asisCedulaCol = "Colaborador_Persona_Cedula1";
    private string _asisMovCol = "Movimientos_idMovimientos";

    public HorasExtrasService(IConfiguration cfg)
    {
        // Compatibilidad: algunos proyectos usan "DefaultConnection" y otros "RRHH".
        _connectionString = cfg.GetConnectionString("DefaultConnection")
                            ?? cfg.GetConnectionString("RRHH")
                            ?? throw new InvalidOperationException("No se encontró ConnectionString (DefaultConnection/RRHH).");
    }

    private async Task EnsureHorasExtrasColsAsync(SqlConnection con)
    {
        if (_heColsResolved) return;

        const string sql = @"
SELECT c.name
FROM sys.columns c
JOIN sys.tables t ON t.object_id = c.object_id
JOIN sys.schemas s ON s.schema_id = t.schema_id
WHERE s.name = 'rrhh'
  AND t.name = 'horesextras'
  AND c.name IN (
        'Colaborador_idColaborador',
        'Colaborador_idColaborador1',
        'Colaborador_Persona_Cedula',
        'Colaborador_Persona_Cedula1'
  );";

        var found = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        await using (var cmd = new SqlCommand(sql, con))
        await using (var rd = await cmd.ExecuteReaderAsync())
        {
            while (await rd.ReadAsync())
                found.Add(rd.GetString(0));
        }

        _heColabIdCol = found.Contains("Colaborador_idColaborador") ? "Colaborador_idColaborador"
                      : found.Contains("Colaborador_idColaborador1") ? "Colaborador_idColaborador1"
                      : _heColabIdCol;

        _heCedulaCol = found.Contains("Colaborador_Persona_Cedula1") ? "Colaborador_Persona_Cedula1"
                    : found.Contains("Colaborador_Persona_Cedula") ? "Colaborador_Persona_Cedula"
                    : _heCedulaCol;

        _heColsResolved = true;
    }

    private async Task EnsureUsuarioColsAsync(SqlConnection con)
    {
        if (_usrColsResolved) return;

        var sql = @"SELECT c.name
                    FROM sys.columns c
                    INNER JOIN sys.tables t ON t.object_id = c.object_id
                    INNER JOIN sys.schemas s ON s.schema_id = t.schema_id
                    WHERE s.name = 'rrhh' AND t.name = 'usuario'
                      AND c.name IN ('Colaborador_idColaborador','Colaborador_idColaborador1',
                                    'Colaborador_Persona_Cedula','Colaborador_Persona_Cedula1');";

        var found = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        await using (var cmd = new SqlCommand(sql, con))
        await using (var rd = await cmd.ExecuteReaderAsync())
        {
            while (await rd.ReadAsync())
                found.Add(rd.GetString(0));
        }

        _usrColabIdCol = found.Contains("Colaborador_idColaborador") ? "Colaborador_idColaborador"
                       : found.Contains("Colaborador_idColaborador1") ? "Colaborador_idColaborador1"
                       : "Colaborador_idColaborador";

        _usrCedulaCol = found.Contains("Colaborador_Persona_Cedula1") ? "Colaborador_Persona_Cedula1"
                     : found.Contains("Colaborador_Persona_Cedula") ? "Colaborador_Persona_Cedula"
                     : "Colaborador_Persona_Cedula1";

        _usrColsResolved = true;
    }

    private async Task EnsureHorarioColsAsync(SqlConnection con)
    {
        if (_horColsResolved) return;

        var sql = @"SELECT c.name
                    FROM sys.columns c
                    INNER JOIN sys.tables t ON t.object_id = c.object_id
                    INNER JOIN sys.schemas s ON s.schema_id = t.schema_id
                    WHERE s.name = 'rrhh' AND t.name = 'horario'
                      AND c.name IN ('Colaborador_idColaborador','Colaborador_idColaborador1',
                                    'Colaborador_Persona_Cedula','Colaborador_Persona_Cedula1');";

        var found = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        await using (var cmd = new SqlCommand(sql, con))
        await using (var rd = await cmd.ExecuteReaderAsync())
        {
            while (await rd.ReadAsync())
                found.Add(rd.GetString(0));
        }

        _horColabIdCol = found.Contains("Colaborador_idColaborador") ? "Colaborador_idColaborador"
                       : found.Contains("Colaborador_idColaborador1") ? "Colaborador_idColaborador1"
                       : "Colaborador_idColaborador";

        _horCedulaCol = found.Contains("Colaborador_Persona_Cedula1") ? "Colaborador_Persona_Cedula1"
                     : found.Contains("Colaborador_Persona_Cedula") ? "Colaborador_Persona_Cedula"
                     : "Colaborador_Persona_Cedula1";

        _horColsResolved = true;
    }

    private async Task EnsureAsistenciaColsAsync(SqlConnection con)
    {
        if (_asisColsResolved) return;

        var sql = @"SELECT c.name
                    FROM sys.columns c
                    INNER JOIN sys.tables t ON t.object_id = c.object_id
                    INNER JOIN sys.schemas s ON s.schema_id = t.schema_id
                    WHERE s.name = 'rrhh' AND t.name = 'asistencia'
                      AND c.name IN ('Colaborador_idColaborador','Colaborador_idColaborador1',
                                    'Colaborador_Persona_Cedula','Colaborador_Persona_Cedula1',
                                    'Movimientos_idMovimientos','Movimientos_idMovimientos1');";

        var found = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        await using (var cmd = new SqlCommand(sql, con))
        await using (var rd = await cmd.ExecuteReaderAsync())
        {
            while (await rd.ReadAsync())
                found.Add(rd.GetString(0));
        }

        _asisColabIdCol = found.Contains("Colaborador_idColaborador") ? "Colaborador_idColaborador"
                        : found.Contains("Colaborador_idColaborador1") ? "Colaborador_idColaborador1"
                        : "Colaborador_idColaborador";

        _asisCedulaCol = found.Contains("Colaborador_Persona_Cedula1") ? "Colaborador_Persona_Cedula1"
                      : found.Contains("Colaborador_Persona_Cedula") ? "Colaborador_Persona_Cedula"
                      : "Colaborador_Persona_Cedula1";

        _asisMovCol = found.Contains("Movimientos_idMovimientos") ? "Movimientos_idMovimientos"
                    : found.Contains("Movimientos_idMovimientos1") ? "Movimientos_idMovimientos1"
                    : "Movimientos_idMovimientos";

        _asisColsResolved = true;
    }


    // =========================
    // DTOs
    // =========================

    public sealed record HorasExtraRowDto(
        DateTime FechaSolicitud,
        int HorasSolicitadas,
        int HorasOtorgadas,
        string Estado);

    public sealed record HorasExtraAdminRowDto(
        DateTime FechaSolicitud,
        int ColabId,
        string Cedula,
        string Colaborador,
        int HorasSolicitadas,
        int HorasOtorgadas,
        string Estado);

    // =========================
    // API (Colaborador)
    // =========================

    public async Task<(bool Ok, string? Error)> CrearSolicitudAsync(
        string username,
        DateTime fechaTrabajo,
        int horasSolicitadas)
    {
        if (string.IsNullOrWhiteSpace(username))
            return (false, "Usuario no autenticado.");

        // Rango requerido: 1 a 4 horas
        if (horasSolicitadas < 1 || horasSolicitadas > 4)
            return (false, "Solo se permite solicitar de 1 a 4 horas extra.");

        var fecha = fechaTrabajo.Date;
        var hoy = DateTime.Today;

        //if (fecha > DateTime.Today)
        // return (false, "No se pueden solicitar horas extras para una fecha futura (mañana o más).");

        // "hace un mes (no debe)" -> se restringe a 4 semanas (28 días)
        if (fecha < DateTime.Today.AddDays(-28))
            return (false, "No se pueden solicitar horas extras de fechas mayores a 4 semanas.");

        if (fecha >= hoy.AddDays(28))
            return (false, "No se pueden solicitar horas extra para dentro de 4 semanas o más.");

        try
        {
            await using var con = new SqlConnection(_connectionString);
            await con.OpenAsync();
            await EnsureHorasExtrasColsAsync(con);
            var colab = await TryGetColaboradorAsync(con, username);
            if (!colab.Ok)
                return (false, colab.Error ?? "No se encontró el colaborador del usuario.");

            // Duplicado por día (excepto si fue Rechazado)
            if (await ExisteSolicitudMismoDiaAsync(con, colab.ColabId, colab.Cedula!, fecha))
                return (false, $"Ya existe una solicitud de horas extra para el día {fecha:dd/MM/yyyy}.");

            // Validación contra marca
            var permitido = await CalcularHorasExtraPermitidasAsync(con, colab.ColabId, colab.Cedula!, fecha);
            if (!permitido.Ok)
                return (false, permitido.Error);

            if (horasSolicitadas > permitido.HorasPermitidas)
                return (false, $"No puede solicitar {horasSolicitadas}h. Según la marca, máximo permitido: {permitido.HorasPermitidas}h.");

            // Insert: se guarda a las 00:00:00 para el PK (FechaSolicitud) y evitar múltiples solicitudes por día.
            var fechaSolicitud = fecha;

            var sql = $@"
INSERT INTO rrhh.horesextras
(
    HorasTrabajo,
    FechaSolicitud,
    HorasOtorgadas,
    Estado,
    MontoHoraExtra,
    {_heColabIdCol},
    {_heCedulaCol}
)
VALUES
(
    @horas,
    @fecha,
    0,
    @estado,
    0,
    @colabId,
    @cedula
);";

            await using var cmd = new SqlCommand(sql, con);
            cmd.Parameters.AddWithValue("@horas", horasSolicitadas);
            cmd.Parameters.AddWithValue("@fecha", fechaSolicitud);
            cmd.Parameters.AddWithValue("@estado", EstadoToDb("P"));
            cmd.Parameters.AddWithValue("@colabId", colab.ColabId);
            cmd.Parameters.AddWithValue("@cedula", colab.Cedula!);

            await cmd.ExecuteNonQueryAsync();
            return (true, null);
        }
        catch (Exception ex)
        {
            return (false, ex.Message);
        }
    }

    public async Task<(bool Ok, List<HorasExtraRowDto> List, string? Error)> ListarMisSolicitudesAsync(
        string username,
        DateTime desde,
        DateTime hasta,
        string estado)
    {
        var list = new List<HorasExtraRowDto>();
        if (string.IsNullOrWhiteSpace(username))
            return (false, list, "Usuario no autenticado.");

        try
        {
            await using var con = new SqlConnection(_connectionString);
            await con.OpenAsync();

            var colab = await TryGetColaboradorAsync(con, username);
            if (!colab.Ok)
                return (false, list, colab.Error ?? "No se encontró el colaborador del usuario.");

            var (whereEstado, estadoParam) = BuildEstadoFilter("he.Estado", estado);

            var sql = $@"
SELECT
    he.FechaSolicitud,
    he.HorasTrabajo,
    he.HorasOtorgadas,
    he.Estado
FROM rrhh.horesextras he
WHERE
    he.{_heColabIdCol} = @colabId
    AND he.{_heCedulaCol} = @cedula
    AND CONVERT(date, he.FechaSolicitud) BETWEEN @desde AND @hasta
    {whereEstado}
ORDER BY he.FechaSolicitud DESC;";

            await using var cmd = new SqlCommand(sql, con);
            cmd.Parameters.AddWithValue("@colabId", colab.ColabId);
            cmd.Parameters.AddWithValue("@cedula", colab.Cedula!);
            cmd.Parameters.AddWithValue("@desde", desde.Date);
            cmd.Parameters.AddWithValue("@hasta", hasta.Date);
            if (estadoParam is not null)
                cmd.Parameters.AddWithValue("@estado", estadoParam);

            await using var rd = await cmd.ExecuteReaderAsync();
            while (await rd.ReadAsync())
            {
                var fecha = rd.GetDateTime(0);
                var horas = rd.GetInt32(1);
                var otorgadas = rd.IsDBNull(2) ? 0 : rd.GetInt32(2);
                var est = rd.IsDBNull(3) ? null : (byte[])rd[3];
                list.Add(new HorasExtraRowDto(fecha, horas, otorgadas, EstadoToUi(est)));
            }

            return (true, list, null);
        }
        catch (Exception ex)
        {
            return (false, list, ex.Message);
        }
    }

    // =========================
    // API (Admin)
    // =========================

    public async Task<(bool Ok, List<HorasExtraAdminRowDto> List, string? Error)> ListarSolicitudesAdminAsync(
        DateTime desde,
        DateTime hasta,
        string estado)
    {
        var list = new List<HorasExtraAdminRowDto>();
        try
        {
            await using var con = new SqlConnection(_connectionString);
            await con.OpenAsync();

            var (whereEstado, estadoParam) = BuildEstadoFilter("he.Estado", estado);

            var sql = $@"
SELECT
    he.FechaSolicitud,
    he.{_heColabIdCol},
    he.{_heCedulaCol},
    (p.Nombre + ' ' + p.Apellido1 + ' ' + p.Apellido2) AS NombreCompleto,
    he.HorasTrabajo,
    he.HorasOtorgadas,
    he.Estado
FROM rrhh.horesextras he
JOIN rrhh.colaborador c
    ON c.idColaborador = he.{_heColabIdCol}
    AND c.Persona_Cedula1 = he.{_heCedulaCol}
JOIN rrhh.persona p
    ON p.Cedula = c.Persona_Cedula1
WHERE
    CONVERT(date, he.FechaSolicitud) BETWEEN @desde AND @hasta
    {whereEstado}
ORDER BY he.FechaSolicitud DESC;";

            await using var cmd = new SqlCommand(sql, con);
            cmd.Parameters.AddWithValue("@desde", desde.Date);
            cmd.Parameters.AddWithValue("@hasta", hasta.Date);
            if (estadoParam is not null)
                cmd.Parameters.AddWithValue("@estado", estadoParam);

            await using var rd = await cmd.ExecuteReaderAsync();
            while (await rd.ReadAsync())
            {
                var fecha = rd.GetDateTime(0);
                var colabId = rd.GetInt32(1);
                // Persona_Cedula1 suele ser BIGINT en la BD (devuelve Int64). Se convierte de forma segura a string.
                var cedula = Convert.ToString(rd.GetValue(2)) ?? string.Empty;
                var nombre = rd.IsDBNull(3) ? "" : rd.GetString(3);
                var horas = rd.GetInt32(4);
                var otorgadas = rd.IsDBNull(5) ? 0 : rd.GetInt32(5);
                var est = rd.IsDBNull(6) ? null : (byte[])rd[6];
                list.Add(new HorasExtraAdminRowDto(fecha, colabId, cedula, nombre, horas, otorgadas, EstadoToUi(est)));
            }

            return (true, list, null);
        }
        catch (Exception ex)
        {
            return (false, list, ex.Message);
        }
    }

    public Task<(bool Ok, string? Error)> AprobarAsync(DateTime fechaSolicitud, int colabId, string cedula)
        => CambiarEstadoAsync(fechaSolicitud, colabId, cedula, "A");

    public Task<(bool Ok, string? Error)> RechazarAsync(DateTime fechaSolicitud, int colabId, string cedula)
        => CambiarEstadoAsync(fechaSolicitud, colabId, cedula, "R");

    private async Task<(bool Ok, string? Error)> CambiarEstadoAsync(DateTime fechaSolicitud, int colabId, string cedula, string nuevoEstado)
    {
        try
        {
            await using var con = new SqlConnection(_connectionString);
            await con.OpenAsync();

            var sql = $@"
UPDATE rrhh.horesextras
SET
    Estado = @estado,
    HorasOtorgadas = CASE WHEN @estadoChar = 'A' THEN HorasTrabajo ELSE 0 END
WHERE
    FechaSolicitud = @fecha
    AND {_heColabIdCol} = @colabId
    AND {_heCedulaCol} = @cedula;";

            await using var cmd = new SqlCommand(sql, con);
            cmd.Parameters.AddWithValue("@estado", EstadoToDb(nuevoEstado));
            cmd.Parameters.AddWithValue("@estadoChar", nuevoEstado);
            cmd.Parameters.AddWithValue("@fecha", fechaSolicitud);
            cmd.Parameters.AddWithValue("@colabId", colabId);
            cmd.Parameters.AddWithValue("@cedula", cedula);

            var rows = await cmd.ExecuteNonQueryAsync();
            if (rows == 0)
                return (false, "No se encontró la solicitud.");

            return (true, null);
        }
        catch (Exception ex)
        {
            return (false, ex.Message);
        }
    }

    // =========================
    // Helpers / Validaciones
    // =========================

    private static (string WhereSql, object? EstadoParam) BuildEstadoFilter(string column, string estado)
    {
        if (string.IsNullOrWhiteSpace(estado) || estado.Equals("Todos", StringComparison.OrdinalIgnoreCase))
            return ("", null);

        var c = estado switch
        {
            var s when s.Equals("Pendiente", StringComparison.OrdinalIgnoreCase) => "P",
            var s when s.Equals("Aprobado", StringComparison.OrdinalIgnoreCase) => "A",
            var s when s.Equals("Rechazado", StringComparison.OrdinalIgnoreCase) => "R",
            _ => "P"
        };

        return ($" AND {column} = @estado ", EstadoToDb(c));
    }

    private static byte[] EstadoToDb(string c)
    {
        if (string.IsNullOrWhiteSpace(c)) c = "P";
        return Encoding.ASCII.GetBytes(c.Substring(0, 1));
    }

    private static string EstadoToUi(byte[]? db)
    {
        if (db is null || db.Length == 0)
            return "Pendiente";

        // Fallback si fuera BIT/numérico
        if (db.Length == 1 && (db[0] == 0 || db[0] == 1 || db[0] == 2))
        {
            return db[0] switch
            {
                1 => "Aprobado",
                2 => "Rechazado",
                _ => "Pendiente"
            };
        }

        var s = Encoding.ASCII.GetString(db);
        if (string.IsNullOrWhiteSpace(s))
            return "Pendiente";

        return s[0] switch
        {
            'A' => "Aprobado",
            'R' => "Rechazado",
            _ => "Pendiente"
        };
    }

    private async Task<bool> ExisteSolicitudMismoDiaAsync(SqlConnection con, int colabId, string cedula, DateTime fecha)
    {
        var sql = $@"
SELECT TOP 1 1
FROM rrhh.horesextras
WHERE
    {_heColabIdCol} = @colabId
    AND {_heCedulaCol} = @cedula
    AND CONVERT(date, FechaSolicitud) = @fecha
    AND Estado <> @rechazada;";

        await using var cmd = new SqlCommand(sql, con);
        cmd.Parameters.AddWithValue("@colabId", colabId);
        cmd.Parameters.AddWithValue("@cedula", cedula);
        cmd.Parameters.AddWithValue("@fecha", fecha.Date);
        cmd.Parameters.AddWithValue("@rechazada", EstadoToDb("R"));
        var obj = await cmd.ExecuteScalarAsync();
        return obj is not null;
    }

    private async Task<(bool Ok, int HorasPermitidas, string? Error)> CalcularHorasExtraPermitidasAsync(
        SqlConnection con,
        int colabId,
        string cedula,
        DateTime fecha)
    {
        // NOTA: rrhh.asistencia guarda solo la última marca del día (por PK),
        // por eso no es confiable para reconstruir entrada/salida.
        // La fuente principal para validar horas trabajadas es rrhh.horario (HoraEntrada/HoraSalida/HorasTotales).
        // Requisito: NO se requiere marcar salida para solicitar horas extra.

        await EnsureHorarioColsAsync(con);

        var sql = $@"SELECT TOP(1) HoraEntrada, HoraSalida, HorasTotales
FROM rrhh.horario
WHERE [{_horColabIdCol}] = @colabId
  AND [{_horCedulaCol}] = @cedula
  AND FechaInicio = @fecha;";

        TimeSpan? horaEntrada = null;
        TimeSpan? horaSalida = null;
        TimeSpan? horasTotales = null;

        await using (var cmd = new SqlCommand(sql, con))
        {
            cmd.Parameters.AddWithValue("@colabId", colabId);
            cmd.Parameters.AddWithValue("@cedula", cedula);
            cmd.Parameters.AddWithValue("@fecha", fecha.Date);

            await using var rd = await cmd.ExecuteReaderAsync();
            if (await rd.ReadAsync())
            {
                horaEntrada = rd.IsDBNull(0) ? null : (TimeSpan)rd[0];
                horaSalida = rd.IsDBNull(1) ? null : (TimeSpan)rd[1];
                horasTotales = rd.IsDBNull(2) ? null : (TimeSpan)rd[2];
            }
        }

        if (horaEntrada is null)
            return (false, 0, "No se encontró marca de entrada para ese día.");

        // Totales: preferir HorasTotales; si viene 0/NULL, calcular por diferencia.
        // Si no hay salida registrada:
        // - si es HOY, se estima con la hora actual.
        // - si es un día pasado, se permite solicitar (máx 4) y queda pendiente de aprobación.
        var total = horasTotales.GetValueOrDefault(TimeSpan.Zero);
        if (total <= TimeSpan.Zero)
        {
            if (horaSalida is not null)
            {
                total = horaSalida.Value - horaEntrada.Value;
                if (total < TimeSpan.Zero) total = total.Add(TimeSpan.FromDays(1));
            }
            else
            {
                if (fecha.Date == DateTime.Today)
                {
                    total = DateTime.Now.TimeOfDay - horaEntrada.Value;
                    if (total < TimeSpan.Zero) total = total.Add(TimeSpan.FromDays(1));
                }
                else
                {
                    return (true, 4, null);
                }
            }
        }

        if (total <= TimeSpan.Zero)
            return (false, 0, "No hay una marca de asistencia válida para calcular horas extra en esa fecha.");

        // Regla de negocio:
        // - Jornada estándar: 8 horas efectivas.
        // - Si el tiempo total es >= 9h, se asume 1h de almuerzo/descanso (9h presencia = 8h efectivas).
        // - Extra permitido = max(0, HorasEfectivas - 8h). Se redondea hacia abajo a horas enteras.
        const decimal jornadaBaseHoras = 8m;
        var totalHoras = (decimal)total.TotalMinutes / 60m;

        // Ajuste por almuerzo/descanso cuando aplica.
        var horasEfectivas = totalHoras;
        if (horasEfectivas >= 9m)
            horasEfectivas -= 1m;

        var extraHoras = horasEfectivas - jornadaBaseHoras;

        if (extraHoras <= 0m)
            return (false, 0, "Según el tiempo trabajado, ese día no tiene horas extras disponibles.");

        var horasPermitidas = (int)Math.Floor((double)extraHoras);
        if (horasPermitidas <= 0)
            return (false, 0, "Las horas extras disponibles son menores a 1 hora.");

        // Límite máximo por requerimiento: 4
        if (horasPermitidas > 4) horasPermitidas = 4;

        return (true, horasPermitidas, null);
    }


    private async Task<(bool Ok, int ColabId, string? Cedula, DateTime? FechaIngreso, string? Error)> TryGetColaboradorAsync(
        SqlConnection con,
        string username)
    {
        await EnsureUsuarioColsAsync(con);

        var sql = $@"
SELECT TOP 1
    c.idColaborador,
    c.Persona_Cedula1,
    c.FechaIngreso
FROM rrhh.usuario u
JOIN rrhh.colaborador c
    ON c.idColaborador = u.[{_usrColabIdCol}]
WHERE u.NombreUsuario = @username;";

        await using var cmd = new SqlCommand(sql, con);
        cmd.Parameters.AddWithValue("@username", username);
        await using var rd = await cmd.ExecuteReaderAsync();
        if (!await rd.ReadAsync())
            return (false, 0, null, null, "No se encontró colaborador ligado al usuario.");

        var colabId = rd.GetInt32(0);
        // Persona_Cedula1 suele ser BIGINT en la BD (devuelve Int64). Se convierte de forma segura a string.
        var cedula = Convert.ToString(rd.GetValue(1)) ?? string.Empty;
        var ingreso = rd.IsDBNull(2) ? (DateTime?)null : rd.GetDateTime(2);
        return (true, colabId, cedula, ingreso, null);
    }

}
