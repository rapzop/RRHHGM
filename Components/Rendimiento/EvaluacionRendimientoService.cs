using System.Data;
using Microsoft.Data.SqlClient;

namespace RRHHGM.Components.Rendimiento;

/// <summary>
/// Servicio ADO.NET para Evaluación de Rendimiento.
/// - Se encarga de listar colaboradores.
/// - Se encarga de CRUD de rrhh.evaluacionrendimiento.
/// - No modifica el esquema de la BD.
/// </summary>
public sealed class EvaluacionRendimientoService
{
    private readonly string _cs;

    // rrhh.asistencia
    private bool _asisColsResolved;
    private string _asisColabIdCol = "Colaborador_idColaborador";
    private string _asisCedulaCol = "Colaborador_Persona_Cedula1";
    private string _asisFechaCol = "Fecha";

    // rrhh.horario
    private bool _horColsResolved;
    private string _horColabIdCol = "Colaborador_idColaborador";
    private string _horCedulaCol = "Colaborador_Persona_Cedula1";
    private string _horFechaCol = "FechaInicio";
    private string _horEntradaCol = "HoraEntrada";
    private string _horSalidaCol = "HoraSalida";

    // rrhh.permiso
    private bool _perColsResolved;
    private string _perColabIdCol = "Colaborador_idColaborador";
    private string _perCedulaCol = "Colaborador_Persona_Cedula1";
    private string _perInicioCol = "FechaInicio";
    private string _perFinCol = "FechaFinaliza";
    private string _perEstadoCol = "Estado";

    // rrhh.incapacidades
    private bool _incColsResolved;
    private string _incColabIdCol = "Colaborador_idColaborador";
    private string _incCedulaCol = "Colaborador_Persona_Cedula1";
    private string _incInicioCol = "FechaInicio";
    private string _incFinCol = "FechaFinaliza";
    private string _incEstadoCol = "Estado";

    // rrhh.feriados
    private bool _ferColsResolved;
    private string _ferDiaCol = "Dia";

    // rrhh.usuario (relación usuario->colaborador) puede tener sufijo "1"
    private bool _usrColsResolved;
    private string _usrColabIdCol = "Colaborador_idColaborador1";
    private string _usrCedulaCol = "Colaborador_Persona_Cedula1";

    // rrhh.evaluacionrendimiento (FK puede variar en algunos esquemas)
    private bool _evColsResolved;
    private string _evColabIdCol = "Colaborador_idColaborador";
    private string _evCedulaCol = "Colaborador_Persona_Cedula1";
    private string _evFechaCol = "Fecha_Evaluacion";

    public EvaluacionRendimientoService(IConfiguration cfg)
    {
        // Compatibilidad: algunos proyectos usan "DefaultConnection" y otros "RRHH".
        _cs = cfg.GetConnectionString("DefaultConnection")
              ?? cfg.GetConnectionString("RRHH")
              ?? throw new InvalidOperationException("No se encontró ConnectionString (DefaultConnection/RRHH).");
    }

    // ======================
    // DTOs para la UI
    // ======================
    public sealed class ColaboradorLookupDto
    {
        public int IdColaborador { get; set; }
        public long Cedula { get; set; }
        public string NombreCompleto { get; set; } = string.Empty;

        public string Key => $"{IdColaborador}|{Cedula}";
    }

    public sealed class EvaluacionRowDto
    {
        public DateTime FechaEvaluacion { get; set; }
        public DateTime PeriodoInicio { get; set; }
        public DateTime PeriodoFin { get; set; }

        public decimal PorcenAsistencia { get; set; }
        public decimal HorasTrabajadas { get; set; }
        public int Incapacidades { get; set; }
        public int CantPermisos { get; set; }
        public decimal Puntaje { get; set; }

        public int ColaboradorId { get; set; }
        public long Cedula { get; set; }
    }

    public sealed class EvaluacionUpsertDto
    {
        public DateTime FechaEvaluacion { get; set; }
        public DateTime PeriodoInicio { get; set; }
        public DateTime PeriodoFin { get; set; }

