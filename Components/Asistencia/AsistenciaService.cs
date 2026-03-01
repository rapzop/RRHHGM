using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using System.Data;

namespace RRHHGM.Components.Asistencia
{
    // DTO que usa la UI (lista de marcas)
    public sealed class MarcaAsistenciaDto
    {
        public DateTime FechaHora { get; set; }
        public string Tipo { get; set; } = string.Empty;

        // Observación para la UI (por ejemplo: "A tiempo" / "Tarde").
        public string? Observacion { get; set; }
    }

    // Estado que usa la UI para habilitar/deshabilitar botones
    public sealed class EstadoAsistenciaDto
    {
        public bool TieneEntrada { get; set; }
        public bool TieneSalida { get; set; }
        public List<MarcaAsistenciaDto> Marcas { get; set; } = new();
    }

    public sealed class AsistenciaService
    {
        private readonly string _cs;

        // Tolerancia para considerar tardía una entrada.
        private static readonly TimeSpan ToleranciaTardanza = TimeSpan.FromMinutes(10);

        // Hora estándar en caso de que el sistema no pueda inferir un horario del colaborador.
        private static readonly TimeSpan HoraEntradaDefault = new(8, 0, 0);

        public AsistenciaService(IConfiguration config)
        {
            _cs = config.GetConnectionString("RRHH")
                  ?? throw new InvalidOperationException("No se encontró ConnectionString 'RRHH'.");
        }

        public async Task<EstadoAsistenciaDto> GetEstadoHoyAsync(string username)
        {
            var estado = new EstadoAsistenciaDto();

            var (okUser, _, colabId, cedula) = await TryGetColaboradorAsync(username);
            if (!okUser) return estado;

            var hoy = DateTime.Today;

            try
            {
                await using var con = new SqlConnection(_cs);
                await con.OpenAsync();

                // Hora de entrada “laboral” (referencia) para marcar tardanza.
                // Se intenta inferir con el historial del colaborador (modo) y se usa un fallback a 08:00.
                var horaEntradaLaboral = await InferirHoraEntradaLaboralAsync(con, colabId, cedula);

                // 1) Preferimos rrhh.horario porque ahí están Entrada/Salida en columnas separadas.
                const string sqlHorario = @"
SELECT TOP(1) HoraEntrada, HoraSalida, HorasTotales
FROM rrhh.horario
WHERE Colaborador_idColaborador = @colabId
  AND Colaborador_Persona_Cedula1 = @cedula
  AND FechaInicio = @fecha;";

                TimeSpan? horaEntrada = null;
                TimeSpan? horaSalida = null;
                TimeSpan? horasTotales = null;

                await using (var cmd = new SqlCommand(sqlHorario, con))
                {
                    cmd.Parameters.Add("@colabId", SqlDbType.Int).Value = colabId;
                    cmd.Parameters.Add("@cedula", SqlDbType.BigInt).Value = cedula;
                    cmd.Parameters.Add("@fecha", SqlDbType.Date).Value = hoy;

                    await using var rd = await cmd.ExecuteReaderAsync();
                    if (await rd.ReadAsync())
                    {
                        if (!rd.IsDBNull(0)) horaEntrada = (TimeSpan)rd.GetValue(0);
                        if (!rd.IsDBNull(1)) horaSalida = (TimeSpan)rd.GetValue(1);
                        if (!rd.IsDBNull(2)) horasTotales = (TimeSpan)rd.GetValue(2);
                    }
                }

                // Armar marcas desde horario
                if (horaEntrada is not null)
                {
                    estado.TieneEntrada = true;
                    estado.Marcas.Add(new MarcaAsistenciaDto
                    {
                        FechaHora = hoy.Add(horaEntrada.Value),
                        Tipo = "Entrada",
                        Observacion = CalcularObservacionEntrada(hoy.Add(horaEntrada.Value), hoy.Add(horaEntradaLaboral))
                    });
                }

                // Consideramos "Salida real" si HorasTotales > 0 o si HoraSalida != HoraEntrada (evita el placeholder)
                var tieneSalidaReal =
                    horaSalida is not null &&
                    horaEntrada is not null &&
                    (horasTotales.GetValueOrDefault(TimeSpan.Zero) > TimeSpan.Zero || horaSalida.Value != horaEntrada.Value);

                if (tieneSalidaReal)
                {
                    estado.TieneSalida = true;
                    estado.Marcas.Add(new MarcaAsistenciaDto
                    {
                        FechaHora = hoy.Add(horaSalida!.Value),
                        Tipo = "Salida"
                    });
                }

                // 2) Fallback: si no hay horario, mostramos lo que exista en asistencia (por datos viejos)
                if (estado.Marcas.Count == 0)
                {
                    const string sqlAsistencia = @"
SELECT a.Hora, a.Movimientos_idMovimientos, m.Descripcion
FROM rrhh.asistencia a
INNER JOIN rrhh.movimientos m ON m.idMovimientos = a.Movimientos_idMovimientos
WHERE a.Colaborador_idColaborador = @colabId
  AND a.Colaborador_Persona_Cedula1 = @cedula
  AND a.Fecha = @fecha;";

                    await using var cmd2 = new SqlCommand(sqlAsistencia, con);
                    cmd2.Parameters.Add("@colabId", SqlDbType.Int).Value = colabId;
                    cmd2.Parameters.Add("@cedula", SqlDbType.BigInt).Value = cedula;
                    cmd2.Parameters.Add("@fecha", SqlDbType.Date).Value = hoy;

                    await using var rd2 = await cmd2.ExecuteReaderAsync();
                    if (await rd2.ReadAsync())
                    {
                        var h = (TimeSpan)rd2.GetValue(0);
                        var movId = rd2.GetInt32(1);
                        var desc = rd2.GetString(2);

                        estado.Marcas.Add(new MarcaAsistenciaDto { FechaHora = hoy.Add(h), Tipo = desc });

                        // Observación de tardanza si es Entrada.
                        if (movId == 1)
                        {
                            estado.Marcas[^1].Observacion = CalcularObservacionEntrada(hoy.Add(h), hoy.Add(horaEntradaLaboral));
                        }

                        if (movId == 1) estado.TieneEntrada = true;
                        if (movId == 2) estado.TieneSalida = true;
                    }
                }

                estado.Marcas = estado.Marcas.OrderBy(x => x.FechaHora).ToList();
                return estado;
            }
            catch
            {
                // Evita tumbar el circuito de Blazor; la UI quedará vacía si hay fallo.
                return estado;
            }
        }

