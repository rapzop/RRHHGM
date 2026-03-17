using System;
using System.Collections.Generic;
using System.Data;
using Microsoft.Data.SqlClient;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;

namespace RRHHGM.Components.Incapacidades
{
    /// <summary>
    /// Servicio ADO.NET para el módulo de Incapacidades.
    /// Mantiene el mismo estilo de VacacionesService (Estado como BINARY(1) con códigos ASCII).
    /// </summary>
    public sealed class IncapacidadesService
    {
        private readonly string _connectionString;

        // Códigos de estado (ASCII): 'P' Pendiente, 'A' Aprobado, 'R' Rechazado
        private static readonly byte[] ESTADO_P = new byte[] { 0x50 };
        private static readonly byte[] ESTADO_A = new byte[] { 0x41 };
        private static readonly byte[] ESTADO_R = new byte[] { 0x52 };

        public IncapacidadesService(IConfiguration configuration)
        {
            _connectionString = configuration.GetConnectionString("DefaultConnection")
                ?? throw new InvalidOperationException("No existe la cadena de conexión 'DefaultConnection'.");
        }

        /// <summary>
        /// Crea una incapacidad para el usuario autenticado (mapeo: rrhh.usuario -> rrhh.colaborador).
        /// Útil para la pantalla de Colaborador y también para Admin (cuando registra su propia incapacidad).
        /// </summary>
        public async Task<(bool Ok, string? Error)> CrearIncapacidadParaUsuarioAsync(
            string username,
            DateTime fechaInicio,
            DateTime fechaFinaliza,
            int tipoIncapacidadId,
            string motivo,
            string? documentoAdjunto)
        {
            if (string.IsNullOrWhiteSpace(username))
                return (false, "Usuario no autenticado.");

            try
            {
                await using var con = new SqlConnection(_connectionString);
                await con.OpenAsync();

                var colab = await TryGetColaboradorAsync(con, username);
                if (!colab.Ok)
                    return (false, "No se encontró el colaborador del usuario.");

                var colabId = colab.ColabId;
                var cedula = colab.Cedula!;

                return await CrearIncapacidadAsync(
                    colabId,
                    cedula,
                    tipoIncapacidadId,   // <-- VA AQUÍ
                    fechaInicio,         // <-- 4to
                    fechaFinaliza,       // <-- 5to
                    motivo,
                    documentoAdjunto
                );

            }
            catch (Exception ex)
            {
                return (false, ex.Message);
            }
        }

        // -----------------------------
        // DTOs
        // -----------------------------

        public sealed class IncapacidadRowDto
        {
            public DateTime FechaSolicitud { get; set; }
            public DateTime FechaInicio { get; set; }
            public DateTime FechaFinaliza { get; set; }
            public int DiasIncapacidad { get; set; }
            public string EstadoDesc { get; set; } = "";
            public string Motivo { get; set; } = "";
        }

        public sealed class IncapacidadAdminRowDto
        {
            public DateTime FechaSolicitud { get; set; }
            public int ColabId { get; set; }
            public string Cedula { get; set; } = "";
            public string ColaboradorNombre { get; set; } = "";
            public DateTime FechaInicio { get; set; }
            public DateTime FechaFinaliza { get; set; }
            public int DiasIncapacidad { get; set; }
            public string EstadoDesc { get; set; } = "";
            public string Motivo { get; set; } = "";
            public string TipoDesc { get; set; } = "";
            public string? DocumentoAdjunto { get; set; }
        }

        public sealed class ColaboradorOption
        {
            public int IdColaborador { get; set; }
            public string Cedula { get; set; } = "";
            public string NombreCompleto { get; set; } = "";
        }

        public sealed class TipoIncapacidadOption
        {
            public int Id { get; set; }
            public string Descripcion { get; set; } = "";
        }

        // -----------------------------
        // Public API (Colaborador)
        // -----------------------------

