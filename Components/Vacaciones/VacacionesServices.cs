using System.Data;
using Microsoft.Data.SqlClient;

namespace RRHHGM.Components.Vacaciones
{
    /// <summary>
    /// Servicio de Vacaciones.
    /// - No modifica el esquema de la BD.
    /// - Valida: días disponibles, feriados (si existe tabla), rango de fechas.
    /// - Calcula días hábiles (L-V). No descuenta sábados ni domingos.
    /// - Maneja Estado en binary(1) soportando ASCII ('P','A','R') y también (0x00/0x01/0x02).
    /// </summary>
    public sealed class VacacionesService
    {
        private readonly string _cs;

        // Cache para detección de tabla de feriados
        private (string schema, string table, string dateColumn)? _feriados;

        public VacacionesService(IConfiguration configuration)
        {
            _cs = configuration.GetConnectionString("DefaultConnection")
                  ?? configuration["ConnectionStrings:DefaultConnection"]
                  ?? throw new InvalidOperationException("No se encontró ConnectionStrings:DefaultConnection");
        }

        // ============================
        // API PÚBLICA
        // ============================

        public async Task<(bool ok, string? error, int saldoDias)> GetSaldoAsync(string username, DateTime fechaCorte)
        {
            try
            {
                await using var con = new SqlConnection(_cs);
                await con.OpenAsync();

                var (uOk, colabId, cedulaUsuario, uErr) = await TryGetColaboradorAsync(con, username);
                if (!uOk) return (false, uErr ?? "No se pudo obtener el colaborador.", 0);

                var ingreso = await GetFechaIngresoAsync(con, colabId, cedulaUsuario);
                var acumulados = CalcularDiasAcumulados(ingreso, fechaCorte.Date);

                // El saldo debe considerar TODAS las vacaciones aprobadas (incluye futuras)
                // y el cálculo se hace en días hábiles.
                var usados = await GetDiasUsadosAprobadosAsync(con, colabId, cedulaUsuario);
                var saldo = Math.Max(0, acumulados - usados);

                return (true, null, saldo);
            }
            catch (Exception ex)
            {
                return (false, ex.Message, 0);
            }
        }

        public async Task<(bool ok, string? error, List<VacacionRowDto> list)> GetMisVacacionesAsync(
            string username,
            DateTime desde,
            DateTime hasta,
            string? estadoFiltro)
        {
            var list = new List<VacacionRowDto>();

            try
            {
                await using var con = new SqlConnection(_cs);
                await con.OpenAsync();

                var (uOk, colabId, cedulaUsuario, uErr) = await TryGetColaboradorAsync(con, username);
                if (!uOk) return (false, uErr ?? "No se pudo obtener el colaborador.", list);

                string sql =
                    "SELECT v.FechaSolicitud, v.fechaInicio, v.FechaFin, v.CantidadDias, v.Estado, v.FechaResolucion, " +
                    "v.Colaborador_idColaborador, v.Colaborador_Persona_Cedula, " +
                    "LTRIM(RTRIM(COALESCE(p.Nombre,'') + ' ' + COALESCE(p.Apellido1,'') + ' ' + COALESCE(p.Apellido2,''))) AS NombreCompleto " +
                    "FROM rrhh.vacaciones v " +
                    "LEFT JOIN rrhh.persona p ON p.Cedula = v.Colaborador_Persona_Cedula " +
                    "WHERE v.Colaborador_idColaborador = @colabId AND v.Colaborador_Persona_Cedula = @cedula " +
                    "AND v.FechaSolicitud >= @desde AND v.FechaSolicitud < @hastaEx " +
                    "AND (@estado IS NULL OR v.Estado = @estado) " +
                    "ORDER BY v.FechaSolicitud DESC;";

                await using var cmd = new SqlCommand(sql, con);
                cmd.Parameters.AddWithValue("@colabId", colabId);
                cmd.Parameters.AddWithValue("@cedula", cedulaUsuario);
                cmd.Parameters.AddWithValue("@desde", desde.Date);
                cmd.Parameters.AddWithValue("@hastaEx", hasta.Date.AddDays(1));

                var est = NormalizeEstadoFiltro(estadoFiltro);
                if (est is null) cmd.Parameters.Add("@estado", SqlDbType.Binary, 1).Value = DBNull.Value;
                else cmd.Parameters.Add("@estado", SqlDbType.Binary, 1).Value = CharToBinary1(est.Value);

                await using var rd = await cmd.ExecuteReaderAsync();
                while (await rd.ReadAsync())
                {
                    list.Add(MapVacacionRow(rd));
                }

                return (true, null, list);
            }
            catch (Exception ex)
            {
                return (false, ex.Message, list);
            }
        }