        private static string CalcularObservacionEntrada(DateTime entradaReal, DateTime entradaLaboral)
        {
            // Se considera tarde si pasa la tolerancia (10 minutos) después de la hora laboral.
            return entradaReal.TimeOfDay > (entradaLaboral.TimeOfDay + ToleranciaTardanza)
                ? "Tarde"
                : "A tiempo";
        }

        private static TimeSpan RoundDown(TimeSpan value, TimeSpan step)
        {
            if (step <= TimeSpan.Zero) return value;
            var ticks = value.Ticks / step.Ticks;
            return new TimeSpan(ticks * step.Ticks);
        }

        private async Task<TimeSpan> InferirHoraEntradaLaboralAsync(SqlConnection con, int colabId, long cedula)
        {
            // Estrategia:
            // - Se toma el historial de horarios del colaborador.
            // - Se redondea a bloques de 5 minutos.
            // - Se usa el valor más repetido como “hora laboral” sugerida.
            // - Si no hay datos, se usa 08:00.

            const string sql = @"
SELECT TOP(60) HoraEntrada
FROM rrhh.horario
WHERE Colaborador_idColaborador = @colabId
  AND Colaborador_Persona_Cedula1 = @cedula
ORDER BY FechaInicio DESC;";

            var buckets = new Dictionary<TimeSpan, int>();

            await using (var cmd = new SqlCommand(sql, con))
            {
                cmd.Parameters.Add("@colabId", SqlDbType.Int).Value = colabId;
                cmd.Parameters.Add("@cedula", SqlDbType.BigInt).Value = cedula;

                await using var rd = await cmd.ExecuteReaderAsync();
                while (await rd.ReadAsync())
                {
                    if (rd.IsDBNull(0)) continue;
                    var t = (TimeSpan)rd.GetValue(0);
                    var rounded = RoundDown(t, TimeSpan.FromMinutes(5));

                    // Evita valores raros fuera del horario típico (si existen datos sucios).
                    // Se considera un rango razonable de 04:00 a 12:00.
                    if (rounded < new TimeSpan(4, 0, 0) || rounded > new TimeSpan(12, 0, 0))
                        continue;

                    buckets[rounded] = buckets.TryGetValue(rounded, out var c) ? c + 1 : 1;
                }
            }

            if (buckets.Count == 0)
                return HoraEntradaDefault;

            return buckets
                .OrderByDescending(kvp => kvp.Value)
                .ThenBy(kvp => kvp.Key)
                .First().Key;
        }