        public async Task<(bool Ok, string? Error, List<IncapacidadRowDto> List)> GetMisIncapacidadesAsync(
            string username,
            DateTime desde,
            DateTime hasta,
            string estadoFiltro)
        {
            try
            {
                await using var con = new SqlConnection(_connectionString);
                await con.OpenAsync();

                var u = await TryGetColaboradorAsync(con, username);
                if (!u.Ok)
                    return (false, "No se encontró el colaborador del usuario.", new List<IncapacidadRowDto>());
                var colabId = u.ColabId;
                var cedula = u.Cedula;

                var estadoBytes = ParseEstadoFiltro(estadoFiltro);

                var sql = @"
SELECT TOP (200)
    i.FechaSolicitud,
    i.fechaInicio,
    i.fechaFinaliza,
    i.DiasIncapacidad,
    i.Estado,
    ISNULL(i.Motivo, '') AS Motivo
FROM rrhh.incapacidades i
WHERE i.Colaborador_idColaborador = @colabId
  AND i.Colaborador_Persona_Cedula1 = @cedula
  AND i.fechaInicio >= @desde
  AND i.fechaInicio <= @hasta
";
                if (estadoBytes is not null)
                    sql += "  AND i.Estado = @estado\n";

                sql += "ORDER BY i.FechaSolicitud DESC;";

                await using var cmd = new SqlCommand(sql, con);
                cmd.Parameters.AddWithValue("@colabId", colabId);
                cmd.Parameters.AddWithValue("@cedula", cedula);
                cmd.Parameters.AddWithValue("@desde", desde.Date);
                cmd.Parameters.AddWithValue("@hasta", hasta.Date);
                if (estadoBytes is not null)
                    cmd.Parameters.Add("@estado", SqlDbType.Binary, 1).Value = estadoBytes;

                var list = new List<IncapacidadRowDto>();
                await using var rd = await cmd.ExecuteReaderAsync();
                while (await rd.ReadAsync())
                {
                    var estado = (byte[])rd["Estado"];
                    list.Add(new IncapacidadRowDto
                    {
                        FechaSolicitud = SafeGetDateTime(rd, "FechaSolicitud"),
                        FechaInicio = SafeGetDateTime(rd, "fechaInicio"),
                        FechaFinaliza = SafeGetDateTime(rd, "fechaFinaliza"),
                        DiasIncapacidad = SafeGetInt(rd, "DiasIncapacidad"),
                        EstadoDesc = EstadoToDesc(estado),
                        Motivo = SafeGetString(rd, "Motivo")
                    });
                }

                return (true, null, list);
            }
            catch (Exception ex)
            {
                return (false, ex.Message, new List<IncapacidadRowDto>());
            }
        }

        // -----------------------------
        // Public API (Admin)
        // -----------------------------

        public async Task<(bool Ok, string? Error, List<IncapacidadAdminRowDto> List)> GetIncapacidadesAdminAsync(
            DateTime desde,
            DateTime hasta,
            string estadoFiltro)
        {
            try
            {
                await using var con = new SqlConnection(_connectionString);
                await con.OpenAsync();

                var estadoBytes = ParseEstadoFiltro(estadoFiltro);

                var sql = @"
SELECT TOP (500)
    i.FechaSolicitud,
    i.Colaborador_idColaborador,
    i.Colaborador_Persona_Cedula1,
    i.fechaInicio,
    i.fechaFinaliza,
    i.DiasIncapacidad,
    i.Estado,
    ISNULL(i.Motivo, '') AS Motivo,
    ISNULL(i.DocumentoAdjunto, '') AS DocumentoAdjunto,
    ISNULL(t.Descripcion, '') AS TipoDesc,
    ISNULL(p.Nombre, '') + ' ' + ISNULL(p.Apellido1, '') + ' ' + ISNULL(p.Apellido2, '') AS NombreCompleto
FROM rrhh.incapacidades i
LEFT JOIN rrhh.TipoIncapacidad t
    ON t.idIncapacidad = i.TipoIncapacidad_idIncapacidad
LEFT JOIN rrhh.colaborador c
    ON c.idColaborador = i.Colaborador_idColaborador
   AND c.Persona_Cedula1 = i.Colaborador_Persona_Cedula1
LEFT JOIN rrhh.persona p
    ON p.Cedula = c.Persona_Cedula1
WHERE i.FechaSolicitud >= @desde
  AND i.FechaSolicitud < @hastaExcl
";
                if (estadoBytes is not null)
                    sql += "  AND i.Estado = @estado\n";

                sql += "ORDER BY i.FechaSolicitud DESC;";

                await using var cmd = new SqlCommand(sql, con);
                cmd.Parameters.AddWithValue("@desde", desde.Date);
                cmd.Parameters.AddWithValue("@hastaExcl", hasta.Date.AddDays(1));
                if (estadoBytes is not null)
                    cmd.Parameters.Add("@estado", SqlDbType.Binary, 1).Value = estadoBytes;

                var list = new List<IncapacidadAdminRowDto>();
                await using var rd = await cmd.ExecuteReaderAsync();
                while (await rd.ReadAsync())
                {
                    var estado = (byte[])rd["Estado"];
                    list.Add(new IncapacidadAdminRowDto
                    {
                        FechaSolicitud = SafeGetDateTime(rd, "FechaSolicitud"),
                        ColabId = SafeGetInt(rd, "Colaborador_idColaborador"),
                        Cedula = SafeGetString(rd, "Colaborador_Persona_Cedula1"),
                        ColaboradorNombre = SafeGetString(rd, "NombreCompleto").Trim(),
                        FechaInicio = SafeGetDateTime(rd, "fechaInicio"),
                        FechaFinaliza = SafeGetDateTime(rd, "fechaFinaliza"),
                        DiasIncapacidad = SafeGetInt(rd, "DiasIncapacidad"),
                        EstadoDesc = EstadoToDesc(estado),
                        Motivo = SafeGetString(rd, "Motivo"),
                        TipoDesc = SafeGetString(rd, "TipoDesc"),
                        DocumentoAdjunto = SafeGetString(rd, "DocumentoAdjunto")
                    });
                }

                return (true, null, list);
            }
            catch (Exception ex)
            {
                return (false, ex.Message, new List<IncapacidadAdminRowDto>());
            }
        }