        public async Task<(bool ok, string? error, List<VacacionRowDto> list)> GetVacacionesAdminAsync(
            DateTime desde,
            DateTime hasta,
            string? estadoFiltro)
        {
            var list = new List<VacacionRowDto>();

            try
            {
                await using var con = new SqlConnection(_cs);
                await con.OpenAsync();

                string sql =
                    "SELECT v.FechaSolicitud, v.fechaInicio, v.FechaFin, v.CantidadDias, v.Estado, v.FechaResolucion, " +
                    "v.Colaborador_idColaborador, v.Colaborador_Persona_Cedula, " +
                    "LTRIM(RTRIM(COALESCE(p.Nombre,'') + ' ' + COALESCE(p.Apellido1,'') + ' ' + COALESCE(p.Apellido2,''))) AS NombreCompleto " +
                    "FROM rrhh.vacaciones v " +
                    "LEFT JOIN rrhh.persona p ON p.Cedula = v.Colaborador_Persona_Cedula " +
                    "WHERE v.FechaSolicitud >= @desde AND v.FechaSolicitud < @hastaEx " +
                    "AND (@estado IS NULL OR v.Estado = @estado) " +
                    "ORDER BY v.FechaSolicitud DESC;";

                await using var cmd = new SqlCommand(sql, con);
                cmd.Parameters.AddWithValue("@desde", desde.Date);
                cmd.Parameters.AddWithValue("@hastaEx", hasta.Date.AddDays(1));

                var est = NormalizeEstadoFiltro(estadoFiltro);
                if (est is null) cmd.Parameters.Add("@estado", SqlDbType.Binary, 1).Value = DBNull.Value;
                else cmd.Parameters.Add("@estado", SqlDbType.Binary, 1).Value = CharToBinary1(est.Value);

                await using var rd = await cmd.ExecuteReaderAsync();
                while (await rd.ReadAsync())
                {
                    list.Add(MapVacacionRow(rd));
                }

                return (true, null, list);
            }
            catch (Exception ex)
            {
                return (false, ex.Message, list);
            }
        }