        public async Task<(bool ok, string? error, EstadoAsistenciaDto? estado)> MarcarEntradaAsync(string username)
        {
            var (okUser, userError, colabId, cedula) = await TryGetColaboradorAsync(username);
            if (!okUser) return (false, userError, null);

            var estadoHoy = await GetEstadoHoyAsync(username);
            if (estadoHoy.TieneEntrada)
                return (false, "Ya existe una marca de ENTRADA para hoy.", estadoHoy);

            var now = DateTime.Now;
            var fecha = now.Date;
            var hora = now.TimeOfDay;

            try
            {
                await using var con = new SqlConnection(_cs);
                await con.OpenAsync();

                // ====== rrhh.asistencia (PK: Fecha+Colaborador+Cedula) => UPSERT ======
                const string updAsistencia = @"
UPDATE rrhh.asistencia
SET Hora = @hora, Movimientos_idMovimientos = 1
WHERE Fecha = @fecha
  AND Colaborador_idColaborador = @colabId
  AND Colaborador_Persona_Cedula1 = @cedula;";

                int rows;
                await using (var cmd = new SqlCommand(updAsistencia, con))
                {
                    cmd.Parameters.Add("@hora", SqlDbType.Time).Value = hora;
                    cmd.Parameters.Add("@fecha", SqlDbType.Date).Value = fecha;
                    cmd.Parameters.Add("@colabId", SqlDbType.Int).Value = colabId;
                    cmd.Parameters.Add("@cedula", SqlDbType.BigInt).Value = cedula;
                    rows = await cmd.ExecuteNonQueryAsync();
                }

                if (rows == 0)
                {
                    const string insAsistencia = @"
INSERT INTO rrhh.asistencia (Fecha, Hora, Movimientos_idMovimientos, Colaborador_idColaborador, Colaborador_Persona_Cedula1)
VALUES (@fecha, @hora, 1, @colabId, @cedula);";

                    await using var cmd = new SqlCommand(insAsistencia, con);
                    cmd.Parameters.Add("@fecha", SqlDbType.Date).Value = fecha;
                    cmd.Parameters.Add("@hora", SqlDbType.Time).Value = hora;
                    cmd.Parameters.Add("@colabId", SqlDbType.Int).Value = colabId;
                    cmd.Parameters.Add("@cedula", SqlDbType.BigInt).Value = cedula;
                    await cmd.ExecuteNonQueryAsync();
                }

                // ====== rrhh.horario (guarda Entrada/Salida/Total) => UPSERT ======
                const string updHorario = @"
UPDATE rrhh.horario
SET HoraEntrada = @entrada
WHERE FechaInicio = @fecha
  AND Colaborador_idColaborador = @colabId
  AND Colaborador_Persona_Cedula1 = @cedula;";

                int rowsH;
                await using (var cmd = new SqlCommand(updHorario, con))
                {
                    cmd.Parameters.Add("@entrada", SqlDbType.Time).Value = hora;
                    cmd.Parameters.Add("@fecha", SqlDbType.Date).Value = fecha;
                    cmd.Parameters.Add("@colabId", SqlDbType.Int).Value = colabId;
                    cmd.Parameters.Add("@cedula", SqlDbType.BigInt).Value = cedula;
                    rowsH = await cmd.ExecuteNonQueryAsync();
                }

                if (rowsH == 0)
                {
                    // Placeholder: HoraSalida = HoraEntrada, HorasTotales=0 (para evitar nulos si la BD no los permite)
                    const string insHorario = @"
INSERT INTO rrhh.horario (FechaInicio, HoraEntrada, HoraSalida, HorasTotales, Colaborador_idColaborador, Colaborador_Persona_Cedula1)
VALUES (@fecha, @entrada, @salida, @totales, @colabId, @cedula);";

                    await using var cmd = new SqlCommand(insHorario, con);
                    cmd.Parameters.Add("@fecha", SqlDbType.Date).Value = fecha;
                    cmd.Parameters.Add("@entrada", SqlDbType.Time).Value = hora;
                    cmd.Parameters.Add("@salida", SqlDbType.Time).Value = hora; // placeholder
                    cmd.Parameters.Add("@totales", SqlDbType.Time).Value = TimeSpan.Zero;
                    cmd.Parameters.Add("@colabId", SqlDbType.Int).Value = colabId;
                    cmd.Parameters.Add("@cedula", SqlDbType.BigInt).Value = cedula;
                    await cmd.ExecuteNonQueryAsync();
                }

                var estadoNuevo = await GetEstadoHoyAsync(username);
                return (true, null, estadoNuevo);
            }
            catch (SqlException ex)
            {
                // Evita “Rejoining the server…” por excepción sin controlar
                return (false, $"Error SQL al marcar entrada: {ex.Message}", estadoHoy);
            }
            catch (Exception ex)
            {
                return (false, $"Error al marcar entrada: {ex.Message}", estadoHoy);
            }
        }