        public decimal PorcenAsistencia { get; set; }
        public decimal HorasTrabajadas { get; set; }
        public int Incapacidades { get; set; }
        public int CantPermisos { get; set; }
        public decimal Puntaje { get; set; }

        public int ColaboradorId { get; set; }
        public long Cedula { get; set; }
    }

    public sealed class MetricasPeriodoDto
    {
        public int DiasEsperados { get; set; }
        public int DiasConMarca { get; set; }
        public decimal PorcenAsistencia { get; set; }
        public decimal HorasTrabajadas { get; set; }
        public int Permisos { get; set; }
        public int Incapacidades { get; set; }
    }

    // ======================
    // Públicos
    // ======================

    public async Task<List<ColaboradorLookupDto>> GetColaboradoresAsync()
    {
        var list = new List<ColaboradorLookupDto>();

        await using var con = new SqlConnection(_cs);
        await con.OpenAsync();

        const string sql = @"
SELECT c.idColaborador, c.Persona_Cedula1,
       p.Nombre, p.Apellido1, p.Apellido2
FROM rrhh.colaborador c
INNER JOIN rrhh.persona p ON p.Cedula = c.Persona_Cedula1
ORDER BY p.Nombre, p.Apellido1, p.Apellido2;";

        await using var cmd = new SqlCommand(sql, con);
        await using var rd = await cmd.ExecuteReaderAsync();

        while (await rd.ReadAsync())
        {
            var id = Convert.ToInt32(rd.GetValue(0));
            var ced = Convert.ToInt64(rd.GetValue(1));
            var nombre = rd.IsDBNull(2) ? "" : rd.GetString(2);
            var a1 = rd.IsDBNull(3) ? "" : rd.GetString(3);
            var a2 = rd.IsDBNull(4) ? "" : rd.GetString(4);

            list.Add(new ColaboradorLookupDto
            {
                IdColaborador = id,
                Cedula = ced,
                NombreCompleto = $"{nombre} {a1} {a2}".Trim()
            });
        }

        return list;
    }

    public async Task<(bool ok, string? error, List<EvaluacionRowDto> list)> GetEvaluacionesAsync(
        int colabId, long cedula, DateTime? desde = null, DateTime? hasta = null)
    {
        try
        {
            await using var con = new SqlConnection(_cs);
            await con.OpenAsync();

            await EnsureEvaluacionColsAsync(con);

            var d1 = (desde ?? DateTime.Today.AddMonths(-6)).Date;
            var d2 = (hasta ?? DateTime.Today).Date;

            var sql = $@"
SELECT {_evFechaCol}, PeriodoInicio, Periodofin,
       PorcenAsistencia, HorasTrabajadas, Incapacidades, CantPermisos, Puntaje,
       {_evColabIdCol}, {_evCedulaCol}
FROM rrhh.evaluacionrendimiento
WHERE {_evColabIdCol} = @colabId
  AND {_evCedulaCol} = @cedula
  AND {_evFechaCol} BETWEEN @desde AND @hasta
ORDER BY {_evFechaCol} DESC;";

            await using var cmd = new SqlCommand(sql, con);
            cmd.Parameters.Add("@colabId", SqlDbType.Int).Value = colabId;
            cmd.Parameters.Add("@cedula", SqlDbType.BigInt).Value = cedula;
            cmd.Parameters.Add("@desde", SqlDbType.Date).Value = d1;
            cmd.Parameters.Add("@hasta", SqlDbType.Date).Value = d2;

            var list = new List<EvaluacionRowDto>();
            await using var rd = await cmd.ExecuteReaderAsync();

            while (await rd.ReadAsync())
            {
                var fecha = Convert.ToDateTime(rd.GetValue(0));
                var pi = Convert.ToDateTime(rd.GetValue(1));
                var pf = Convert.ToDateTime(rd.GetValue(2));

                var por = Convert.ToDecimal(rd.GetValue(3));
                var horas = Convert.ToDecimal(rd.GetValue(4));
                var inc = Convert.ToInt32(rd.GetValue(5));
                var perm = Convert.ToInt32(rd.GetValue(6));
                var punt = Convert.ToDecimal(rd.GetValue(7));

                var cid = Convert.ToInt32(rd.GetValue(8));
                var ced = Convert.ToInt64(rd.GetValue(9));

                list.Add(new EvaluacionRowDto
                {
                    FechaEvaluacion = fecha.Date,
                    PeriodoInicio = pi.Date,
                    PeriodoFin = pf.Date,
                    PorcenAsistencia = por,
                    HorasTrabajadas = horas,
                    Incapacidades = inc,
                    CantPermisos = perm,
                    Puntaje = punt,
                    ColaboradorId = cid,
                    Cedula = ced
                });
            }

            return (true, null, list);
        }
        catch (Exception ex)
        {
            return (false, ex.Message, new List<EvaluacionRowDto>());
        }
    }

