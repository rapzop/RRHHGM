using System.Data;
using Microsoft.Data.SqlClient;

namespace RRHHGM.Components.Permisos
{
    /// <summary>
    /// Servicio de Permisos Laborales. No modifica el esquema de BD (solo ajusta consultas a los nombres reales).
    /// </summary>
    public sealed class PermisoService
    {
        private readonly string _cs;

        public PermisoService(IConfiguration configuration)
        {
            _cs = configuration.GetConnectionString("DefaultConnection")
                  ?? configuration["ConnectionStrings:DefaultConnection"]
                  ?? throw new InvalidOperationException("No se encontró ConnectionStrings:DefaultConnection");
        }

        // ============================
        // TIPOS DE PERMISO
        // ============================
        public async Task<(bool ok, string? error, List<TipoPermisoDto> list)> GetTiposAsync()
        {
            var list = new List<TipoPermisoDto>();

            try
            {
                await using var con = new SqlConnection(_cs);
                await con.OpenAsync();

                // En tu BD la columna es: rrhh.tipopermiso.Descricion (sin 'p')
                const string sql = "SELECT idPermiso, Descricion AS Descripcion FROM rrhh.tipopermiso ORDER BY idPermiso;";

                await using var cmd = new SqlCommand(sql, con);
                await using var rd = await cmd.ExecuteReaderAsync();

                while (await rd.ReadAsync())
                {
                    list.Add(new TipoPermisoDto
                    {
                        IdPermiso = rd.GetInt32(0),
                        Descripcion = rd.IsDBNull(1) ? string.Empty : rd.GetString(1)
                    });
                }

                return (true, null, list);
            }
            catch (Exception ex)
            {
                return (false, ex.Message, list);
            }
        }

        // ============================
        // ADMIN: LISTAR / FILTRAR
        // ============================
        public Task<(bool ok, string? error, List<PermisoRowDto> list)> GetPendientesAsync(
            DateTime desde,
            DateTime hasta,
            string? estadoFiltro)
            => GetPermisosAdminAsync(desde, hasta, estadoFiltro);

        public async Task<(bool ok, string? error, List<PermisoRowDto> list)> GetPermisosAdminAsync(
            DateTime desde,
            DateTime hasta,
            string? estadoFiltro)
        {
            var list = new List<PermisoRowDto>();

            try
            {
                await using var con = new SqlConnection(_cs);
                await con.OpenAsync();

                // Nota: se arma en 1 línea para evitar errores por strings multilínea al copiar/pegar.
                const string sql =
                    "SELECT " +
                    "p.FechaSolicitud, p.FechaInicio, p.FechaFinaliza, p.DiasPermiso, p.HoraPermiso, " +
                    "p.Estado, p.ConGoceSalarial, p.TipoPermiso_idPermiso, p.Colaborador_idColaborador, p.Colaborador_Persona_Cedula1, " +
                    "tp.Descricion AS TipoPermisoDesc, " +
                    "LTRIM(RTRIM(COALESCE(per.Nombre,'') + ' ' + COALESCE(per.Apellido1,'') + ' ' + COALESCE(per.Apellido2,''))) AS NombreCompleto " +
                    "FROM rrhh.permiso p " +
                    "LEFT JOIN rrhh.tipopermiso tp ON tp.idPermiso = p.TipoPermiso_idPermiso " +
                    "LEFT JOIN rrhh.persona per ON per.Cedula = p.Colaborador_Persona_Cedula1 " +
                    "WHERE p.FechaSolicitud >= @desde AND p.FechaSolicitud < @hastaEx " +
                    "AND (@estado IS NULL OR p.Estado = @estado) " +
                    "ORDER BY p.FechaSolicitud DESC;";

                await using var cmd = new SqlCommand(sql, con);
                cmd.Parameters.AddWithValue("@desde", desde.Date);
                cmd.Parameters.AddWithValue("@hastaEx", hasta.Date.AddDays(1));

                var est = NormalizeEstadoFiltro(estadoFiltro);
                if (est is null)
                {
                    cmd.Parameters.Add("@estado", SqlDbType.Binary, 1).Value = DBNull.Value;
                }
                else
                {
                    cmd.Parameters.Add("@estado", SqlDbType.Binary, 1).Value = CharToBinary1(est.Value);
                }

                await using var rd = await cmd.ExecuteReaderAsync();
                while (await rd.ReadAsync())
                {
                    list.Add(MapPermisoRow(rd));
                }

                return (true, null, list);
            }
            catch (Exception ex)
            {
                return (false, ex.Message, list);
            }
        }