        /// <summary>
        /// Crea solicitud de vacaciones:
        /// - Rechaza si fechaFin < fechaInicio.
        /// - Rechaza si cae en feriado (si existe tabla de feriados).
        /// - Rechaza si no hay días disponibles.
        /// - Calcula y guarda CantidadDias como días hábiles (L-V).
        /// </summary>
        public async Task<(bool ok, string? error)> CrearSolicitudAsync(
            string username,
            DateTime fechaInicio,
            DateTime fechaFin)
        {
            try
            {
                fechaInicio = fechaInicio.Date;
                fechaFin = fechaFin.Date;

                if (fechaFin < fechaInicio)
                    return (false, "La fecha fin no puede ser menor a la fecha inicio.");

                var cantidadHabiles = ContarDiasHabiles(fechaInicio, fechaFin);
                if (cantidadHabiles <= 0)
                    return (false, "Las fechas seleccionadas no contienen días hábiles (Lunes a Viernes).");

                await using var con = new SqlConnection(_cs);
                await con.OpenAsync();

                var (uOk, colabId, cedulaUsuario, uErr) = await TryGetColaboradorAsync(con, username);
                if (!uOk) return (false, uErr ?? "No se pudo obtener el colaborador.");

                // Validación de feriados (si hay tabla disponible)
                var tieneFeriado = await RangoIncluyeFeriadoAsync(con, fechaInicio, fechaFin);
                if (tieneFeriado)
                    return (false, "No se pueden solicitar vacaciones en días feriados.");

                // Validación de saldo (se descuentan días hábiles)
                var ingreso = await GetFechaIngresoAsync(con, colabId, cedulaUsuario);
                var acumulados = CalcularDiasAcumulados(ingreso, fechaInicio);

                // Se consideran TODAS las vacaciones aprobadas para reservar el saldo.
                var usados = await GetDiasUsadosAprobadosAsync(con, colabId, cedulaUsuario);
                var saldo = Math.Max(0, acumulados - usados);

                if (saldo < cantidadHabiles)
                    return (false, $"El colaborador no tiene días disponibles. Saldo: {saldo}, solicitados: {cantidadHabiles}.");

                // PK actual de la tabla: PK_vacaciones_fechaInicio (solo fechaInicio)
                // Si alguien ya tiene esa misma fechaInicio, el INSERT fallará.
                // Se valida antes para mostrar un mensaje claro.
                if (await ExisteSolicitudConFechaInicioAsync(con, fechaInicio))
                    return (false, $"Ya existe una solicitud de vacaciones con la fecha de inicio {fechaInicio:dd/MM/yyyy}.");

                // Insert
                string ins =
                    "INSERT INTO rrhh.vacaciones " +
                    "(fechaInicio, FechaFin, CantidadDias, Estado, FechaSolicitud, FechaResolucion, Colaborador_idColaborador, Colaborador_Persona_Cedula) " +
                    "VALUES (@ini, @fin, @cant, @estado, @sol, @res, @colabId, @cedula);";

                await using var cmd = new SqlCommand(ins, con);
                cmd.Parameters.AddWithValue("@ini", fechaInicio);
                cmd.Parameters.AddWithValue("@fin", fechaFin);
                cmd.Parameters.AddWithValue("@cant", cantidadHabiles);
                cmd.Parameters.Add("@estado", SqlDbType.Binary, 1).Value = CharToBinary1('P'); // Pendiente
                cmd.Parameters.AddWithValue("@sol", DateTime.Now);
                // datetime2 NOT NULL: se guarda un valor (pendiente)
                cmd.Parameters.AddWithValue("@res", DateTime.Now);
                cmd.Parameters.AddWithValue("@colabId", colabId);
                cmd.Parameters.AddWithValue("@cedula", cedulaUsuario);

                await cmd.ExecuteNonQueryAsync();

                await TryInsertNotificacionAsync(con, colabId, cedulaUsuario, "Solicitud de vacaciones enviada.");
                return (true, null);
            }
            catch (Exception ex)
            {
                return (false, ex.Message);
            }
        }

        public Task<(bool ok, string? error)> AprobarAsync(VacacionKeyDto key) => CambiarEstadoAsync(key, 'A');
        public Task<(bool ok, string? error)> RechazarAsync(VacacionKeyDto key) => CambiarEstadoAsync(key, 'R');

        // ============================
        // LÓGICA INTERNA
        // ============================