    public async Task<(bool ok, string? error)> CrearAsync(EvaluacionUpsertDto dto)
    {
        try
        {
            await using var con = new SqlConnection(_cs);
            await con.OpenAsync();

            await EnsureEvaluacionColsAsync(con);

            var sql = $@"
INSERT INTO rrhh.evaluacionrendimiento
({_evFechaCol}, Incapacidades, PorcenAsistencia, CantPermisos, HorasTrabajadas, Puntaje, PeriodoInicio, Periodofin, {_evColabIdCol}, {_evCedulaCol})
VALUES
(@fecha, @inc, @por, @perm, @horas, @punt, @pi, @pf, @colabId, @cedula);";

            await using var cmd = new SqlCommand(sql, con);

            cmd.Parameters.Add("@fecha", SqlDbType.Date).Value = dto.FechaEvaluacion.Date;
            cmd.Parameters.Add("@inc", SqlDbType.Int).Value = dto.Incapacidades;

            AddDecimal(cmd, "@por", dto.PorcenAsistencia, 5, 2);
            cmd.Parameters.Add("@perm", SqlDbType.Int).Value = dto.CantPermisos;
            AddDecimal(cmd, "@horas", dto.HorasTrabajadas, 10, 2);
            AddDecimal(cmd, "@punt", dto.Puntaje, 5, 2);

            cmd.Parameters.Add("@pi", SqlDbType.Date).Value = dto.PeriodoInicio.Date;
            cmd.Parameters.Add("@pf", SqlDbType.Date).Value = dto.PeriodoFin.Date;

            cmd.Parameters.Add("@colabId", SqlDbType.Int).Value = dto.ColaboradorId;
            cmd.Parameters.Add("@cedula", SqlDbType.BigInt).Value = dto.Cedula;

            await cmd.ExecuteNonQueryAsync();
            return (true, null);
        }
        catch (SqlException ex)
        {
            // Se devuelve error controlado para no tumbar Blazor.
            return (false, ex.Message);
        }
        catch (Exception ex)
        {
            return (false, ex.Message);
        }
    }