        // ============================
        // COLABORADOR: MIS PERMISOS
        // ============================
        public async Task<(bool ok, string? error, List<PermisoRowDto> list)> GetMisPermisosAsync(
            string username,
            DateTime desde,
            DateTime hasta,
            string? estadoFiltro)
        {
            var list = new List<PermisoRowDto>();

            try
            {
                await using var con = new SqlConnection(_cs);
                await con.OpenAsync();

                var (colabOk, colabId, cedula, colabErr) = await TryGetColaboradorAsync(con, username);
                if (!colabOk)
                    return (false, colabErr ?? "No se pudo obtener el colaborador.", list);

                const string sql =
                    "SELECT " +
                    "p.FechaSolicitud, p.FechaInicio, p.FechaFinaliza, p.DiasPermiso, p.HoraPermiso, " +
                    "p.Estado, p.ConGoceSalarial, p.TipoPermiso_idPermiso, p.Colaborador_idColaborador, p.Colaborador_Persona_Cedula1, " +
                    "tp.Descricion AS TipoPermisoDesc, " +
                    "LTRIM(RTRIM(COALESCE(per.Nombre,'') + ' ' + COALESCE(per.Apellido1,'') + ' ' + COALESCE(per.Apellido2,''))) AS NombreCompleto " +
                    "FROM rrhh.permiso p " +
                    "LEFT JOIN rrhh.tipopermiso tp ON tp.idPermiso = p.TipoPermiso_idPermiso " +
                    "LEFT JOIN rrhh.persona per ON per.Cedula = p.Colaborador_Persona_Cedula1 " +
                    "WHERE p.Colaborador_idColaborador = @colabId AND p.Colaborador_Persona_Cedula1 = @cedula " +
                    "AND p.FechaSolicitud >= @desde AND p.FechaSolicitud < @hastaEx " +
                    "AND (@estado IS NULL OR p.Estado = @estado) " +
                    "ORDER BY p.FechaSolicitud DESC;";

                await using var cmd = new SqlCommand(sql, con);
                cmd.Parameters.AddWithValue("@colabId", colabId);
                cmd.Parameters.AddWithValue("@cedula", cedula);
                cmd.Parameters.AddWithValue("@desde", desde.Date);
                cmd.Parameters.AddWithValue("@hastaEx", hasta.Date.AddDays(1));

                var est = NormalizeEstadoFiltro(estadoFiltro);
                if (est is null)
                {
                    cmd.Parameters.Add("@estado", SqlDbType.Binary, 1).Value = DBNull.Value;
                }
                else
                {
                    cmd.Parameters.Add("@estado", SqlDbType.Binary, 1).Value = CharToBinary1(est.Value);
                }

                await using var rd = await cmd.ExecuteReaderAsync();
                while (await rd.ReadAsync())
                {
                    list.Add(MapPermisoRow(rd));
                }

                return (true, null, list);
            }
            catch (Exception ex)
            {
                return (false, ex.Message, list);
            }
        }

