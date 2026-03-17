using System.Data;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;

namespace RRHHGM.Components.Vacaciones
{
    /// <summary>
    /// Servicio de Vacaciones.
    /// - Calcula saldo acumulado en base a FechaIngreso (regla simple).
    /// - Descuenta cuando la solicitud pasa a Aprobado (suma aprobados).
    /// - No permite traslapes (fechas repetidas / rangos que se empalman) en solicitudes activas.
    /// - Valida feriados si existe una tabla de feriados.
    /// </summary>
    public sealed class VacacionesService
    {
        private readonly string _connectionString;
        private (string schema, string table, string dateColumn)? _feriados;

        // Estados soportados en rrhh.vacaciones.Estado (binary(1))
        // Algunas cargas antiguas usan ASCII: 'P','A','R' => 0x50,0x41,0x52
        // También se soporta 0x00/0x01/0x02.
        private static readonly byte[] EstadoP_Char = CharToBinary1('P');
        private static readonly byte[] EstadoA_Char = CharToBinary1('A');
        private static readonly byte[] EstadoR_Char = CharToBinary1('R');

        public VacacionesService(IConfiguration config)
        {
            _connectionString = config.GetConnectionString("DefaultConnection")
                ?? throw new InvalidOperationException("No se encontró la cadena de conexión 'DefaultConnection'.");
        }

        // ============================
        // API usada por las páginas
        // ============================

        public async Task<int> GetSaldoAsync(string username)
        {
            await using var con = new SqlConnection(_connectionString);
            await con.OpenAsync();

            var (ok, colabId, cedula, error) = await TryGetColaboradorAsync(con, username);
            if (!ok) throw new InvalidOperationException(error);

            return await GetSaldoAsync(con, colabId, cedula, DateTime.Today);
        }

        // Overload para las páginas (.razor): devuelve (ok, error, saldo) y evita lanzar excepciones.
        public async Task<(bool ok, string? error, int saldo)> GetSaldoAsync(string username, DateTime fechaReferencia)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(username))
                    return (false, "Debe iniciar sesión.", 0);

                await using var con = new SqlConnection(_connectionString);
                await con.OpenAsync();

                var (ok, colabId, cedula, err) = await TryGetColaboradorAsync(con, username);
                if (!ok)
                    return (false, err, 0);