        public async Task<(bool Ok, string? Error)> AprobarAsync(int colabId, string cedula, DateTime fechaInicio)
        {
            return await SetEstadoAsync(colabId, cedula, fechaInicio, ESTADO_A);
        }

        public async Task<(bool Ok, string? Error)> RechazarAsync(int colabId, string cedula, DateTime fechaInicio)
        {
            return await SetEstadoAsync(colabId, cedula, fechaInicio, ESTADO_R);
        }

        public async Task<(bool Ok, string? Error)> CrearIncapacidadAsync(
            int colabId,
            string cedula,
            int tipoIncapacidadId,
            DateTime fechaInicio,
            DateTime fechaFinaliza,
            string motivo,
            string? documentoAdjunto)
        {
            try
            {
                // 1) Validación de fechas
                var hoy = DateTime.Today;

                if (fechaInicio.Date > hoy)
                    return (false, "No se puede registrar una incapacidad para una fecha futura (mañana o más).");

                if (fechaFinaliza.Date > hoy)
                    return (false, "La fecha de finalización no puede ser futura.");

                if (fechaFinaliza.Date < fechaInicio.Date)
                    return (false, "La fecha finaliza no puede ser menor a la fecha inicio.");

                var dias = (fechaFinaliza.Date - fechaInicio.Date).Days + 1;
                if (dias <= 0)
                    return (false, "Los días de incapacidad deben ser al menos 1.");

                await using var con = new SqlConnection(_connectionString);
                await con.OpenAsync();

                // 2) Duplicado por persona + día
                if (await ExisteIncapacidadMismaPersonaMismoDiaAsync(con, colabId, cedula, fechaInicio.Date))
                    return (false, "Ya existe una incapacidad registrada para esta persona en ese día.");

                // 3) Insert
                var sql = @"
INSERT INTO rrhh.incapacidades
(
    fechaInicio,
    fechaFinaliza,
    DiasIncapacidad,
    FechaSolicitud,
    Estado,
    Motivo,
    DocumentoAdjunto,
    TipoIncapacidad_idIncapacidad,
    Colaborador_idColaborador,
    Colaborador_Persona_Cedula1
)
VALUES
(
    @ini,
    @fin,
    @dias,
    @sol,
    @estado,
    @motivo,
    @doc,
    @tipo,
    @colabId,
    @cedula
);
";

                await using var cmd = new SqlCommand(sql, con);
                cmd.Parameters.AddWithValue("@ini", fechaInicio.Date);
                cmd.Parameters.AddWithValue("@fin", fechaFinaliza.Date);
                cmd.Parameters.AddWithValue("@dias", dias);
                cmd.Parameters.AddWithValue("@sol", DateTime.Now);
                cmd.Parameters.Add("@estado", SqlDbType.Binary, 1).Value = ESTADO_P;
                cmd.Parameters.AddWithValue("@motivo", (motivo ?? string.Empty).Trim());
                cmd.Parameters.AddWithValue("@doc", string.IsNullOrWhiteSpace(documentoAdjunto) ? (object)DBNull.Value : documentoAdjunto.Trim());
                cmd.Parameters.AddWithValue("@tipo", tipoIncapacidadId);
                cmd.Parameters.AddWithValue("@colabId", colabId);
                cmd.Parameters.AddWithValue("@cedula", cedula);

                var rows = await cmd.ExecuteNonQueryAsync();
                if (rows <= 0)
                    return (false, "No se insertó la incapacidad.");

                return (true, null);
            }
            catch (Exception ex)
            {
                return (false, ex.Message);
            }
        }