        public async Task<(bool ok, string? error, EstadoAsistenciaDto? estado)> MarcarSalidaAsync(string username)
        {
            var (okUser, userError, colabId, cedula) = await TryGetColaboradorAsync(username);
            if (!okUser) return (false, userError, null);

            var estadoHoy = await GetEstadoHoyAsync(username);
            if (!estadoHoy.TieneEntrada)
                return (false, "Primero debe marcar ENTRADA.", estadoHoy);

            if (estadoHoy.TieneSalida)
                return (false, "Ya existe una marca de SALIDA para hoy.", estadoHoy);

            var now = DateTime.Now;
            var fecha = now.Date;
            var horaSalida = now.TimeOfDay;

            try
            {
                await using var con = new SqlConnection(_cs);
                await con.OpenAsync();

                // HoraEntrada desde horario
                TimeSpan? horaEntrada = null;

                const string selEntrada = @"
SELECT TOP(1) HoraEntrada
FROM rrhh.horario
WHERE FechaInicio = @fecha
  AND Colaborador_idColaborador = @colabId
  AND Colaborador_Persona_Cedula1 = @cedula;";

                await using (var cmd = new SqlCommand(selEntrada, con))
                {
                    cmd.Parameters.Add("@fecha", SqlDbType.Date).Value = fecha;
                    cmd.Parameters.Add("@colabId", SqlDbType.Int).Value = colabId;
                    cmd.Parameters.Add("@cedula", SqlDbType.BigInt).Value = cedula;

                    var v = await cmd.ExecuteScalarAsync();
                    if (v != null && v != DBNull.Value)
                        horaEntrada = (TimeSpan)v;
                }

                // Fallback: si no hay horario, tomar Hora desde asistencia (mov=1)
                if (horaEntrada is null)
                {
                    const string selEntradaAsis = @"
SELECT Hora
FROM rrhh.asistencia
WHERE Fecha = @fecha
  AND Colaborador_idColaborador = @colabId
  AND Colaborador_Persona_Cedula1 = @cedula
  AND Movimientos_idMovimientos = 1;";

                    await using var cmd = new SqlCommand(selEntradaAsis, con);
                    cmd.Parameters.Add("@fecha", SqlDbType.Date).Value = fecha;
                    cmd.Parameters.Add("@colabId", SqlDbType.Int).Value = colabId;
                    cmd.Parameters.Add("@cedula", SqlDbType.BigInt).Value = cedula;

                    var v = await cmd.ExecuteScalarAsync();
                    if (v != null && v != DBNull.Value)
                        horaEntrada = (TimeSpan)v;
                }

                if (horaEntrada is null)
                    return (false, "No se pudo determinar la Hora de Entrada.", estadoHoy);

                // Calcular total
                var total = horaSalida - horaEntrada.Value;
                if (total < TimeSpan.Zero) total = total.Add(TimeSpan.FromDays(1));

                // ====== rrhh.horario: update salida + totales (o insertar si no existía) ======
                const string updHorario = @"
UPDATE rrhh.horario
SET HoraSalida = @salida,
    HorasTotales = @totales
WHERE FechaInicio = @fecha
  AND Colaborador_idColaborador = @colabId
  AND Colaborador_Persona_Cedula1 = @cedula;";

                int rowsH;
                await using (var cmd = new SqlCommand(updHorario, con))
                {
                    cmd.Parameters.Add("@salida", SqlDbType.Time).Value = horaSalida;
                    cmd.Parameters.Add("@totales", SqlDbType.Time).Value = total;
                    cmd.Parameters.Add("@fecha", SqlDbType.Date).Value = fecha;
                    cmd.Parameters.Add("@colabId", SqlDbType.Int).Value = colabId;
                    cmd.Parameters.Add("@cedula", SqlDbType.BigInt).Value = cedula;
                    rowsH = await cmd.ExecuteNonQueryAsync();
                }

                if (rowsH == 0)
                {
                    const string insHorario = @"
INSERT INTO rrhh.horario (FechaInicio, HoraEntrada, HoraSalida, HorasTotales, Colaborador_idColaborador, Colaborador_Persona_Cedula1)
VALUES (@fecha, @entrada, @salida, @totales, @colabId, @cedula);";

                    await using var cmd = new SqlCommand(insHorario, con);
                    cmd.Parameters.Add("@fecha", SqlDbType.Date).Value = fecha;
                    cmd.Parameters.Add("@entrada", SqlDbType.Time).Value = horaEntrada.Value;
                    cmd.Parameters.Add("@salida", SqlDbType.Time).Value = horaSalida;
                    cmd.Parameters.Add("@totales", SqlDbType.Time).Value = total;
                    cmd.Parameters.Add("@colabId", SqlDbType.Int).Value = colabId;
                    cmd.Parameters.Add("@cedula", SqlDbType.BigInt).Value = cedula;
                    await cmd.ExecuteNonQueryAsync();
                }

                // ====== rrhh.asistencia: NO INSERT (por PK), se hace UPDATE a movimiento=2 ======
                const string updAsistencia = @"
UPDATE rrhh.asistencia
SET Hora = @hora, Movimientos_idMovimientos = 2
WHERE Fecha = @fecha
  AND Colaborador_idColaborador = @colabId
  AND Colaborador_Persona_Cedula1 = @cedula;";

                int rowsA;
                await using (var cmd = new SqlCommand(updAsistencia, con))
                {
                    cmd.Parameters.Add("@hora", SqlDbType.Time).Value = horaSalida;
                    cmd.Parameters.Add("@fecha", SqlDbType.Date).Value = fecha;
                    cmd.Parameters.Add("@colabId", SqlDbType.Int).Value = colabId;
                    cmd.Parameters.Add("@cedula", SqlDbType.BigInt).Value = cedula;
                    rowsA = await cmd.ExecuteNonQueryAsync();
                }

                // Si no existía fila (caso raro), la insertamos como salida
                if (rowsA == 0)
                {
                    const string insAsistencia = @"
INSERT INTO rrhh.asistencia (Fecha, Hora, Movimientos_idMovimientos, Colaborador_idColaborador, Colaborador_Persona_Cedula1)
VALUES (@fecha, @hora, 2, @colabId, @cedula);";

                    await using var cmd = new SqlCommand(insAsistencia, con);
                    cmd.Parameters.Add("@fecha", SqlDbType.Date).Value = fecha;
                    cmd.Parameters.Add("@hora", SqlDbType.Time).Value = horaSalida;
                    cmd.Parameters.Add("@colabId", SqlDbType.Int).Value = colabId;
                    cmd.Parameters.Add("@cedula", SqlDbType.BigInt).Value = cedula;
                    await cmd.ExecuteNonQueryAsync();
                }

                var estadoNuevo = await GetEstadoHoyAsync(username);
                return (true, null, estadoNuevo);
            }
            catch (SqlException ex)
            {
                return (false, $"Error SQL al marcar salida: {ex.Message}", estadoHoy);
            }
            catch (Exception ex)
            {
                return (false, $"Error al marcar salida: {ex.Message}", estadoHoy);
            }
        }