                var saldo = await GetSaldoAsync(con, colabId, cedula, fechaReferencia.Date);
                return (true, null, saldo);
            }
            catch (Exception ex)
            {
                return (false, ex.Message, 0);
            }
        }

        public async Task<(bool ok, string? error)> CrearSolicitudAsync(string username, DateTime fechaInicio, DateTime fechaFin)
        {
            fechaInicio = fechaInicio.Date;
            fechaFin = fechaFin.Date;

            if (fechaFin < fechaInicio)
                return (false, "La fecha fin no puede ser menor a la fecha inicio.");

            await using var con = new SqlConnection(_connectionString);
            await con.OpenAsync();

            var (ok, colabId, cedula, error) = await TryGetColaboradorAsync(con, username);
            if (!ok) return (false, error);

            // solo 1 solicitud Pendiente por colaborador.
            // Debe esperar Aprobación/Rechazo para poder solicitar nuevamente.
            if (await ExisteSolicitudPendienteAsync(con, colabId, cedula))
                return (false, "Ya existe una solicitud de vacaciones pendiente. Debe esperar la resolución para poder solicitar nuevamente.");

            if (fechaInicio <= DateTime.Today)
                return (false, "No se pueden solicitar vacaciones para días que ya pasaron.");
            if (fechaFin < DateTime.Today)
                return (false, "No se pueden solicitar vacaciones para días que ya pasaron.");

            //validación de rango 
            if (fechaFin < fechaInicio)
                return (false, "La fecha finaliza no puede ser menor que la fecha inicio.");
            // 1) Validación de feriados 
            if (await RangoIncluyeFeriadoAsync(con, fechaInicio, fechaFin))
                return (false, "No se pueden solicitar vacaciones en días feriados (según la tabla de feriados).");

            if (await ExisteIncapacidadActivaTraslapadaAsync(con, colabId, cedula, fechaInicio, fechaFin))
                return (false, "No se pueden solicitar vacaciones porque existe una incapacidad en ese mismo período.");

            // 2) Días a descontar: solo lunes a viernes
            var cantidad = ContarDiasHabiles(fechaInicio, fechaFin);
            if (cantidad <= 0)
                return (false, "El rango seleccionado no contiene días hábiles (lunes a viernes).");

            // 3) No permitir reintentar exactamente el mismo rango si ya existe en BD.
            // La PK real de rrhh.vacaciones es (fechaInicio, FechaFin, Colaborador_idColaborador, Colaborador_Persona_Cedula).
            // Si se vuelve a intentar exactamente el mismo rango, SQL lanza PK duplicada; aquí devolvemos un mensaje claro.
            if (await ExisteSolicitudExactaAsync(con, colabId, cedula, fechaInicio, fechaFin))
                return (false, "Ya existe una solicitud de vacaciones registrada exactamente para ese rango de fechas.");

            // 3) No permitir traslapes con solicitudes activas (Pendiente o Aprobado)
            if (await ExisteTraslapeActivoAsync(con, colabId, cedula, fechaInicio, fechaFin))
                return (false, "Ya existe una solicitud de vacaciones activa que se traslapa con esas fechas.");

            // 3.1) Bloqueo: no permitir crear otra solicitud si existe alguna PENDIENTE.
            // (según tu requerimiento: hasta que notifiquen la resolución no se pueden pedir más.)
            if (await TieneSolicitudPendienteAsync(con, colabId, cedula))
                return (false, "Ya existe una solicitud de vacaciones pendiente. Espere a que sea aprobada o rechazada para solicitar nuevamente.");

            // 4) Validación de saldo
            // IMPORTANTE: el saldo NO debe "proyectar" meses futuros solo porque las vacaciones
            // sean para una fecha posterior. Se calcula con corte HOY.
            var fechaCorteSaldo = DateTime.Today;
            var saldoEnCorte = await GetSaldoAsync(con, colabId, cedula, fechaCorteSaldo);

            // Para evitar que un colaborador meta 10 solicitudes pendientes y luego se aprueben todas,
            // se valida contra días PENDIENTES (los aprobados ya están descontados dentro de saldoEnCorte).
            var pendientes = await GetDiasPendientesAsync(con, colabId, cedula, fechaCorteSaldo);
            var disponiblesParaSolicitar = Math.Max(0, saldoEnCorte - pendientes);

            if (disponiblesParaSolicitar < cantidad)
            {
                return (false, $"El colaborador no tiene días disponibles. Disponibles: {disponiblesParaSolicitar}, solicitados: {cantidad}.");
            }

            // 5) Insert (Pendiente)
            const string ins =
                "INSERT INTO rrhh.vacaciones " +
                "(fechaInicio, FechaFin, CantidadDias, Estado, FechaSolicitud, FechaResolucion, Colaborador_idColaborador, Colaborador_Persona_Cedula) " +
                "VALUES (@ini, @fin, @cant, @estado, @sol, @res, @colabId, @cedula);";

            await using (var cmd = new SqlCommand(ins, con))
            {
                cmd.Parameters.AddWithValue("@ini", fechaInicio);
                cmd.Parameters.AddWithValue("@fin", fechaFin);
                cmd.Parameters.AddWithValue("@cant", cantidad);

                // Se guarda como 'P' por compatibilidad.
                cmd.Parameters.Add("@estado", SqlDbType.Binary, 1).Value = EstadoP_Char;

                // NOTA: en este esquema FechaResolucion NO permite NULL.
                // Para solicitudes Pendientes se guarda igual a la FechaSolicitud;
                // al aprobar/rechazar se actualiza con la fecha real de resolución.
                var now = DateTime.Now;
                cmd.Parameters.AddWithValue("@sol", now);
                cmd.Parameters.AddWithValue("@res", now);

                cmd.Parameters.AddWithValue("@colabId", colabId);
                cmd.Parameters.AddWithValue("@cedula", cedula);

                await cmd.ExecuteNonQueryAsync();
            }

            await TryInsertNotificacionAsync(con, colabId, cedula,
                $"Solicitud de vacaciones enviada: {fechaInicio:dd/MM/yyyy} a {fechaFin:dd/MM/yyyy} ({cantidad} días hábiles).");

            return (true, null);
        }

        public async Task<(bool Ok, string? Error, List<VacacionRowDto> List)> GetMisVacacionesAsync(
            string username,
            DateTime desde,
            DateTime hasta,
            string? estadoFiltro)
        {
            try
            {
                desde = desde.Date;
                hasta = hasta.Date;

                if (string.IsNullOrWhiteSpace(username))
                    return (false, "Debe iniciar sesión.", new List<VacacionRowDto>());

                if (hasta < desde)
                    return (false, "La fecha 'Hasta' no puede ser menor a la fecha 'Desde'.", new List<VacacionRowDto>());

                await using var con = new SqlConnection(_connectionString);
                await con.OpenAsync();

                var (ok, colabId, cedula, error) = await TryGetColaboradorAsync(con, username);
                if (!ok)
                    return (false, error, new List<VacacionRowDto>());

                var filtro = NormalizeEstadoFiltro(estadoFiltro);

                var whereEstado = string.Empty;
                if (filtro.HasValue)
                {
                    whereEstado = filtro.Value switch
                    {
                        'A' => " AND (v.Estado = @estadoA OR v.Estado = 0x01)",
                        'P' => " AND (v.Estado = @estadoP OR v.Estado = 0x00)",
                        'R' => " AND (v.Estado = @estadoR OR v.Estado = 0x02)",
                        _ => string.Empty
                    };
                }

                string sql =
                    "SELECT " +
                    "  v.FechaSolicitud, v.fechaInicio, v.FechaFin, v.CantidadDias, v.Estado, " +
                    "  COALESCE(v.FechaResolucion, '19000101') AS FechaResolucion, " +
                    "  v.Colaborador_idColaborador, v.Colaborador_Persona_Cedula, " +
                    "  '' AS NombreCompleto " +
                    "FROM rrhh.vacaciones v " +
                    "WHERE v.Colaborador_idColaborador = @id AND v.Colaborador_Persona_Cedula = @cedula " +
                    "  AND v.fechaInicio >= @desde AND v.fechaInicio <= @hasta " +
                    whereEstado +
                    "ORDER BY v.FechaSolicitud DESC;";

                var list = new List<VacacionRowDto>();
                await using var cmd = new SqlCommand(sql, con);
                cmd.Parameters.AddWithValue("@id", colabId);
                cmd.Parameters.AddWithValue("@cedula", cedula);
                cmd.Parameters.AddWithValue("@desde", desde);
                cmd.Parameters.AddWithValue("@hasta", hasta);
                cmd.Parameters.Add("@estadoP", SqlDbType.Binary, 1).Value = EstadoP_Char;
                cmd.Parameters.Add("@estadoA", SqlDbType.Binary, 1).Value = EstadoA_Char;
                cmd.Parameters.Add("@estadoR", SqlDbType.Binary, 1).Value = EstadoR_Char;

                await using var rd = await cmd.ExecuteReaderAsync();
                while (await rd.ReadAsync())
                    list.Add(MapVacacionRow(rd));

                return (true, null, list);
            }
            catch (Exception ex)
            {
                return (false, ex.Message, new List<VacacionRowDto>());
            }
        }

        public async Task<(bool Ok, string? Error, List<VacacionRowDto> List)> GetVacacionesAdminAsync(
            DateTime desde,
            DateTime hasta,
            string? estadoFiltro)
        {
            try
            {
                desde = desde.Date;
                hasta = hasta.Date;

                if (hasta < desde)
                    return (false, "La fecha 'Hasta' no puede ser menor a la fecha 'Desde'.", new List<VacacionRowDto>());

                await using var con = new SqlConnection(_connectionString);
                await con.OpenAsync();

                var filtro = NormalizeEstadoFiltro(estadoFiltro);

                var whereEstado = string.Empty;
                if (filtro.HasValue)
                {
                    whereEstado = filtro.Value switch
                    {
                        'A' => " AND (v.Estado = @estadoA OR v.Estado = 0x01)",
                        'P' => " AND (v.Estado = @estadoP OR v.Estado = 0x00)",
                        'R' => " AND (v.Estado = @estadoR OR v.Estado = 0x02)",
                        _ => string.Empty
                    };
                }

                string sql =
                    "SELECT " +
                    "  v.FechaSolicitud, v.fechaInicio, v.FechaFin, v.CantidadDias, v.Estado, " +
                    "  COALESCE(v.FechaResolucion, '19000101') AS FechaResolucion, " +
                    "  v.Colaborador_idColaborador, v.Colaborador_Persona_Cedula, " +
                    "  (p.Nombre + ' ' + p.Apellido1 + ' ' + p.Apellido2) AS NombreCompleto " +
                    "FROM rrhh.vacaciones v " +
                    "LEFT JOIN rrhh.colaborador c ON c.idColaborador = v.Colaborador_idColaborador AND c.Persona_Cedula1 = v.Colaborador_Persona_Cedula " +
                    "LEFT JOIN rrhh.persona p ON p.Cedula = c.Persona_Cedula1 " +
                    "WHERE v.fechaInicio >= @desde AND v.fechaInicio <= @hasta " +
                    whereEstado +
                    "ORDER BY v.FechaSolicitud DESC;";

                var list = new List<VacacionRowDto>();
                await using var cmd = new SqlCommand(sql, con);
                cmd.Parameters.AddWithValue("@desde", desde);
                cmd.Parameters.AddWithValue("@hasta", hasta);
                cmd.Parameters.Add("@estadoP", SqlDbType.Binary, 1).Value = EstadoP_Char;
                cmd.Parameters.Add("@estadoA", SqlDbType.Binary, 1).Value = EstadoA_Char;
                cmd.Parameters.Add("@estadoR", SqlDbType.Binary, 1).Value = EstadoR_Char;

                await using var rd = await cmd.ExecuteReaderAsync();
                while (await rd.ReadAsync())
                    list.Add(MapVacacionRow(rd));

                return (true, null, list);
            }
            catch (Exception ex)
            {
                return (false, ex.Message, new List<VacacionRowDto>());
            }
        }

        public async Task<(bool ok, string? error)> AprobarAsync(VacacionKeyDto key)
        {
            await using var con = new SqlConnection(_connectionString);
            await con.OpenAsync();

            // Serializa la aprobación para evitar que se aprueben múltiples solicitudes y el saldo quede negativo.
            await using var tx = con.BeginTransaction(IsolationLevel.Serializable);

            try
            {
                var solicitud = await GetSolicitudMasRecienteAsync(con, tx, key);
                if (solicitud is null)
                    return (false, "No se encontró la solicitud a aprobar.");

                var (fechaFin, cantidad, estadoActual) = await GetDetalleSolicitudAsync(con, tx, key, solicitud.Value);

                if (!EsPendiente(estadoActual))
                    return (false, "Solo se pueden aprobar solicitudes en estado Pendiente.");

                // Bloquea si se traslapa con OTRA solicitud aprobada (seguridad extra)
                if (await ExisteTraslapeAprobadoAsync(con, tx, key, solicitud.Value, key.FechaInicio.Date, fechaFin))
                    return (false, "No se puede aprobar: la solicitud se traslapa con otras vacaciones aprobadas.");

                if (await ExisteIncapacidadActivaTraslapadaAsync(con, tx, key.ColaboradorId, key.Cedula, key.FechaInicio.Date, fechaFin))
                    return (false, "No se puede aprobar la solicitud porque existe una incapacidad en ese mismo período.");

                // Revalida saldo con corte al día de hoy.
                // No se deben proyectar meses futuros solo porque la vacación es para una fecha posterior.
                var saldoActual = await GetSaldoAsync(con, tx, key.ColaboradorId, key.Cedula, DateTime.Today);

                if (saldoActual < cantidad)
                    return (false, "No hay saldo suficiente para aprobar esta solicitud con el saldo actual del colaborador.");

                string upd =
                    "UPDATE rrhh.vacaciones " +
                    "SET Estado = @a, FechaResolucion = @res " +
                    "WHERE Colaborador_idColaborador = @id AND Colaborador_Persona_Cedula = @cedula " +
                    "AND fechaInicio = @ini AND FechaSolicitud = @sol;";

                await using (var cmd = new SqlCommand(upd, con, tx))
                {
                    cmd.Parameters.Add("@a", SqlDbType.Binary, 1).Value = EstadoA_Char;
                    cmd.Parameters.AddWithValue("@res", DateTime.Now);
                    cmd.Parameters.AddWithValue("@id", key.ColaboradorId);
                    cmd.Parameters.AddWithValue("@cedula", key.Cedula);
                    cmd.Parameters.AddWithValue("@ini", key.FechaInicio.Date);
                    cmd.Parameters.AddWithValue("@sol", solicitud.Value);

                    var rows = await cmd.ExecuteNonQueryAsync();
                    if (rows <= 0)
                        return (false, "No se pudo aprobar la solicitud (no se encontró el registro exacto).");
                }

                tx.Commit();

                // Notificación fuera de la transacción.
                await TryInsertNotificacionAsync(con, key.ColaboradorId, key.Cedula,
                    $"Solicitud de vacaciones APROBADA: {key.FechaInicio:dd/MM/yyyy} a {fechaFin:dd/MM/yyyy} ({cantidad} días).");

                return (true, null);
            }
            catch (Exception ex)
            {
                try { tx.Rollback(); } catch { /* ignore */ }
                return (false, ex.Message);
            }
        }

        public async Task<(bool ok, string? error)> RechazarAsync(VacacionKeyDto key)
        {
            await using var con = new SqlConnection(_connectionString);
            await con.OpenAsync();

            await using var tx = con.BeginTransaction(IsolationLevel.Serializable);

            try
            {
                var solicitud = await GetSolicitudMasRecienteAsync(con, tx, key);
                if (solicitud is null)
                    return (false, "No se encontró la solicitud a rechazar.");

                string upd =
                    "UPDATE rrhh.vacaciones " +
                    "SET Estado = @r, FechaResolucion = @res " +
                    "WHERE Colaborador_idColaborador = @id AND Colaborador_Persona_Cedula = @cedula " +
                    "AND fechaInicio = @ini AND FechaSolicitud = @sol;";

                await using (var cmd = new SqlCommand(upd, con, tx))
                {
                    cmd.Parameters.Add("@r", SqlDbType.Binary, 1).Value = EstadoR_Char;
                    cmd.Parameters.AddWithValue("@res", DateTime.Now);
                    cmd.Parameters.AddWithValue("@id", key.ColaboradorId);
                    cmd.Parameters.AddWithValue("@cedula", key.Cedula);
                    cmd.Parameters.AddWithValue("@ini", key.FechaInicio.Date);
                    cmd.Parameters.AddWithValue("@sol", solicitud.Value);

                    var rows = await cmd.ExecuteNonQueryAsync();
                    if (rows <= 0)
                        return (false, "No se pudo rechazar la solicitud (no se encontró el registro exacto).");
                }

                tx.Commit();

                await TryInsertNotificacionAsync(con, key.ColaboradorId, key.Cedula,
                    $"Solicitud de vacaciones RECHAZADA: {key.FechaInicio:dd/MM/yyyy}.");

                return (true, null);
            }
            catch (Exception ex)
            {
                try { tx.Rollback(); } catch { /* ignore */ }
                return (false, ex.Message);
            }
        }

        // ============================
        // Cálculo de saldo
        // ============================

        private async Task<int> GetSaldoAsync(SqlConnection con, int colabId, long cedula, DateTime fechaCorte)
        {
            var ingreso = await GetFechaIngresoAsync(con, colabId, cedula);
            var acumulados = CalcularDiasAcumulados(ingreso, fechaCorte);
            var usados = await GetDiasUsadosAprobadosAsync(con, colabId, cedula, fechaCorte);

            return Math.Max(0, acumulados - usados);
        }

        private async Task<int> GetSaldoAsync(SqlConnection con, SqlTransaction tx, int colabId, long cedula, DateTime fechaCorte)
        {
            var ingreso = await GetFechaIngresoAsync(con, tx, colabId, cedula);
            var acumulados = CalcularDiasAcumulados(ingreso, fechaCorte);
            var usados = await GetDiasUsadosAprobadosAsync(con, tx, colabId, cedula, fechaCorte);

            return Math.Max(0, acumulados - usados);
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

        private async Task<DateTime> GetFechaIngresoAsync(SqlConnection con, SqlTransaction tx, int colabId, long cedula)
        {
            string sql =
                "SELECT TOP 1 FechaIngreso FROM rrhh.colaborador " +
                "WHERE idColaborador = @id AND Persona_Cedula1 = @cedula;";

            await using var cmd = new SqlCommand(sql, con, tx);
            cmd.Parameters.AddWithValue("@id", colabId);
            cmd.Parameters.AddWithValue("@cedula", cedula);

            var obj = await cmd.ExecuteScalarAsync();
            if (obj is null || obj is DBNull)
                return DateTime.Today;

            return Convert.ToDateTime(obj).Date;
        }

        private static int CalcularDiasAcumulados(DateTime fechaIngreso, DateTime fechaCorte)
        {
            // REGLA AJUSTADA:
            // - 1 día por cada mes trabajado del AÑO ACTUAL.
            // - No se proyectan meses futuros.
            // - El mes actual sí cuenta.
            // - Si el empleado ingresó después del día 1, el mes de ingreso no cuenta.
            // - Máximo 12 por año.

            fechaIngreso = fechaIngreso.Date;
            fechaCorte = fechaCorte.Date;

            if (fechaCorte < fechaIngreso)
                return 0;

            int primerMesQueCuenta;

            if (fechaIngreso.Year < fechaCorte.Year)
            {
                primerMesQueCuenta = 1;
            }
            else if (fechaIngreso.Year == fechaCorte.Year)
            {
                primerMesQueCuenta = fechaIngreso.Day == 1
                    ? fechaIngreso.Month
                    : fechaIngreso.Month + 1;
            }
            else
            {
                return 0;
            }

            var ultimoMesQueCuenta = fechaCorte.Month;
            var meses = ultimoMesQueCuenta - primerMesQueCuenta + 1;

            if (meses < 0) meses = 0;
            if (meses > 12) meses = 12;
            return meses;
        }

        private static int ContarDiasHabiles(DateTime inicio, DateTime fin)
        {
            inicio = inicio.Date;
            fin = fin.Date;

            var count = 0;
            for (var d = inicio; d <= fin; d = d.AddDays(1))
            {
                if (d.DayOfWeek == DayOfWeek.Saturday || d.DayOfWeek == DayOfWeek.Sunday)
                    continue;

                count++;
            }
            return count;
        }

        private async Task<int> GetDiasUsadosAprobadosAsync(SqlConnection con, int colabId, long cedula, DateTime fechaCorte)
        {
            // IMPORTANTE:
            // El saldo visible y aprobable debe descontar TODAS las vacaciones APROBADAS
            // del mismo año de corte, aunque la fecha de disfrute todavía no haya llegado.
            // Ejemplo: si hoy es marzo y ya aprobaron vacaciones para abril, ese día ya debe
            // restarse del saldo disponible mostrado al colaborador.
            var y0 = new DateTime(fechaCorte.Year, 1, 1);
            var y1 = y0.AddYears(1);

            string sql =
                "SELECT COALESCE(SUM(v.CantidadDias),0) " +
                "FROM rrhh.vacaciones v " +
                "WHERE v.Colaborador_idColaborador = @id AND v.Colaborador_Persona_Cedula = @cedula " +
                "AND v.fechaInicio >= @y0 AND v.fechaInicio < @y1 " +
                "AND (v.Estado = @estadoA OR v.Estado = 0x01);";

            await using var cmd = new SqlCommand(sql, con);
            cmd.Parameters.AddWithValue("@id", colabId);
            cmd.Parameters.AddWithValue("@cedula", cedula);
            cmd.Parameters.AddWithValue("@y0", y0);
            cmd.Parameters.AddWithValue("@y1", y1);
            cmd.Parameters.Add("@estadoA", SqlDbType.Binary, 1).Value = EstadoA_Char;

            var obj = await cmd.ExecuteScalarAsync();
            return Convert.ToInt32(obj);
        }

        private async Task<int> GetDiasUsadosAprobadosAsync(SqlConnection con, SqlTransaction tx, int colabId, long cedula, DateTime fechaCorte)
        {
            var y0 = new DateTime(fechaCorte.Year, 1, 1);
            var y1 = y0.AddYears(1);

            string sql =
                "SELECT COALESCE(SUM(v.CantidadDias),0) " +
                "FROM rrhh.vacaciones v " +
                "WHERE v.Colaborador_idColaborador = @id AND v.Colaborador_Persona_Cedula = @cedula " +
                "AND v.fechaInicio >= @y0 AND v.fechaInicio < @y1 " +
                "AND (v.Estado = @estadoA OR v.Estado = 0x01);";

            await using var cmd = new SqlCommand(sql, con, tx);
            cmd.Parameters.AddWithValue("@id", colabId);
            cmd.Parameters.AddWithValue("@cedula", cedula);
            cmd.Parameters.AddWithValue("@y0", y0);
            cmd.Parameters.AddWithValue("@y1", y1);
            cmd.Parameters.Add("@estadoA", SqlDbType.Binary, 1).Value = EstadoA_Char;

            var obj = await cmd.ExecuteScalarAsync();
            return Convert.ToInt32(obj);
        }

        private async Task<int> GetDiasComprometidosAsync(SqlConnection con, int colabId, long cedula, DateTime hastaFecha)
        {
            // Comprometidos = Pendiente + Aprobado (hasta la fecha)
            string sql =
                "SELECT COALESCE(SUM(CantidadDias),0) " +
                "FROM rrhh.vacaciones " +
                "WHERE Colaborador_idColaborador = @id AND Colaborador_Persona_Cedula = @cedula " +
                "AND fechaInicio <= @hasta " +
                "AND ( (Estado = @estadoP OR Estado = 0x00) OR (Estado = @estadoA OR Estado = 0x01) );";

            await using var cmd = new SqlCommand(sql, con);
            cmd.Parameters.AddWithValue("@id", colabId);
            cmd.Parameters.AddWithValue("@cedula", cedula);
            cmd.Parameters.AddWithValue("@hasta", hastaFecha.Date);
            cmd.Parameters.Add("@estadoP", SqlDbType.Binary, 1).Value = EstadoP_Char;
            cmd.Parameters.Add("@estadoA", SqlDbType.Binary, 1).Value = EstadoA_Char;

            var obj = await cmd.ExecuteScalarAsync();
            return Convert.ToInt32(obj);
        }


        private async Task<int> GetDiasPendientesAsync(SqlConnection con, int colabId, long cedula, DateTime hastaFecha)
        {
            // Pendientes dentro del AÑO de corte (no se acumula entre años).
            var y0 = new DateTime(hastaFecha.Year, 1, 1);
            var y1 = y0.AddYears(1);

            string sql =
                "SELECT COALESCE(SUM(v.CantidadDias),0) " +
                "FROM rrhh.vacaciones v " +
                "WHERE v.Colaborador_idColaborador = @id AND v.Colaborador_Persona_Cedula = @cedula " +
                "AND v.FechaSolicitud >= @y0 AND v.FechaSolicitud < @y1 " +
                "AND (v.Estado = @estadoP OR v.Estado = 0x00);";

            await using var cmd = new SqlCommand(sql, con);
            cmd.Parameters.AddWithValue("@id", colabId);
            cmd.Parameters.AddWithValue("@cedula", cedula);
            cmd.Parameters.AddWithValue("@y0", y0);
            cmd.Parameters.AddWithValue("@y1", y1);
            cmd.Parameters.Add("@estadoP", SqlDbType.Binary, 1).Value = EstadoP_Char;

            var obj = await cmd.ExecuteScalarAsync();
            return Convert.ToInt32(obj);
        }

        // ============================
        // Validaciones de traslape
        // ============================

        private async Task<bool> ExisteTraslapeActivoAsync(SqlConnection con, int colabId, long cedula, DateTime ini, DateTime fin)
        {
            // Traslape: (exist.ini <= fin) AND (exist.fin >= ini)
            // Activo: NO rechazado
            string sql =
                "SELECT TOP 1 1 " +
                "FROM rrhh.vacaciones v " +
                "WHERE v.Colaborador_idColaborador = @id AND v.Colaborador_Persona_Cedula = @cedula " +
                "AND v.fechaInicio <= @fin AND v.FechaFin >= @ini " +
                "AND NOT (v.Estado = @estadoR OR v.Estado = 0x02);";

            await using var cmd = new SqlCommand(sql, con);
            cmd.Parameters.AddWithValue("@id", colabId);
            cmd.Parameters.AddWithValue("@cedula", cedula);
            cmd.Parameters.AddWithValue("@ini", ini.Date);
            cmd.Parameters.AddWithValue("@fin", fin.Date);
            cmd.Parameters.Add("@estadoR", SqlDbType.Binary, 1).Value = EstadoR_Char;

            var obj = await cmd.ExecuteScalarAsync();
            return obj is not null && obj is not DBNull;
        }

        private async Task<bool> ExisteSolicitudExactaAsync(SqlConnection con, int colabId, long cedula, DateTime ini, DateTime fin)
        {
            const string sql = @"
SELECT TOP 1 1
FROM rrhh.vacaciones v
WHERE v.Colaborador_idColaborador = @id
  AND v.Colaborador_Persona_Cedula = @cedula
  AND v.fechaInicio = @ini
  AND v.FechaFin = @fin;";

            await using var cmd = new SqlCommand(sql, con);
            cmd.Parameters.AddWithValue("@id", colabId);
            cmd.Parameters.AddWithValue("@cedula", cedula);
            cmd.Parameters.AddWithValue("@ini", ini.Date);
            cmd.Parameters.AddWithValue("@fin", fin.Date);

            var obj = await cmd.ExecuteScalarAsync();
            return obj is not null && obj is not DBNull;
        }

        private async Task<bool> TieneSolicitudPendienteAsync(SqlConnection con, int colabId, long cedula)
        {
            const string sql = @"
SELECT TOP 1 1
FROM rrhh.vacaciones v
WHERE v.Colaborador_idColaborador = @id
  AND v.Colaborador_Persona_Cedula = @cedula
  AND (v.Estado = @estadoP OR v.Estado = 0x00)
";

            await using var cmd = new SqlCommand(sql, con);
            cmd.Parameters.AddWithValue("@id", colabId);
            cmd.Parameters.AddWithValue("@cedula", cedula);
            cmd.Parameters.Add("@estadoP", SqlDbType.Binary, 1).Value = EstadoP_Char;

            var obj = await cmd.ExecuteScalarAsync();
            return obj is not null;
        }

        private async Task<bool> ExisteTraslapeAprobadoAsync(SqlConnection con, SqlTransaction tx, VacacionKeyDto key, DateTime solicitudActual, DateTime ini, DateTime fin)
        {
            // Traslape con otras APROBADAS, excluyendo la solicitud actual (ini + FechaSolicitud)
            string sql =
                "SELECT TOP 1 1 " +
                "FROM rrhh.vacaciones v " +
                "WHERE v.Colaborador_idColaborador = @id AND v.Colaborador_Persona_Cedula = @cedula " +
                "AND v.fechaInicio <= @fin AND v.FechaFin >= @ini " +
                "AND (v.Estado = @estadoA OR v.Estado = 0x01) " +
                "AND NOT (v.fechaInicio = @iniExacta AND v.FechaSolicitud = @sol);";

            await using var cmd = new SqlCommand(sql, con, tx);
            cmd.Parameters.AddWithValue("@id", key.ColaboradorId);
            cmd.Parameters.AddWithValue("@cedula", key.Cedula);
            cmd.Parameters.AddWithValue("@ini", ini.Date);
            cmd.Parameters.AddWithValue("@fin", fin.Date);
            cmd.Parameters.AddWithValue("@iniExacta", key.FechaInicio.Date);
            cmd.Parameters.AddWithValue("@sol", solicitudActual);
            cmd.Parameters.Add("@estadoA", SqlDbType.Binary, 1).Value = EstadoA_Char;

            var obj = await cmd.ExecuteScalarAsync();
            return obj is not null && obj is not DBNull;
        }

        private static bool EsPendiente(byte[]? estado)
        {
            if (estado is null || estado.Length == 0) return false;
            var b = estado[0];
            return b == 0x00 || b == (byte)'P';
        }

        // ============================
        // Helpers para aprobación/rechazo
        // ============================

        private static async Task<DateTime?> GetSolicitudMasRecienteAsync(SqlConnection con, SqlTransaction tx, VacacionKeyDto key)
        {
            string sql =
                "SELECT MAX(FechaSolicitud) " +
                "FROM rrhh.vacaciones " +
                "WHERE Colaborador_idColaborador = @id AND Colaborador_Persona_Cedula = @cedula AND fechaInicio = @ini;";

            await using var cmd = new SqlCommand(sql, con, tx);
            cmd.Parameters.AddWithValue("@id", key.ColaboradorId);
            cmd.Parameters.AddWithValue("@cedula", key.Cedula);
            cmd.Parameters.AddWithValue("@ini", key.FechaInicio.Date);

            var obj = await cmd.ExecuteScalarAsync();
            if (obj is null || obj is DBNull) return null;
            return Convert.ToDateTime(obj);
        }

        private static async Task<(DateTime fechaFin, int cantidad, byte[] estado)> GetDetalleSolicitudAsync(SqlConnection con, SqlTransaction tx, VacacionKeyDto key, DateTime solicitud)
        {
            string sql =
                "SELECT TOP 1 FechaFin, CantidadDias, Estado " +
                "FROM rrhh.vacaciones " +
                "WHERE Colaborador_idColaborador = @id AND Colaborador_Persona_Cedula = @cedula " +
                "AND fechaInicio = @ini AND FechaSolicitud = @sol;";

            await using var cmd = new SqlCommand(sql, con, tx);
            cmd.Parameters.AddWithValue("@id", key.ColaboradorId);
            cmd.Parameters.AddWithValue("@cedula", key.Cedula);
            cmd.Parameters.AddWithValue("@ini", key.FechaInicio.Date);
            cmd.Parameters.AddWithValue("@sol", solicitud);

            await using var rd = await cmd.ExecuteReaderAsync();
            if (!await rd.ReadAsync())
                throw new InvalidOperationException("No se encontró el detalle de la solicitud.");

            var fin = rd.GetDateTime(0).Date;
            var cant = rd.GetInt32(1);
            var estado = rd.IsDBNull(2) ? Array.Empty<byte>() : (byte[])rd.GetValue(2);

            return (fin, cant, estado);
        }

        // ============================
        // Feriados
        // ============================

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
                    "SELECT TOP 1 COLUMN_NAME " +
                    "FROM INFORMATION_SCHEMA.COLUMNS " +
                    "WHERE TABLE_SCHEMA=@s AND TABLE_NAME=@t " +
                    "AND DATA_TYPE IN ('date','datetime','datetime2','smalldatetime') " +
                    "ORDER BY ORDINAL_POSITION;";

                await using var cmd2 = new SqlCommand(findCol, con);
                cmd2.Parameters.AddWithValue("@s", c.schema);
                cmd2.Parameters.AddWithValue("@t", c.table);

                var col = await cmd2.ExecuteScalarAsync() as string;
                if (!string.IsNullOrWhiteSpace(col))
                {
                    _feriados = (c.schema, c.table, col);
                    return _feriados;
                }
            }

            return null;
        }

        private static string Quote(string name) => $"[{name.Replace("]", "]]")}]";

        private static async Task<bool> ExisteIncapacidadActivaTraslapadaAsync(
            SqlConnection con,
            int colabId,
            long cedula,
            DateTime fechaInicio,
            DateTime fechaFin)
            => await ExisteIncapacidadActivaTraslapadaAsync(con, null, colabId, cedula, fechaInicio, fechaFin);

        private static async Task<bool> ExisteIncapacidadActivaTraslapadaAsync(
            SqlConnection con,
            SqlTransaction? tx,
            int colabId,
            long cedula,
            DateTime fechaInicio,
            DateTime fechaFin)
        {
            const string sql = @"
SELECT TOP (1) 1
FROM rrhh.incapacidades i
WHERE i.Colaborador_idColaborador = @id
  AND i.Colaborador_Persona_Cedula1 = @cedula
  AND i.fechaInicio <= @fin
  AND i.fechaFinaliza >= @ini
  AND ((i.Estado = @estadoP OR i.Estado = 0x00) OR (i.Estado = @estadoA OR i.Estado = 0x01));";

            await using var cmd = tx is null ? new SqlCommand(sql, con) : new SqlCommand(sql, con, tx);
            cmd.Parameters.AddWithValue("@id", colabId);
            cmd.Parameters.AddWithValue("@cedula", cedula);
            cmd.Parameters.AddWithValue("@ini", fechaInicio.Date);
            cmd.Parameters.AddWithValue("@fin", fechaFin.Date);
            cmd.Parameters.Add("@estadoP", SqlDbType.Binary, 1).Value = EstadoP_Char;
            cmd.Parameters.Add("@estadoA", SqlDbType.Binary, 1).Value = EstadoA_Char;

            var res = await cmd.ExecuteScalarAsync();
            return res is not null;
        }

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

        private static VacacionRowDto MapVacacionRow(SqlDataReader rd)
        {
            var fechaSolicitud = Convert.ToDateTime(rd.GetValue(0));
            var ini = rd.GetDateTime(1);
            var fin = rd.GetDateTime(2);
            var cant = rd.GetInt32(3);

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

            var key = new VacacionKeyDto(ini.Date, colabId, cedula);

            return new VacacionRowDto
            {
                Key = key,
                FechaSolicitud = fechaSolicitud,
                FechaInicio = ini,
                FechaFin = fin,
                CantidadDias = cant,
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
                const string sql =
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
            const string sql =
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

        private async Task<bool> ExisteSolicitudPendienteAsync(SqlConnection con, int colabId, long cedula)
        {
            // Bloqueo: solo una solicitud en estado Pendiente por colaborador.
            const string sql = @"
SELECT TOP 1 1
FROM rrhh.vacaciones
WHERE Colaborador_idColaborador = @id
  AND Colaborador_Persona_Cedula = @ced
  AND Estado = @estadoP;";

            await using var cmd = new SqlCommand(sql, con);
            cmd.Parameters.AddWithValue("@id", colabId);
            cmd.Parameters.AddWithValue("@ced", cedula);
            cmd.Parameters.Add("@estadoP", SqlDbType.VarBinary, 1).Value = EstadoP_Char;

            var r = await cmd.ExecuteScalarAsync();
            return r is not null && r != DBNull.Value;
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