    /// <summary>
    /// Inserta o actualiza (upsert) una evaluación por PK: FechaEvaluacion + ColaboradorId + Cedula.
    /// Esto evita el error de PK duplicada cuando el usuario recalcula y guarda el mismo día.
    /// </summary>
    public async Task<(bool ok, string? error)> UpsertAsync(EvaluacionUpsertDto dto)
    {
        try
        {
            await using var con = new SqlConnection(_cs);
            await con.OpenAsync();

            await EnsureEvaluacionColsAsync(con);

            var sql = $@"
IF EXISTS (
    SELECT 1
    FROM rrhh.evaluacionrendimiento
    WHERE {_evFechaCol} = @fecha
      AND {_evColabIdCol} = @colabId
      AND {_evCedulaCol} = @cedula
)
BEGIN
    UPDATE rrhh.evaluacionrendimiento
    SET Incapacidades = @inc,
        PorcenAsistencia = @por,
        CantPermisos = @perm,
        HorasTrabajadas = @horas,
        Puntaje = @punt,
        PeriodoInicio = @pi,
        Periodofin = @pf
    WHERE {_evFechaCol} = @fecha
      AND {_evColabIdCol} = @colabId
      AND {_evCedulaCol} = @cedula;
END
ELSE
BEGIN
    INSERT INTO rrhh.evaluacionrendimiento
    ({_evFechaCol}, Incapacidades, PorcenAsistencia, CantPermisos, HorasTrabajadas, Puntaje, PeriodoInicio, Periodofin, {_evColabIdCol}, {_evCedulaCol})
    VALUES
    (@fecha, @inc, @por, @perm, @horas, @punt, @pi, @pf, @colabId, @cedula);
END;";

            await using var cmd = new SqlCommand(sql, con);
            cmd.Parameters.Add("@fecha", SqlDbType.Date).Value = dto.FechaEvaluacion.Date;
            cmd.Parameters.Add("@inc", SqlDbType.Int).Value = dto.Incapacidades;

            AddDecimal(cmd, "@por", dto.PorcenAsistencia, 5, 2);
            cmd.Parameters.Add("@perm", SqlDbType.Int).Value = dto.CantPermisos;
            AddDecimal(cmd, "@horas", dto.HorasTrabajadas, 10, 2);
            AddDecimal(cmd, "@punt", dto.Puntaje, 5, 2);

            cmd.Parameters.Add("@pi", SqlDbType.Date).Value = dto.PeriodoInicio.Date;
            cmd.Parameters.Add("@pf", SqlDbType.Date).Value = dto.PeriodoFin.Date;
            cmd.Parameters.Add("@colabId", SqlDbType.Int).Value = dto.ColaboradorId;
            cmd.Parameters.Add("@cedula", SqlDbType.BigInt).Value = dto.Cedula;

            await cmd.ExecuteNonQueryAsync();
            return (true, null);
        }
        catch (SqlException ex)
        {
            return (false, ex.Message);
        }
        catch (Exception ex)
        {
            return (false, ex.Message);
        }
    }

    public async Task<(bool ok, string? error)> ActualizarAsync(EvaluacionUpsertDto dto)
    {
        try
        {
            await using var con = new SqlConnection(_cs);
            await con.OpenAsync();

            await EnsureEvaluacionColsAsync(con);

            var sql = $@"
UPDATE rrhh.evaluacionrendimiento
SET Incapacidades = @inc,
    PorcenAsistencia = @por,
    CantPermisos = @perm,
    HorasTrabajadas = @horas,
    Puntaje = @punt,
    PeriodoInicio = @pi,
    Periodofin = @pf
WHERE {_evFechaCol} = @fecha
  AND {_evColabIdCol} = @colabId
  AND {_evCedulaCol} = @cedula;";

            await using var cmd = new SqlCommand(sql, con);

            cmd.Parameters.Add("@fecha", SqlDbType.Date).Value = dto.FechaEvaluacion.Date;
            cmd.Parameters.Add("@inc", SqlDbType.Int).Value = dto.Incapacidades;

            AddDecimal(cmd, "@por", dto.PorcenAsistencia, 5, 2);
            cmd.Parameters.Add("@perm", SqlDbType.Int).Value = dto.CantPermisos;
            AddDecimal(cmd, "@horas", dto.HorasTrabajadas, 10, 2);
            AddDecimal(cmd, "@punt", dto.Puntaje, 5, 2);

            cmd.Parameters.Add("@pi", SqlDbType.Date).Value = dto.PeriodoInicio.Date;
            cmd.Parameters.Add("@pf", SqlDbType.Date).Value = dto.PeriodoFin.Date;

            cmd.Parameters.Add("@colabId", SqlDbType.Int).Value = dto.ColaboradorId;
            cmd.Parameters.Add("@cedula", SqlDbType.BigInt).Value = dto.Cedula;

            var rows = await cmd.ExecuteNonQueryAsync();
            if (rows == 0) return (false, "No se encontró la evaluación para actualizar.");

            return (true, null);
        }
        catch (Exception ex)
        {
            return (false, ex.Message);
        }
    }