        private async Task<(bool ok, string? error, int colabId, long cedula)> TryGetColaboradorAsync(string username)
        {
            if (string.IsNullOrWhiteSpace(username))
                return (false, "Usuario inválido.", 0, 0);

            await using var con = new SqlConnection(_cs);
            await con.OpenAsync();

            // Según tu log: u.Colaborador_idColaborador1 y u.Colaborador_Persona_Cedula1
            const string sql = @"
SELECT TOP(1) u.Colaborador_idColaborador1, u.Colaborador_Persona_Cedula1
FROM rrhh.usuario u
WHERE u.NombreUsuario = @username;";

            await using var cmd = new SqlCommand(sql, con);
            cmd.Parameters.Add("@username", SqlDbType.VarChar, 50).Value = username;

            await using var rd = await cmd.ExecuteReaderAsync();
            if (!await rd.ReadAsync())
                return (false, "No se encontró el usuario en la tabla rrhh.usuario.", 0, 0);

            if (rd.IsDBNull(0) || rd.IsDBNull(1))
                return (false, "El usuario no está ligado a un Colaborador (id/cedula).", 0, 0);

            var colabId = Convert.ToInt32(rd.GetValue(0));
            var cedula = Convert.ToInt64(rd.GetValue(1));
            return (true, null, colabId, cedula);
        }
    }
}