        // ============================
        // CREAR SOLICITUD (día / horas)
        // ============================
        public async Task<(bool ok, string? error)> CrearSolicitudAsync(
            string username,
            DateTime fechaInicio,
            DateTime fechaFinaliza,
            int tipoPermisoId,
            bool conGoceSalarial,
            int? horas = null,
            TimeSpan? horaPermiso = null,
            DateTime? fechaSolicitud = null)
        {
            try
            {
                await using var con = new SqlConnection(_cs);
                await con.OpenAsync();

                var (colabOk, colabId, cedula, colabErr) = await TryGetColaboradorAsync(con, username);
                if (!colabOk)
                    return (false, colabErr ?? "No se pudo obtener el colaborador.");

                var sol = (fechaSolicitud ?? DateTime.Today).Date;

                int cantidad;
                TimeSpan hora;

                if (horas.HasValue)
                {
                    if (!horaPermiso.HasValue)
                        return (false, "Debe indicar la hora de inicio para permisos por horas.");

                    if (horas.Value < 1 || horas.Value > 12)
                        return (false, "La cantidad de horas debe estar entre 1 y 12.");

                    cantidad = horas.Value;
                    hora = horaPermiso.Value;
                    fechaInicio = fechaInicio.Date;
                    fechaFinaliza = fechaInicio;

                    if (hora < new TimeSpan(8, 0, 0) || hora > new TimeSpan(17, 0, 0))
                        return (false, "La hora de inicio debe estar entre 08:00 y 17:00.");
                }
                else
                {
                    var ini = fechaInicio.Date;
                    var fin = fechaFinaliza.Date;

                    if (fin < ini)
                        return (false, "La fecha final no puede ser menor que la fecha inicial.");

                    cantidad = (int)(fin - ini).TotalDays + 1;
                    fechaInicio = ini;
                    fechaFinaliza = fin;
                    hora = TimeSpan.Zero;
                }

                if (await ExistePermisoDuplicadoAsync(con, colabId, cedula, fechaInicio, fechaFinaliza, tipoPermisoId))
                    return (false, "Ya existe una solicitud de permiso para ese mismo rango de fechas y tipo.");

                const string ins =
                    "INSERT INTO rrhh.permiso " +
                    "(FechaInicio, FechaFinaliza, FechaSolicitud, DiasPermiso, HoraPermiso, Estado, ConGoceSalarial, " +
                    "TipoPermiso_idPermiso, Colaborador_idColaborador, Colaborador_Persona_Cedula1) " +
                    "VALUES (@ini, @fin, @sol, @cant, @hora, @estado, @goce, @tipo, @colabId, @cedula);";

                await using var cmd = new SqlCommand(ins, con);
                cmd.Parameters.AddWithValue("@ini", fechaInicio.Date);
                cmd.Parameters.AddWithValue("@fin", fechaFinaliza.Date);
                cmd.Parameters.AddWithValue("@sol", sol);
                cmd.Parameters.AddWithValue("@cant", cantidad);
                cmd.Parameters.Add("@hora", SqlDbType.Time).Value = hora;
                cmd.Parameters.Add("@estado", SqlDbType.Binary, 1).Value = CharToBinary1('P');
                cmd.Parameters.Add("@goce", SqlDbType.Binary, 1).Value = CharToBinary1(conGoceSalarial ? 'S' : 'N');
                cmd.Parameters.AddWithValue("@tipo", tipoPermisoId);
                cmd.Parameters.AddWithValue("@colabId", colabId);
                cmd.Parameters.AddWithValue("@cedula", cedula);

                await cmd.ExecuteNonQueryAsync();

                await TryInsertNotificacionAsync(con, colabId, cedula, "Solicitud de permiso enviada.");

                return (true, null);
            }
            catch (SqlException ex) when (ex.Number == 2627 || ex.Number == 2601)
            {
                return (false, "Ya existe una solicitud de permiso con esos mismos datos.");
            }
            catch (SqlException ex) when (ex.Number == 547)
            {
                return (false, "No se pudo guardar la solicitud porque hay datos relacionados inválidos.");
            }
            catch (Exception ex)
            {
                return (false, $"Error al guardar la solicitud: {ex.Message}");
            }
        }

        private static async Task<bool> ExistePermisoDuplicadoAsync(
            SqlConnection con,
            int colabId,
            long cedula,
            DateTime fechaInicio,
            DateTime fechaFinaliza,
            int tipoPermisoId)
        {
            const string sql =
                "SELECT COUNT(1) " +
                "FROM rrhh.permiso " +
                "WHERE Colaborador_idColaborador = @colabId " +
                "  AND Colaborador_Persona_Cedula1 = @cedula " +
                "  AND FechaInicio = @ini " +
                "  AND FechaFinaliza = @fin " +
                "  AND TipoPermiso_idPermiso = @tipo;";

            await using var cmd = new SqlCommand(sql, con);
            cmd.Parameters.AddWithValue("@colabId", colabId);
            cmd.Parameters.AddWithValue("@cedula", cedula);
            cmd.Parameters.AddWithValue("@ini", fechaInicio.Date);
            cmd.Parameters.AddWithValue("@fin", fechaFinaliza.Date);
            cmd.Parameters.AddWithValue("@tipo", tipoPermisoId);

            return Convert.ToInt32(await cmd.ExecuteScalarAsync()) > 0;
        }

        // ============================
        // ADMIN: APROBAR / RECHAZAR
        // ============================
        public Task<(bool ok, string? error)> AprobarAsync(PermisoKeyDto key) => CambiarEstadoAsync(key, 'A');
        public Task<(bool ok, string? error)> RechazarAsync(PermisoKeyDto key) => CambiarEstadoAsync(key, 'R');