        private async Task<(bool ok, string? error)> CambiarEstadoAsync(VacacionKeyDto key, char nuevoEstado)
        {
            try
            {
                await using var con = new SqlConnection(_cs);
                await con.OpenAsync();

                // Si se aprueba, se recalcula CantidadDias como días hábiles para evitar datos viejos mal contados.
                int? cantidadHabiles = null;
                if (nuevoEstado == 'A')
                {
                    const string q =
                        "SELECT TOP 1 fechaInicio, FechaFin " +
                        "FROM rrhh.vacaciones " +
                        "WHERE fechaInicio = @ini AND Colaborador_idColaborador = @colabId AND Colaborador_Persona_Cedula = @cedula;";

                    await using var qc = new SqlCommand(q, con);
                    qc.Parameters.AddWithValue("@ini", key.FechaInicio.Date);
                    qc.Parameters.AddWithValue("@colabId", key.ColaboradorId);
                    qc.Parameters.AddWithValue("@cedula", key.Cedula);

                    await using var rd = await qc.ExecuteReaderAsync();
                    if (await rd.ReadAsync())
                    {
                        var ini = rd.GetDateTime(0).Date;
                        var fin = rd.GetDateTime(1).Date;
                        cantidadHabiles = Math.Max(0, ContarDiasHabiles(ini, fin));
                    }
                }

                string up =
                    "UPDATE rrhh.vacaciones SET Estado = @estado, FechaResolucion = @res" +
                    (cantidadHabiles.HasValue ? ", CantidadDias = @cant" : "") +
                    " WHERE fechaInicio = @ini AND Colaborador_idColaborador = @colabId AND Colaborador_Persona_Cedula = @cedula;";

                await using var cmd = new SqlCommand(up, con);
                cmd.Parameters.Add("@estado", SqlDbType.Binary, 1).Value = CharToBinary1(nuevoEstado);
                cmd.Parameters.AddWithValue("@res", DateTime.Now);
                if (cantidadHabiles.HasValue) cmd.Parameters.AddWithValue("@cant", cantidadHabiles.Value);

                cmd.Parameters.AddWithValue("@ini", key.FechaInicio.Date);
                cmd.Parameters.AddWithValue("@colabId", key.ColaboradorId);
                cmd.Parameters.AddWithValue("@cedula", key.Cedula);

                var rows = await cmd.ExecuteNonQueryAsync();
                if (rows <= 0) return (false, "No se encontró la solicitud para actualizar.");

                await TryInsertNotificacionAsync(con, key.ColaboradorId, key.Cedula,
                    nuevoEstado == 'A' ? "Vacaciones aprobadas." : "Vacaciones rechazadas.");

                return (true, null);
            }
            catch (Exception ex)
            {
                return (false, ex.Message);
            }
        }

        private async Task<DateTime> GetFechaIngresoAsync(SqlConnection con, int colabId, long cedula)
        {
            string sql =
                "SELECT TOP 1 FechaIngreso FROM rrhh.colaborador " +
                "WHERE idColaborador = @id AND Persona_Cedula1 = @cedula;";

            await using var cmd = new SqlCommand(sql, con);
            cmd.Parameters.AddWithValue("@id", colabId);
            cmd.Parameters.AddWithValue("@cedula", cedula);

            var obj = await cmd.ExecuteScalarAsync();
            if (obj is null || obj is DBNull)
                return DateTime.Today;

            return Convert.ToDateTime(obj).Date;
        }

        private static int CalcularDiasAcumulados(DateTime fechaIngreso, DateTime fechaCorte)
        {
            // Regla simple para el TFG:
            // - Se acumula 1.25 días por mes trabajado (≈ 15 días por año).
            // - Se redondea hacia abajo.
            // - Si es recién ingresado (<1 mes), acumula 0.
            var months = (fechaCorte.Year - fechaIngreso.Year) * 12 + (fechaCorte.Month - fechaIngreso.Month);
            if (fechaCorte.Day < fechaIngreso.Day) months--;

            months = Math.Max(0, months);
            var acumulado = months * 1.25m;
            return (int)Math.Floor(acumulado);
        }

        private async Task<int> GetDiasUsadosAprobadosAsync(SqlConnection con, int colabId, long cedula)
        {
            // Se recalcula en C# usando (fechaInicio..FechaFin) para no contar sábados/domingos
            // aunque CantidadDias en BD tenga valores antiguos.

            var rangos = new List<(DateTime ini, DateTime fin)>();

            const string sql =
                "SELECT fechaInicio, FechaFin " +
                "FROM rrhh.vacaciones " +
                "WHERE Colaborador_idColaborador = @id AND Colaborador_Persona_Cedula = @cedula " +
                "AND (Estado = @estadoA OR Estado = 0x01);";

            await using (var cmd = new SqlCommand(sql, con))
            {
                cmd.Parameters.AddWithValue("@id", colabId);
                cmd.Parameters.AddWithValue("@cedula", cedula);
                cmd.Parameters.Add("@estadoA", SqlDbType.Binary, 1).Value = CharToBinary1('A');

                await using var rd = await cmd.ExecuteReaderAsync();
                while (await rd.ReadAsync())
                {
                    var ini = rd.GetDateTime(0).Date;
                    var fin = rd.GetDateTime(1).Date;
                    rangos.Add((ini, fin));
                }
            }

            var total = 0;
            foreach (var (ini, fin) in rangos)
                total += ContarDiasHabiles(ini, fin);

            return total;
        }