    public async Task<(bool ok, string? error)> EliminarAsync(DateTime fecha, int colabId, long cedula)
    {
        try
        {
            await using var con = new SqlConnection(_cs);
            await con.OpenAsync();

            await EnsureEvaluacionColsAsync(con);

            var sql = $@"
DELETE FROM rrhh.evaluacionrendimiento
WHERE {_evFechaCol} = @fecha
  AND {_evColabIdCol} = @colabId
  AND {_evCedulaCol} = @cedula;";

            await using var cmd = new SqlCommand(sql, con);
            cmd.Parameters.Add("@fecha", SqlDbType.Date).Value = fecha.Date;
            cmd.Parameters.Add("@colabId", SqlDbType.Int).Value = colabId;
            cmd.Parameters.Add("@cedula", SqlDbType.BigInt).Value = cedula;

            var rows = await cmd.ExecuteNonQueryAsync();
            if (rows == 0) return (false, "No se encontró la evaluación para eliminar.");

            return (true, null);
        }
        catch (Exception ex)
        {
            return (false, ex.Message);
        }
    }

    public async Task<(bool ok, string? error, int colabId, long cedula)> TryGetColaboradorByUsernameAsync(string username)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(username))
                return (false, "Usuario inválido.", 0, 0);

            await using var con = new SqlConnection(_cs);
            await con.OpenAsync();

            await EnsureUsuarioColsAsync(con);

            var sql = $@"