        private async Task<(bool ok, string? error)> CambiarEstadoAsync(PermisoKeyDto key, char nuevoEstado)
        {
            try
            {
                await using var con = new SqlConnection(_cs);
                await con.OpenAsync();

                const string sql =
                    "UPDATE rrhh.permiso SET Estado = @estado " +
                    "WHERE FechaSolicitud = @sol AND FechaInicio = @ini AND FechaFinaliza = @fin " +
                    "AND TipoPermiso_idPermiso = @tipo AND Colaborador_idColaborador = @colabId AND Colaborador_Persona_Cedula1 = @cedula;";

                await using var cmd = new SqlCommand(sql, con);
                cmd.Parameters.Add("@estado", SqlDbType.Binary, 1).Value = CharToBinary1(nuevoEstado);
                cmd.Parameters.AddWithValue("@sol", key.FechaSolicitud.Date);
                cmd.Parameters.AddWithValue("@ini", key.FechaInicio.Date);
                cmd.Parameters.AddWithValue("@fin", key.FechaFinaliza.Date);
                cmd.Parameters.AddWithValue("@tipo", key.TipoPermisoId);
                cmd.Parameters.AddWithValue("@colabId", key.ColaboradorId);
                cmd.Parameters.AddWithValue("@cedula", key.Cedula);

                var rows = await cmd.ExecuteNonQueryAsync();
                if (rows <= 0)
                    return (false, "No se encontró la solicitud para actualizar.");

                var msg = nuevoEstado == 'A' ? "Permiso aprobado." : "Permiso rechazado.";
                await TryInsertNotificacionAsync(con, key.ColaboradorId, key.Cedula, msg);

                return (true, null);
            }
            catch (Exception ex)
            {
                return (false, ex.Message);
            }
        }

        // ============================
        // HELPERS
        // ============================
        private static async Task<(bool ok, int colabId, long cedula, string? error)> TryGetColaboradorAsync(
            SqlConnection con,
            string username)
        {
            // En tu BD: rrhh.usuario.Colaborador_idColaborador1 (ojo el "1")
            // Se deja fallback a Colaborador_idColaborador por si cambia.
            static async Task<(bool ok, int colabId, long cedula, string? error)> RunAsync(SqlConnection con, string username, string sql)
            {
                await using var cmd = new SqlCommand(sql, con);
                cmd.Parameters.AddWithValue("@u", username);

                await using var rd = await cmd.ExecuteReaderAsync();
                if (!await rd.ReadAsync())
                    return (false, 0, 0, "No se encontró el usuario en rrhh.usuario.");

                if (rd.IsDBNull(0) || rd.IsDBNull(1))
                    return (false, 0, 0, "El usuario no está ligado a un colaborador (id/cedula en NULL).");

                var colabId = Convert.ToInt32(rd.GetValue(0));
                var cedula = Convert.ToInt64(rd.GetValue(1));
                return (true, colabId, cedula, null);
            }

            const string sqlV1 = "SELECT u.Colaborador_idColaborador1, u.Colaborador_Persona_Cedula1 FROM rrhh.usuario u WHERE u.NombreUsuario = @u;";

            try
            {
                return await RunAsync(con, username, sqlV1);
            }
            catch (SqlException ex) when (ex.Number == 207) // Invalid column name
            {
                const string sqlV0 = "SELECT u.Colaborador_idColaborador, u.Colaborador_Persona_Cedula1 FROM rrhh.usuario u WHERE u.NombreUsuario = @u;";
                try
                {
                    return await RunAsync(con, username, sqlV0);
                }
                catch (Exception ex2)
                {
                    return (false, 0, 0, ex2.Message);
                }
            }
            catch (Exception ex)
            {
                return (false, 0, 0, ex.Message);
            }
        }

        private static async Task TryInsertNotificacionAsync(SqlConnection con, int colabId, long cedula, string dato)
        {
            try
            {
                const string sql =
                    "INSERT INTO rrhh.notificaciones (FechaNotificacion, DatoNotificacion, Leida, Colaborador_idColaborador, Colaborador_Persona_Cedula1) " +
                    "VALUES (@f, @d, @l, @c, @ce);";

                await using var cmd = new SqlCommand(sql, con);
                cmd.Parameters.AddWithValue("@f", DateTime.Today);
                cmd.Parameters.AddWithValue("@d", dato);
                cmd.Parameters.Add("@l", SqlDbType.Binary, 1).Value = CharToBinary1('N');
                cmd.Parameters.AddWithValue("@c", colabId);
                cmd.Parameters.AddWithValue("@ce", cedula);

                await cmd.ExecuteNonQueryAsync();
            }
            catch
            {
                // opcional
            }
        }