        public async Task<(bool Ok, string? Error, List<ColaboradorOption> List)> GetColaboradoresAsync()
        {
            try
            {
                await using var con = new SqlConnection(_connectionString);
                await con.OpenAsync();

                var sql = @"
SELECT TOP (1000)
    c.idColaborador1 AS IdColaborador,
    c.Persona_Cedula1 AS Cedula,
    ISNULL(p.Nombre,'') + ' ' + ISNULL(p.Apellido1,'') + ' ' + ISNULL(p.Apellido2,'') AS NombreCompleto
FROM rrhh.colaborador c
LEFT JOIN rrhh.persona p
    ON p.Cedula1 = c.Persona_Cedula1
ORDER BY NombreCompleto;
";

                await using var cmd = new SqlCommand(sql, con);
                var list = new List<ColaboradorOption>();
                await using var rd = await cmd.ExecuteReaderAsync();
                while (await rd.ReadAsync())
                {
                    list.Add(new ColaboradorOption
                    {
                        IdColaborador = SafeGetInt(rd, "IdColaborador"),
                        Cedula = SafeGetString(rd, "Cedula"),
                        NombreCompleto = SafeGetString(rd, "NombreCompleto").Trim()
                    });
                }

                return (true, null, list);
            }
            catch (Exception ex)
            {
                return (false, ex.Message, new List<ColaboradorOption>());
            }
        }

        public async Task<(bool Ok, string? Error, List<TipoIncapacidadOption> List)> GetTiposIncapacidadAsync()
        {
            try
            {
                await using var con = new SqlConnection(_connectionString);
                await con.OpenAsync();

                var sql = @"
SELECT idIncapacidad, Descripcion
FROM rrhh.TipoIncapacidad
ORDER BY Descripcion;
";

                await using var cmd = new SqlCommand(sql, con);
                var list = new List<TipoIncapacidadOption>();
                await using var rd = await cmd.ExecuteReaderAsync();
                while (await rd.ReadAsync())
                {
                    list.Add(new TipoIncapacidadOption
                    {
                        Id = SafeGetInt(rd, "idIncapacidad"),
                        Descripcion = SafeGetString(rd, "Descripcion")
                    });
                }

                return (true, null, list);
            }
            catch (Exception ex)
            {
                return (false, ex.Message, new List<TipoIncapacidadOption>());
            }
        }

        // -----------------------------
        // Helpers
        // -----------------------------

        private async Task<(bool Ok, string? Error)> SetEstadoAsync(int colabId, string cedula, DateTime fechaInicio, byte[] nuevoEstado)
        {
            try
            {
                await using var con = new SqlConnection(_connectionString);
                await con.OpenAsync();
                await using var tx = await con.BeginTransactionAsync();

                var sql = @"
UPDATE rrhh.incapacidades
SET Estado = @estado
WHERE Colaborador_idColaborador = @colabId
  AND Colaborador_Persona_Cedula1 = @cedula
  AND fechaInicio = @ini;
";
                await using (var cmd = new SqlCommand(sql, con, (SqlTransaction)tx))
                {
                    cmd.Parameters.Add("@estado", SqlDbType.Binary, 1).Value = nuevoEstado;
                    cmd.Parameters.AddWithValue("@colabId", colabId);
                    cmd.Parameters.AddWithValue("@cedula", cedula);
                    cmd.Parameters.AddWithValue("@ini", fechaInicio.Date);

                    var rows = await cmd.ExecuteNonQueryAsync();
                    if (rows <= 0)
                        return (false, "No se actualizó el estado (no se encontró el registro).");
                }

                if (nuevoEstado.Length > 0 && nuevoEstado[0] == 0x41)
                {
                    var rango = await GetRangoIncapacidadAsync(con, (SqlTransaction)tx, colabId, cedula, fechaInicio.Date);
                    if (!rango.ok)
                    {
                        await tx.RollbackAsync();
                        return (false, rango.error ?? "No se pudo obtener el rango de la incapacidad.");
                    }

                    await AnularPermisosSolapadosAsync(con, (SqlTransaction)tx, colabId, cedula, rango.ini, rango.fin);
                    await AnularVacacionesSolapadasAsync(con, (SqlTransaction)tx, colabId, cedula, rango.ini, rango.fin);
                }

                await tx.CommitAsync();
                return (true, null);
            }
            catch (Exception ex)
            {
                return (false, ex.Message);
            }
        }