        private async Task<bool> ExisteSolicitudConFechaInicioAsync(SqlConnection con, DateTime fechaInicio)
        {
            const string sql = "SELECT TOP 1 1 FROM rrhh.vacaciones WHERE fechaInicio = @ini;";
            await using var cmd = new SqlCommand(sql, con);
            cmd.Parameters.AddWithValue("@ini", fechaInicio.Date);
            return await cmd.ExecuteScalarAsync() is not null;
        }

        private async Task<bool> RangoIncluyeFeriadoAsync(SqlConnection con, DateTime ini, DateTime fin)
        {
            var fer = await DetectarFeriadosAsync(con);
            if (fer is null) return false;

            var (schema, table, col) = fer.Value;

            string sql =
                $"SELECT COUNT(1) FROM {Quote(schema)}.{Quote(table)} " +
                $"WHERE {Quote(col)} >= @ini AND {Quote(col)} <= @fin;";

            await using var cmd = new SqlCommand(sql, con);
            cmd.Parameters.AddWithValue("@ini", ini.Date);
            cmd.Parameters.AddWithValue("@fin", fin.Date);

            var obj = await cmd.ExecuteScalarAsync();
            return Convert.ToInt32(obj) > 0;
        }

        private async Task<(string schema, string table, string dateColumn)?> DetectarFeriadosAsync(SqlConnection con)
        {
            if (_feriados.HasValue) return _feriados;

            string findTables =
                "SELECT TABLE_SCHEMA, TABLE_NAME " +
                "FROM INFORMATION_SCHEMA.TABLES " +
                "WHERE TABLE_TYPE='BASE TABLE' " +
                "AND (TABLE_SCHEMA IN ('rrhh','dbo')) " +
                "AND (TABLE_NAME LIKE '%feriado%' OR TABLE_NAME LIKE '%feriados%');";

            var candidates = new List<(string schema, string table)>();
            await using (var cmd = new SqlCommand(findTables, con))
            await using (var rd = await cmd.ExecuteReaderAsync())
            {
                while (await rd.ReadAsync())
                {
                    candidates.Add((rd.GetString(0), rd.GetString(1)));
                }
            }

            if (candidates.Count == 0) return null;

            foreach (var c in candidates)
            {
                string findCol =
                    "SELECT TOP 1 COLUMN_NAME, DATA_TYPE " +
                    "FROM INFORMATION_SCHEMA.COLUMNS " +
                    "WHERE TABLE_SCHEMA=@s AND TABLE_NAME=@t " +
                    "AND DATA_TYPE IN ('date','datetime','datetime2','smalldatetime') " +
                    "ORDER BY ORDINAL_POSITION;";

                await using var cmd2 = new SqlCommand(findCol, con);
                cmd2.Parameters.AddWithValue("@s", c.schema);
                cmd2.Parameters.AddWithValue("@t", c.table);

                await using var rd2 = await cmd2.ExecuteReaderAsync();
                if (await rd2.ReadAsync())
                {
                    var col = rd2.GetString(0);
                    _feriados = (c.schema, c.table, col);
                    return _feriados;
                }
            }

            return null;
        }