        private static PermisoRowDto MapPermisoRow(SqlDataReader rd)
        {
            // Mismo orden de SELECT
            var fechaSolicitud = rd.GetDateTime(0).Date;
            var fechaInicio = rd.GetDateTime(1).Date;
            var fechaFinaliza = rd.GetDateTime(2).Date;

            var cantidad = rd.IsDBNull(3) ? 0 : Convert.ToInt32(rd.GetValue(3));

            TimeSpan? horaPermiso = null;
            if (!rd.IsDBNull(4))
            {
                var t = rd.GetTimeSpan(4);
                if (t != TimeSpan.Zero)
                    horaPermiso = t;
            }

            var estadoChar = Binary1ToChar(rd.IsDBNull(5) ? null : (byte[])rd.GetValue(5));
            var goceChar = Binary1ToChar(rd.IsDBNull(6) ? null : (byte[])rd.GetValue(6));

            var tipoId = rd.IsDBNull(7) ? 0 : Convert.ToInt32(rd.GetValue(7));
            var colabId = rd.IsDBNull(8) ? 0 : Convert.ToInt32(rd.GetValue(8));
            var cedula = rd.IsDBNull(9) ? 0 : Convert.ToInt64(rd.GetValue(9));

            var tipoDesc = rd.IsDBNull(10) ? string.Empty : Convert.ToString(rd.GetValue(10)) ?? string.Empty;
            var nombre = rd.IsDBNull(11) ? string.Empty : Convert.ToString(rd.GetValue(11)) ?? string.Empty;

            var key = new PermisoKeyDto(
                FechaSolicitud: fechaSolicitud,
                ColaboradorId: colabId,
                Cedula: cedula,
                FechaInicio: fechaInicio,
                FechaFinaliza: fechaFinaliza,
                TipoPermisoId: tipoId
            );

            return new PermisoRowDto
            {
                Key = key,
                DiasPermiso = cantidad,
                HoraPermiso = horaPermiso,
                ConGoceSalarial = (goceChar == 'S'),
                EstadoCode = estadoChar,
                EstadoDesc = EstadoToText(estadoChar),
                TipoPermisoDesc = tipoDesc,
                NombreCompleto = nombre
            };
        }

        private static string EstadoToText(char c) => c switch
        {
            'P' => "Pendiente",
            'A' => "Aprobado",
            'R' => "Rechazado",
            _ => "Desconocido"
        };

        private static char? NormalizeEstadoFiltro(string? estadoFiltro)
        {
            if (string.IsNullOrWhiteSpace(estadoFiltro))
                return null;

            var s = estadoFiltro.Trim().ToUpperInvariant();
            if (s is "P" or "PENDIENTE") return 'P';
            if (s is "A" or "APROBADO") return 'A';
            if (s is "R" or "RECHAZADO") return 'R';
            if (s is "TODOS") return null;

            return null;
        }

        private static byte[] CharToBinary1(char c) => new[] { (byte)c };

        private static char Binary1ToChar(byte[]? bytes)
        {
            if (bytes is null || bytes.Length == 0) return '\0';
            return (char)bytes[0];
        }
    }

    // ============================
    // DTOs
    // ============================
    public sealed class TipoPermisoDto
    {
        public int IdPermiso { get; set; }
        public string Descripcion { get; set; } = string.Empty;
    }

    public readonly record struct PermisoKeyDto(
        DateTime FechaSolicitud,
        int ColaboradorId,
        long Cedula,
        DateTime FechaInicio,
        DateTime FechaFinaliza,
        int TipoPermisoId
    );

    public sealed class PermisoRowDto
    {
        public PermisoKeyDto Key { get; set; }

        public int DiasPermiso { get; set; }
        public TimeSpan? HoraPermiso { get; set; }

        public bool ConGoceSalarial { get; set; }

        public char EstadoCode { get; set; }
        public string EstadoDesc { get; set; } = string.Empty;

        public string TipoPermisoDesc { get; set; } = string.Empty;
        public string NombreCompleto { get; set; } = string.Empty;

        // Accesos rápidos (útiles en Razor)
        public int ColaboradorId => Key.ColaboradorId;
        public long Cedula => Key.Cedula;
        public DateTime FechaSolicitud => Key.FechaSolicitud;
        public DateTime FechaInicio => Key.FechaInicio;
        public DateTime FechaFinaliza => Key.FechaFinaliza;
        public int TipoPermisoId => Key.TipoPermisoId;
    }
}