        private static async Task<(bool ok, DateTime ini, DateTime fin, string? error)> GetRangoIncapacidadAsync(
            SqlConnection con,
            SqlTransaction tx,
            int colabId,
            string cedula,
            DateTime fechaInicio)
        {
            const string sql = @"
SELECT TOP (1) fechaInicio, fechaFinaliza
FROM rrhh.incapacidades
WHERE Colaborador_idColaborador = @colabId
  AND Colaborador_Persona_Cedula1 = @cedula
  AND fechaInicio = @ini;";

            await using var cmd = new SqlCommand(sql, con, tx);
            cmd.Parameters.AddWithValue("@colabId", colabId);
            cmd.Parameters.AddWithValue("@cedula", cedula);
            cmd.Parameters.AddWithValue("@ini", fechaInicio.Date);

            await using var rd = await cmd.ExecuteReaderAsync();
            if (!await rd.ReadAsync())
                return (false, DateTime.MinValue, DateTime.MinValue, "No se encontró la incapacidad aprobada.");

            return (true, Convert.ToDateTime(rd.GetValue(0)).Date, Convert.ToDateTime(rd.GetValue(1)).Date, null);
        }

        private static async Task AnularPermisosSolapadosAsync(
            SqlConnection con,
            SqlTransaction tx,
            int colabId,
            string cedula,
            DateTime fechaInicio,
            DateTime fechaFinaliza)
        {
            const string sql = @"
UPDATE rrhh.permiso
SET Estado = @rechazado
WHERE Colaborador_idColaborador = @colabId
  AND Colaborador_Persona_Cedula1 = @cedula
  AND FechaInicio <= @fin
  AND FechaFinaliza >= @ini
  AND (Estado = @aprobado OR Estado = 0x01);";

            await using var cmd = new SqlCommand(sql, con, tx);
            cmd.Parameters.Add("@rechazado", SqlDbType.Binary, 1).Value = ESTADO_R;
            cmd.Parameters.Add("@aprobado", SqlDbType.Binary, 1).Value = ESTADO_A;
            cmd.Parameters.AddWithValue("@colabId", colabId);
            cmd.Parameters.AddWithValue("@cedula", cedula);
            cmd.Parameters.AddWithValue("@ini", fechaInicio.Date);
            cmd.Parameters.AddWithValue("@fin", fechaFinaliza.Date);
            await cmd.ExecuteNonQueryAsync();
        }

        private static async Task AnularVacacionesSolapadasAsync(
            SqlConnection con,
            SqlTransaction tx,
            int colabId,
            string cedula,
            DateTime fechaInicio,
            DateTime fechaFinaliza)
        {
            const string sql = @"
UPDATE rrhh.vacaciones
SET Estado = @rechazado,
    FechaResolucion = GETDATE()
WHERE Colaborador_idColaborador = @colabId
  AND Colaborador_Persona_Cedula = @cedula
  AND fechaInicio <= @fin
  AND FechaFin >= @ini
  AND (Estado = @aprobado OR Estado = 0x01);";

            await using var cmd = new SqlCommand(sql, con, tx);
            cmd.Parameters.Add("@rechazado", SqlDbType.Binary, 1).Value = ESTADO_R;
            cmd.Parameters.Add("@aprobado", SqlDbType.Binary, 1).Value = ESTADO_A;
            cmd.Parameters.AddWithValue("@colabId", colabId);
            cmd.Parameters.AddWithValue("@cedula", cedula);
            cmd.Parameters.AddWithValue("@ini", fechaInicio.Date);
            cmd.Parameters.AddWithValue("@fin", fechaFinaliza.Date);
            await cmd.ExecuteNonQueryAsync();
        }