        private static string Quote(string name) => $"[{name.Replace("]", "]]")}]";

        private static char? NormalizeEstadoFiltro(string? estadoFiltro)
        {
            if (string.IsNullOrWhiteSpace(estadoFiltro)) return null;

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

        private static string EstadoToText(char c) => c switch
        {
            'P' => "Pendiente",
            'A' => "Aprobado",
            'R' => "Rechazado",
            '\0' => "Desconocido",
            _ => "Desconocido"
        };

        private static int ContarDiasHabiles(DateTime ini, DateTime fin)
        {
            ini = ini.Date;
            fin = fin.Date;

            if (fin < ini) return 0;

            var count = 0;
            for (var d = ini; d <= fin; d = d.AddDays(1))
            {
                if (d.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday)
                    continue;

                count++;
            }

            return count;
        }

        private static VacacionRowDto MapVacacionRow(SqlDataReader rd)
        {
            var fechaSolicitud = Convert.ToDateTime(rd.GetValue(0));
            var ini = rd.GetDateTime(1).Date;
            var fin = rd.GetDateTime(2).Date;

            // Se recalcula para que la UI muestre días hábiles aunque la BD tenga un CantidadDias viejo.
            var cantHabiles = ContarDiasHabiles(ini, fin);

            var estadoChar = Binary1ToChar(rd.IsDBNull(4) ? null : (byte[])rd.GetValue(4));
            if (estadoChar == '\0' && !rd.IsDBNull(4))
            {
                var b = ((byte[])rd.GetValue(4))[0];
                estadoChar = b switch { 0 => 'P', 1 => 'A', 2 => 'R', _ => '\0' };
            }

            var fechaResol = Convert.ToDateTime(rd.GetValue(5));
            var colabId = rd.GetInt32(6);
            var cedula = Convert.ToInt64(rd.GetValue(7));
            var nombre = rd.IsDBNull(8) ? string.Empty : rd.GetString(8);

            var key = new VacacionKeyDto(ini, colabId, cedula);

            return new VacacionRowDto
            {
                Key = key,
                FechaSolicitud = fechaSolicitud,
                FechaInicio = ini,
                FechaFin = fin,
                CantidadDias = cantHabiles,
                EstadoCode = estadoChar,
                EstadoDesc = EstadoToText(estadoChar),
                FechaResolucion = fechaResol,
                NombreCompleto = nombre
            };
        }

        private static async Task TryInsertNotificacionAsync(SqlConnection con, int colabId, long cedula, string dato)
        {
            try
            {
                string sql =
                    "INSERT INTO rrhh.notificaciones " +
                    "(FechaNotificacion, DatoNotificacion, Leida, Colaborador_idColaborador, Colaborador_Persona_Cedula1) " +
                    "VALUES (@f, @d, @l, @id, @c);";

                await using var cmd = new SqlCommand(sql, con);
                cmd.Parameters.AddWithValue("@f", DateTime.Today);
                cmd.Parameters.AddWithValue("@d", dato);
                cmd.Parameters.Add("@l", SqlDbType.Binary, 1).Value = CharToBinary1('N');
                cmd.Parameters.AddWithValue("@id", colabId);
                cmd.Parameters.AddWithValue("@c", cedula);

                await cmd.ExecuteNonQueryAsync();
            }
            catch
            {
                // La notificación es opcional.
            }
        }

        private static async Task<(bool ok, int colabId, long cedula, string? error)> TryGetColaboradorAsync(SqlConnection con, string username)
        {
            string sql =
                "SELECT u.Colaborador_idColaborador1, u.Colaborador_Persona_Cedula1 " +
                "FROM rrhh.usuario u WHERE u.NombreUsuario = @u;";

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
    }

    // ============================
    // DTOs
    // ============================

    public readonly record struct VacacionKeyDto(DateTime FechaInicio, int ColaboradorId, long Cedula);

    public sealed class VacacionRowDto
    {
        public VacacionKeyDto Key { get; set; }

        public DateTime FechaSolicitud { get; set; }
        public DateTime FechaInicio { get; set; }
        public DateTime FechaFin { get; set; }
        public int CantidadDias { get; set; }

        public char EstadoCode { get; set; }
        public string EstadoDesc { get; set; } = string.Empty;

        public DateTime FechaResolucion { get; set; }

        public string NombreCompleto { get; set; } = string.Empty;

        public int ColaboradorId => Key.ColaboradorId;
        public long Cedula => Key.Cedula;
    }
}