SELECT TOP(1) u.{_usrColabIdCol}, u.{_usrCedulaCol}
FROM rrhh.usuario u
WHERE u.NombreUsuario = @username;";

            await using var cmd = new SqlCommand(sql, con);
            cmd.Parameters.Add("@username", SqlDbType.VarChar, 50).Value = username;

            await using var rd = await cmd.ExecuteReaderAsync();
            if (!await rd.ReadAsync())
                return (false, "No se encontró el usuario en rrhh.usuario.", 0, 0);

            if (rd.IsDBNull(0) || rd.IsDBNull(1))
                return (false, "El usuario no está ligado a un colaborador.", 0, 0);

            return (true, null, Convert.ToInt32(rd.GetValue(0)), Convert.ToInt64(rd.GetValue(1)));
        }
        catch (Exception ex)
        {
            return (false, ex.Message, 0, 0);
        }
    }

    /// <summary>
    /// Calcula métricas del colaborador en un rango de fechas usando datos de módulos:
    /// - Asistencia (días con marca)
    /// - Horario (horas efectivas trabajadas; descuenta 1h de almuerzo si el día >= 9h)
    /// - Permisos aprobados (conteo)
    /// - Incapacidades aprobadas (días en el rango)
    /// - Feriados (excluye del cálculo de días esperados)
    /// </summary>
    public async Task<(bool ok, string? error, MetricasPeriodoDto data)> GetMetricasPeriodoAsync(
        int colabId, long cedula, DateTime periodoInicio, DateTime periodoFin)
    {
        try
        {
            if (colabId <= 0 || cedula <= 0)
                return (false, "Colaborador inválido.", new MetricasPeriodoDto());

            var pi = periodoInicio.Date;
            var pf = periodoFin.Date;
            if (pf < pi)
                return (false, "El periodo fin no puede ser menor al periodo inicio.", new MetricasPeriodoDto());

            await using var con = new SqlConnection(_cs);
            await con.OpenAsync();

            await EnsureAsistenciaColsAsync(con);
            await EnsureHorarioColsAsync(con);
            await EnsurePermisoColsAsync(con);
            await EnsureIncapColsAsync(con);
            await EnsureFeriadosColsAsync(con);

            // 1) Feriados en el rango
            var feriados = new HashSet<DateTime>();
            {
                var sqlFer = $@"SELECT [{_ferDiaCol}] FROM rrhh.feriados WHERE [{_ferDiaCol}] BETWEEN @pi AND @pf;";
                await using var cmdFer = new SqlCommand(sqlFer, con);
                cmdFer.Parameters.Add("@pi", SqlDbType.Date).Value = pi;
                cmdFer.Parameters.Add("@pf", SqlDbType.Date).Value = pf;
                await using var rd = await cmdFer.ExecuteReaderAsync();
                while (await rd.ReadAsync())
                {
                    if (!rd.IsDBNull(0))
                        feriados.Add(Convert.ToDateTime(rd.GetValue(0)).Date);
                }
            }

            // 2) Días esperados (L-V excluyendo feriados)
            var diasEsperados = 0;
            for (var d = pi; d <= pf; d = d.AddDays(1))
            {
                var dow = d.DayOfWeek;
                var esHabil = dow != DayOfWeek.Saturday && dow != DayOfWeek.Sunday;
                if (esHabil && !feriados.Contains(d.Date))
                    diasEsperados++;
            }

            // 3) Días con marca en asistencia
            int diasConMarca;
            {
                var sqlDiasMarca = $@"
SELECT COUNT(DISTINCT [{_asisFechaCol}])
FROM rrhh.asistencia
WHERE [{_asisColabIdCol}] = @colabId
  AND [{_asisCedulaCol}] = @cedula
  AND [{_asisFechaCol}] BETWEEN @pi AND @pf;";

                await using var cmd = new SqlCommand(sqlDiasMarca, con);
                cmd.Parameters.Add("@colabId", SqlDbType.Int).Value = colabId;
                cmd.Parameters.Add("@cedula", SqlDbType.BigInt).Value = cedula;
                cmd.Parameters.Add("@pi", SqlDbType.Date).Value = pi;
                cmd.Parameters.Add("@pf", SqlDbType.Date).Value = pf;
                var obj = await cmd.ExecuteScalarAsync();
                diasConMarca = (obj is null || obj == DBNull.Value) ? 0 : Convert.ToInt32(obj);
            }

            // 4) Horas trabajadas (solo días con marca; descuenta 1h si el total >= 9h)
            decimal horasTrabajadas;
            {
                var sqlHoras = $@"
;WITH dias AS (
    SELECT DISTINCT [{_asisFechaCol}] AS Dia
    FROM rrhh.asistencia
    WHERE [{_asisColabIdCol}] = @colabId
      AND [{_asisCedulaCol}] = @cedula
      AND [{_asisFechaCol}] BETWEEN @pi AND @pf
),
hor AS (
    SELECT
        CASE
            WHEN h.[{_horEntradaCol}] IS NULL OR h.[{_horSalidaCol}] IS NULL THEN 0
            ELSE
                CASE
                    -- Si salida < entrada, se asume que cruzó medianoche.
                    WHEN DATEDIFF(MINUTE, h.[{_horEntradaCol}], h.[{_horSalidaCol}]) < 0
                        THEN DATEDIFF(MINUTE, h.[{_horEntradaCol}], h.[{_horSalidaCol}]) + 1440
                    ELSE DATEDIFF(MINUTE, h.[{_horEntradaCol}], h.[{_horSalidaCol}])
                END
        END AS MinutosDia
    FROM rrhh.horario h
    INNER JOIN dias d ON d.Dia = h.[{_horFechaCol}]
    WHERE h.[{_horColabIdCol}] = @colabId
      AND h.[{_horCedulaCol}] = @cedula
      AND h.[{_horFechaCol}] BETWEEN @pi AND @pf
)
SELECT SUM(
    CASE
        WHEN MinutosDia >= 540 THEN MinutosDia - 60  -- descuenta 1h si trabajó >= 9h
        ELSE MinutosDia
    END
) AS Minutos
FROM hor;";

                await using var cmd = new SqlCommand(sqlHoras, con);
                cmd.Parameters.Add("@colabId", SqlDbType.Int).Value = colabId;
                cmd.Parameters.Add("@cedula", SqlDbType.BigInt).Value = cedula;
                cmd.Parameters.Add("@pi", SqlDbType.Date).Value = pi;
                cmd.Parameters.Add("@pf", SqlDbType.Date).Value = pf;

                var obj = await cmd.ExecuteScalarAsync();
                var minutos = (obj is null || obj == DBNull.Value) ? 0m : Convert.ToDecimal(obj);
                horasTrabajadas = Math.Round(minutos / 60m, 2);
                if (horasTrabajadas < 0m) horasTrabajadas = 0m;
            }

            // 5) Permisos aprobados (conteo)
            int permisos;
            {
                var sqlPerm = $@"
SELECT COUNT(1)
FROM rrhh.permiso p
WHERE p.[{_perColabIdCol}] = @colabId
  AND p.[{_perCedulaCol}] = @cedula
  AND p.[{_perEstadoCol}] = 0x41
  AND p.[{_perInicioCol}] <= @pf
  AND p.[{_perFinCol}] >= @pi;";

                await using var cmd = new SqlCommand(sqlPerm, con);
                cmd.Parameters.Add("@colabId", SqlDbType.Int).Value = colabId;
                cmd.Parameters.Add("@cedula", SqlDbType.BigInt).Value = cedula;
                cmd.Parameters.Add("@pi", SqlDbType.Date).Value = pi;
                cmd.Parameters.Add("@pf", SqlDbType.Date).Value = pf;
                var obj = await cmd.ExecuteScalarAsync();
                permisos = (obj is null || obj == DBNull.Value) ? 0 : Convert.ToInt32(obj);
            }

            // 6) Incapacidades aprobadas (días en el rango)
            int diasIncapacidad;
            {
                var sqlInc = $@"
SELECT SUM(
    DATEDIFF(DAY,
        CASE WHEN i.[{_incInicioCol}] < @pi THEN @pi ELSE i.[{_incInicioCol}] END,
        CASE WHEN i.[{_incFinCol}] > @pf THEN @pf ELSE i.[{_incFinCol}] END
    ) + 1
) AS Dias
FROM rrhh.incapacidades i
WHERE i.[{_incColabIdCol}] = @colabId
  AND i.[{_incCedulaCol}] = @cedula
  AND i.[{_incEstadoCol}] = 0x41
  AND i.[{_incInicioCol}] <= @pf
  AND i.[{_incFinCol}] >= @pi;";

                await using var cmd = new SqlCommand(sqlInc, con);
                cmd.Parameters.Add("@colabId", SqlDbType.Int).Value = colabId;
                cmd.Parameters.Add("@cedula", SqlDbType.BigInt).Value = cedula;
                cmd.Parameters.Add("@pi", SqlDbType.Date).Value = pi;
                cmd.Parameters.Add("@pf", SqlDbType.Date).Value = pf;
                var obj = await cmd.ExecuteScalarAsync();
                diasIncapacidad = (obj is null || obj == DBNull.Value) ? 0 : Convert.ToInt32(obj);
            }


            // 4b) Horas promedio por día (evita números enormes y nunca negativas)
            var horasPromedio = diasConMarca <= 0
                ? 0m
                : Math.Round(horasTrabajadas / diasConMarca, 2);
            if (horasPromedio < 0m) horasPromedio = 0m;
            if (horasPromedio > 24m) horasPromedio = 24m;

            var porcen = diasEsperados <= 0
                            ? 100m
                            : Math.Round(((decimal)diasConMarca / (decimal)diasEsperados) * 100m, 2);

            return (true, null, new MetricasPeriodoDto
            {
                DiasEsperados = diasEsperados,
                DiasConMarca = diasConMarca,
                PorcenAsistencia = porcen,
                HorasTrabajadas = horasPromedio,
                Permisos = permisos,
                Incapacidades = diasIncapacidad
            });
        }
        catch (Exception ex)
        {
            return (false, ex.Message, new MetricasPeriodoDto());
        }
    }

    // ======================
    // Helpers internos
    // ======================

    private static void AddDecimal(SqlCommand cmd, string name, decimal value, byte precision, byte scale)
    {
        var p = cmd.Parameters.Add(name, SqlDbType.Decimal);
        p.Precision = precision;
        p.Scale = scale;
        p.Value = value;
    }

    private async Task EnsureUsuarioColsAsync(SqlConnection con)
    {
        if (_usrColsResolved) return;

        // Si el esquema NO tiene sufijo "1", se cae al nombre alternativo.
        if (!await ColumnExistsAsync(con, "rrhh", "usuario", _usrColabIdCol))
            _usrColabIdCol = "Colaborador_idColaborador";

        if (!await ColumnExistsAsync(con, "rrhh", "usuario", _usrCedulaCol))
            _usrCedulaCol = "Colaborador_Persona_Cedula";

        _usrColsResolved = true;
    }

    private async Task EnsureAsistenciaColsAsync(SqlConnection con)
    {
        if (_asisColsResolved) return;

        if (!await ColumnExistsAsync(con, "rrhh", "asistencia", _asisColabIdCol))
            _asisColabIdCol = "Colaborador_idColaborador1";

        if (!await ColumnExistsAsync(con, "rrhh", "asistencia", _asisCedulaCol))
            _asisCedulaCol = "Colaborador_Persona_Cedula";

        if (!await ColumnExistsAsync(con, "rrhh", "asistencia", _asisFechaCol))
            _asisFechaCol = "FechaAsistencia";

        _asisColsResolved = true;
    }

    private async Task EnsureHorarioColsAsync(SqlConnection con)
    {
        if (_horColsResolved) return;

        if (!await ColumnExistsAsync(con, "rrhh", "horario", _horColabIdCol))
            _horColabIdCol = "Colaborador_idColaborador1";

        if (!await ColumnExistsAsync(con, "rrhh", "horario", _horCedulaCol))
            _horCedulaCol = "Colaborador_Persona_Cedula";

        if (!await ColumnExistsAsync(con, "rrhh", "horario", _horFechaCol))
            _horFechaCol = "Fecha";

        _horColsResolved = true;
    }

    private async Task EnsurePermisoColsAsync(SqlConnection con)
    {
        if (_perColsResolved) return;

        if (!await ColumnExistsAsync(con, "rrhh", "permiso", _perColabIdCol))
            _perColabIdCol = "Colaborador_idColaborador1";

        if (!await ColumnExistsAsync(con, "rrhh", "permiso", _perCedulaCol))
            _perCedulaCol = "Colaborador_Persona_Cedula";

        _perColsResolved = true;
    }

    private async Task EnsureIncapColsAsync(SqlConnection con)
    {
        if (_incColsResolved) return;

        if (!await ColumnExistsAsync(con, "rrhh", "incapacidades", _incColabIdCol))
            _incColabIdCol = "Colaborador_idColaborador1";

        if (!await ColumnExistsAsync(con, "rrhh", "incapacidades", _incCedulaCol))
            _incCedulaCol = "Colaborador_Persona_Cedula";

        _incColsResolved = true;
    }

    private async Task EnsureFeriadosColsAsync(SqlConnection con)
    {
        if (_ferColsResolved) return;

        if (!await ColumnExistsAsync(con, "rrhh", "feriados", _ferDiaCol))
            _ferDiaCol = "DiaFeriado";

        _ferColsResolved = true;
    }

    private async Task EnsureEvaluacionColsAsync(SqlConnection con)
    {
        if (_evColsResolved) return;

        if (!await ColumnExistsAsync(con, "rrhh", "evaluacionrendimiento", _evColabIdCol))
            _evColabIdCol = "Colaborador_idColaborador1";

        if (!await ColumnExistsAsync(con, "rrhh", "evaluacionrendimiento", _evCedulaCol))
            _evCedulaCol = "Colaborador_Persona_Cedula";

        if (!await ColumnExistsAsync(con, "rrhh", "evaluacionrendimiento", _evFechaCol))
            _evFechaCol = "FechaEvaluacion";

        _evColsResolved = true;
    }

    private static async Task<bool> ColumnExistsAsync(SqlConnection con, string schema, string table, string column)
    {
        const string sql = @"
SELECT COUNT(1)
FROM sys.columns c
JOIN sys.tables t ON t.object_id = c.object_id
JOIN sys.schemas s ON s.schema_id = t.schema_id
WHERE s.name = @schema AND t.name = @table AND c.name = @column;";

        await using var cmd = new SqlCommand(sql, con);
        cmd.Parameters.Add("@schema", SqlDbType.NVarChar, 128).Value = schema;
        cmd.Parameters.Add("@table", SqlDbType.NVarChar, 128).Value = table;
        cmd.Parameters.Add("@column", SqlDbType.NVarChar, 128).Value = column;

        var obj = await cmd.ExecuteScalarAsync();
        var n = (obj is null || obj == DBNull.Value) ? 0 : Convert.ToInt32(obj);
        return n > 0;
    }
}