        private static byte[]? ParseEstadoFiltro(string estado)
        {
            if (string.IsNullOrWhiteSpace(estado) || estado.Equals("Todos", StringComparison.OrdinalIgnoreCase))
                return null;

            if (estado.Equals("Pendiente", StringComparison.OrdinalIgnoreCase))
                return ESTADO_P;

            if (estado.Equals("Aprobado", StringComparison.OrdinalIgnoreCase))
                return ESTADO_A;

            if (estado.Equals("Rechazado", StringComparison.OrdinalIgnoreCase))
                return ESTADO_R;

            return null;
        }

        private static string EstadoToDesc(byte[] estado)
        {
            if (estado is null || estado.Length == 0)
                return "Desconocido";

            return estado[0] switch
            {
                0x50 => "Pendiente",
                0x41 => "Aprobado",
                0x52 => "Rechazado",
                _ => "Desconocido"
            };
        }

        private static bool EsFinDeSemana(DateTime d)
            => d.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday;

        private static int SafeGetInt(SqlDataReader rd, string col)
        {
            var idx = rd.GetOrdinal(col);
            return rd.IsDBNull(idx) ? 0 : Convert.ToInt32(rd.GetValue(idx));
        }

        private static string SafeGetString(SqlDataReader rd, string col)
        {
            var idx = rd.GetOrdinal(col);
            return rd.IsDBNull(idx) ? string.Empty : Convert.ToString(rd.GetValue(idx)) ?? string.Empty;
        }

        private static DateTime SafeGetDateTime(SqlDataReader rd, string col)
        {
            var idx = rd.GetOrdinal(col);
            if (rd.IsDBNull(idx))
                return DateTime.MinValue;

            var v = rd.GetValue(idx);
            if (v is DateTime dt)
                return dt;

            return Convert.ToDateTime(v);
        }

        private static async Task<bool> ExisteIncapacidadMismaPersonaMismoDiaAsync(
            SqlConnection con,
            int colabId,
            string cedula,
            DateTime fechaInicio)
        {
            var sql = @"
SELECT TOP (1) 1
FROM rrhh.incapacidades
WHERE Colaborador_idColaborador = @colabId
  AND Colaborador_Persona_Cedula1 = @cedula
  AND fechaInicio = @ini;
";
            await using var cmd = new SqlCommand(sql, con);
            cmd.Parameters.AddWithValue("@colabId", colabId);
            cmd.Parameters.AddWithValue("@cedula", cedula);
            cmd.Parameters.AddWithValue("@ini", fechaInicio.Date);

            var res = await cmd.ExecuteScalarAsync();
            return res is not null;
        }

        /// <summary>
        /// Obtiene el colaborador (id y cédula) asociado al username.
        /// La lógica se mantiene igual a VacacionesService.
        /// </summary>
        private static async Task<(bool Ok, int ColabId, string Cedula, DateTime? FechaIngreso)>
            TryGetColaboradorAsync(SqlConnection con, string username)
        {
            var sql = @"
SELECT TOP (1)
    u.Colaborador_idColaborador1,
    u.Colaborador_Persona_Cedula1,
    c.FechaIngreso
FROM rrhh.usuario u
LEFT JOIN rrhh.colaborador c
    ON c.idColaborador = u.Colaborador_idColaborador1
   AND c.Persona_Cedula1 = u.Colaborador_Persona_Cedula1
WHERE u.NombreUsuario = @username;
";

            await using var cmd = new SqlCommand(sql, con);
            cmd.Parameters.AddWithValue("@username", username);

            await using var rd = await cmd.ExecuteReaderAsync();
            if (!await rd.ReadAsync())
                return (false, 0, string.Empty, null);

            var colabId = SafeGetInt(rd, "Colaborador_idColaborador1");
            var cedula = SafeGetString(rd, "Colaborador_Persona_Cedula1");

            // FechaIngreso puede venir nula
            DateTime? fechaIngreso = null;
            var idx = rd.GetOrdinal("FechaIngreso");
            if (!rd.IsDBNull(idx))
                fechaIngreso = Convert.ToDateTime(rd.GetValue(idx));

            var ok = colabId > 0 && !string.IsNullOrWhiteSpace(cedula);
            return (ok, colabId, cedula, fechaIngreso);
        }
    }
}
