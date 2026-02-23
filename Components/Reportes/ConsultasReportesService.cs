using System.Data;
using Microsoft.Data.SqlClient;

namespace RRHHGM.Components.Reportes
{
    public enum ConsultaKey
    {
        UsuariosActivos,
        UsuariosInactivos,
        MarcasMes,
        HorasExtra,
        Permisos,
        Incapacidades,
        Vacaciones,
        Liquidaciones,
        PlanillaPeriodo,
        AguinaldosAno
    }

    public sealed class ColaboradorPickDto
    {
        public int IdColaborador { get; set; }
        public long Cedula { get; set; }
        public string NombreCompleto { get; set; } = string.Empty;
    }

    public sealed class ConsultasReportesService
    {
        private readonly string _cs;

        public ConsultasReportesService(IConfiguration configuration)
        {
            _cs = configuration.GetConnectionString("RRHH")
                  ?? configuration.GetConnectionString("DefaultConnection")
                  ?? configuration["ConnectionStrings:RRHH"]
                  ?? configuration["ConnectionStrings:DefaultConnection"]
                  ?? throw new InvalidOperationException("No se encontró ConnectionString RRHH/DefaultConnection.");
        }

        public async Task<List<ColaboradorPickDto>> GetColaboradoresAsync()
        {
            await using var con = new SqlConnection(_cs);
            await con.OpenAsync();

            const string sql = @"
SELECT
    c.idColaborador,
    c.Persona_Cedula1,
    LTRIM(RTRIM(COALESCE(p.Nombre,'') + ' ' + COALESCE(p.Apellido1,'') + ' ' + COALESCE(p.Apellido2,''))) AS NombreCompleto
FROM rrhh.colaborador c
LEFT JOIN rrhh.persona p ON p.Cedula = c.Persona_Cedula1
ORDER BY c.idColaborador ASC;";

            var list = new List<ColaboradorPickDto>();
            await using var cmd = new SqlCommand(sql, con);
            await using var rd = await cmd.ExecuteReaderAsync();
            while (await rd.ReadAsync())
            {
                list.Add(new ColaboradorPickDto
                {
                    IdColaborador = rd.GetInt32(0),
                    Cedula = rd.GetInt64(1),
                    NombreCompleto = rd.IsDBNull(2) ? string.Empty : rd.GetString(2)
                });
            }

            return list;
        }

        public async Task<TableResult> EjecutarAsync(
            ConsultaKey key,
            int? colabId = null,
            long? cedula = null,
            DateTime? fechaInicio = null,
            DateTime? fechaFinal = null,
            int? ano = null,
            int? mes = null)
        {
            await using var con = new SqlConnection(_cs);
            await con.OpenAsync();

            // Estados típicos: 'A' = Activo, 'I' = Inactivo. La BD se modeló como BINARY(1).
            var estadoActivo = new byte[] { 0x41 };

            return key switch
            {
                ConsultaKey.UsuariosActivos => await RunAsync(con,
                    title: "Usuarios activos",
                    sql: @"
SELECT
    u.NombreUsuario,
    r.nombreRol AS Rol,
    c.idColaborador,
    c.Persona_Cedula1 AS Cedula,
    LTRIM(RTRIM(COALESCE(p.Nombre,'') + ' ' + COALESCE(p.Apellido1,'') + ' ' + COALESCE(p.Apellido2,''))) AS NombreCompleto,
    c.FechaIngreso,
    c.SalarioBase
FROM rrhh.usuario u
LEFT JOIN rrhh.rol r ON r.idrolcolaborador = u.Rol_idrolcolaborador
LEFT JOIN rrhh.colaborador c ON c.idColaborador = u.Colaborador_idColaborador1 AND c.Persona_Cedula1 = u.Colaborador_Persona_Cedula1
LEFT JOIN rrhh.persona p ON p.Cedula = c.Persona_Cedula1
WHERE c.Estado = @estadoActivo
ORDER BY u.NombreUsuario;",
                    p => p.Add("@estadoActivo", SqlDbType.Binary, 1).Value = estadoActivo),

                ConsultaKey.UsuariosInactivos => await RunAsync(con,
                    title: "Usuarios inactivos",
                    sql: @"
SELECT
    u.NombreUsuario,
    r.nombreRol AS Rol,
    c.idColaborador,
    c.Persona_Cedula1 AS Cedula,
    LTRIM(RTRIM(COALESCE(p.Nombre,'') + ' ' + COALESCE(p.Apellido1,'') + ' ' + COALESCE(p.Apellido2,''))) AS NombreCompleto,
    c.FechaIngreso,
    c.SalarioBase,
    c.Estado
FROM rrhh.usuario u
LEFT JOIN rrhh.rol r ON r.idrolcolaborador = u.Rol_idrolcolaborador
LEFT JOIN rrhh.colaborador c ON c.idColaborador = u.Colaborador_idColaborador1 AND c.Persona_Cedula1 = u.Colaborador_Persona_Cedula1
LEFT JOIN rrhh.persona p ON p.Cedula = c.Persona_Cedula1
WHERE c.Estado <> @estadoActivo
ORDER BY u.NombreUsuario;",
                    p => p.Add("@estadoActivo", SqlDbType.Binary, 1).Value = estadoActivo),

                ConsultaKey.MarcasMes => await RunAsync(con,
                    title: "Control de marcas (horario) por mes",
                    sql: @"
SELECT
    h.FechaInicio,
    h.HoraEntrada,
    h.HoraSalida,
    h.HorasTotales
FROM rrhh.horario h
WHERE h.Colaborador_idColaborador = @colabId
  AND h.Colaborador_Persona_Cedula1 = @cedula
  AND h.FechaInicio >= @ini AND h.FechaInicio <= @fin
ORDER BY h.FechaInicio ASC;",
                    p =>
                    {
                        RequireColab(colabId, cedula);
                        var (ini, fin) = MesRango(fechaInicio, ano, mes);
                        p.AddWithValue("@colabId", colabId!.Value);
                        p.AddWithValue("@cedula", cedula!.Value);
                        p.AddWithValue("@ini", ini);
                        p.AddWithValue("@fin", fin);
                    }),

                ConsultaKey.HorasExtra => await RunAsync(con,
                    title: "Horas extra (aprobadas / no aprobadas)",
                    sql: @"
SELECT
    he.FechaSolicitud,
    he.HorasTrabajo,
    he.HorasOtorgadas,
    he.MontoHoraExtra,
    he.Estado
FROM rrhh.horesextras he
WHERE he.Colaborador_idColaborador = @colabId
  AND he.Colaborador_Persona_Cedula1 = @cedula
ORDER BY he.FechaSolicitud DESC;",
                    p =>
                    {
                        RequireColab(colabId, cedula);
                        p.AddWithValue("@colabId", colabId!.Value);
                        p.AddWithValue("@cedula", cedula!.Value);
                    }),

                ConsultaKey.Permisos => await RunAsync(con,
                    title: "Permisos (aprobados / no aprobados)",
                    sql: @"
SELECT
    pe.FechaSolicitud,
    pe.FechaInicio,
    pe.FechaFinaliza,
    pe.DiasPermiso,
    pe.ConGoceSalarial,
    tp.Descricion AS TipoPermiso,
    pe.Estado
FROM rrhh.permiso pe
LEFT JOIN rrhh.tipopermiso tp ON tp.idPermiso = pe.TipoPermiso_idPermiso
WHERE pe.Colaborador_idColaborador = @colabId
  AND pe.Colaborador_Persona_Cedula1 = @cedula
ORDER BY pe.FechaSolicitud DESC;",
                    p =>
                    {
                        RequireColab(colabId, cedula);
                        p.AddWithValue("@colabId", colabId!.Value);
                        p.AddWithValue("@cedula", cedula!.Value);
                    }),

                ConsultaKey.Incapacidades => await RunAsync(con,
                    title: "Incapacidades por colaborador",
                    sql: @"
SELECT
    i.FechaSolicitud,
    i.FechaInicio,
    i.FechaFinaliza,
    i.DiasIncapacidad,
    ti.Descripcion AS Tipo,
    i.Motivo,
    i.Estado
FROM rrhh.incapacidades i
LEFT JOIN rrhh.tipoincapacidad ti ON ti.idIncapacidad = i.TipoIncapacidad_idIncapacidad
WHERE i.Colaborador_idColaborador = @colabId
  AND i.Colaborador_Persona_Cedula1 = @cedula
ORDER BY i.FechaSolicitud DESC;",
                    p =>
                    {
                        RequireColab(colabId, cedula);
                        p.AddWithValue("@colabId", colabId!.Value);
                        p.AddWithValue("@cedula", cedula!.Value);
                    }),

                ConsultaKey.Vacaciones => await RunAsync(con,
                    title: "Vacaciones (aprobadas / no aprobadas)",
                    sql: @"
SELECT
    v.FechaSolicitud,
    v.fechaInicio,
    v.FechaFin,
    v.Estado,
    v.FechaResolucion
FROM rrhh.vacaciones v
WHERE v.Colaborador_idColaborador = @colabId
  AND v.Colaborador_Persona_Cedula = @cedula
ORDER BY v.FechaSolicitud DESC;",
                    p =>
                    {
                        RequireColab(colabId, cedula);
                        p.AddWithValue("@colabId", colabId!.Value);
                        p.AddWithValue("@cedula", cedula!.Value);
                    }),

                ConsultaKey.Liquidaciones => await RunAsync(con,
                    title: "Liquidaciones (historial)",
                    sql: @"
SELECT
    l.idLiquidacion,
    l.Fechaliquidacion,
    tl.Descrpcion AS Tipo,
    l.MontoLiquidacion
FROM rrhh.liquidacion l
LEFT JOIN rrhh.tipoliquidacion tl ON tl.idLiquidacion = l.TipoLiquidacion_idLiquidacion
WHERE l.Colaborador_idColaborador = @colabId
  AND l.Colaborador_Persona_Cedula1 = @cedula
ORDER BY l.Fechaliquidacion DESC, l.idLiquidacion DESC;",
                    p =>
                    {
                        RequireColab(colabId, cedula);
                        p.AddWithValue("@colabId", colabId!.Value);
                        p.AddWithValue("@cedula", cedula!.Value);
                    }),

                ConsultaKey.PlanillaPeriodo => await RunAsync(con,
                    title: "Planilla (detalle)",
                    sql: @"
SELECT
    n.idNomina,
    n.Colaborador_idColaborador,
    n.Colaborador_Persona_Cedula1 AS Cedula,
    LTRIM(RTRIM(COALESCE(p.Nombre,'') + ' ' + COALESCE(p.Apellido1,'') + ' ' + COALESCE(p.Apellido2,''))) AS NombreCompleto,
    n.PeriodoInicio,
    n.PeriodoFinaliza,
    n.FechaPago,
    n.salarioBase,
    n.HorasExtras,
    n.Deducciones,
    n.SalarioNeto
FROM rrhh.nomina n
LEFT JOIN rrhh.persona p ON p.Cedula = n.Colaborador_Persona_Cedula1
WHERE n.PeriodoInicio = @ini AND n.PeriodoFinaliza = @fin
ORDER BY n.Colaborador_idColaborador ASC;",
                    p =>
                    {
                        if (fechaInicio is null || fechaFinal is null)
                            throw new InvalidOperationException("Debe indicar PeriodoInicio y PeriodoFinaliza.");

                        p.AddWithValue("@ini", fechaInicio.Value.Date);
                        p.AddWithValue("@fin", fechaFinal.Value.Date);
                    }),

                ConsultaKey.AguinaldosAno => await RunAsync(con,
                    title: "Aguinaldos procesados",
                    sql: @"
SELECT
    a.Ano,
    a.FechaPago,
    a.Colaborador_idColaborador,
    a.Colaborador_Persona_Cedula1 AS Cedula,
    LTRIM(RTRIM(COALESCE(p.Nombre,'') + ' ' + COALESCE(p.Apellido1,'') + ' ' + COALESCE(p.Apellido2,''))) AS NombreCompleto,
    a.Monto
FROM rrhh.aguinaldo a
LEFT JOIN rrhh.persona p ON p.Cedula = a.Colaborador_Persona_Cedula1
WHERE (@ano IS NULL OR a.Ano = @ano)
ORDER BY a.Ano DESC, a.Colaborador_idColaborador ASC;",
                    p =>
                    {
                        if (ano is null) p.Add("@ano", SqlDbType.Int).Value = DBNull.Value;
                        else p.AddWithValue("@ano", ano.Value);
                    }),

                _ => new TableResult { Title = "Sin consulta", Columns = new List<string>(), Rows = new List<List<string>>() }
            };
        }

        private static void RequireColab(int? colabId, long? cedula)
        {
            if (colabId is null || cedula is null)
                throw new InvalidOperationException("Debe seleccionar un colaborador.");
        }

        private static (DateTime ini, DateTime fin) MesRango(DateTime? fechaRef, int? ano, int? mes)
        {
            if (ano.HasValue && mes.HasValue)
            {
                var ini = new DateTime(ano.Value, mes.Value, 1);
                var fin = ini.AddMonths(1).AddDays(-1);
                return (ini, fin);
            }

            if (fechaRef.HasValue)
            {
                var ini = new DateTime(fechaRef.Value.Year, fechaRef.Value.Month, 1);
                var fin = ini.AddMonths(1).AddDays(-1);
                return (ini, fin);
            }

            // Default: mes actual
            var now = DateTime.Today;
            var ini2 = new DateTime(now.Year, now.Month, 1);
            var fin2 = ini2.AddMonths(1).AddDays(-1);
            return (ini2, fin2);
        }

        private static async Task<TableResult> RunAsync(SqlConnection con, string title, string sql, Action<SqlParameterCollection> addParams)
        {
            var t = new TableResult { Title = title };

            await using var cmd = new SqlCommand(sql, con);
            addParams(cmd.Parameters);

            await using var rd = await cmd.ExecuteReaderAsync();

            for (var i = 0; i < rd.FieldCount; i++)
                t.Columns.Add(rd.GetName(i));

            while (await rd.ReadAsync())
            {
                var row = new List<string>();
                for (var i = 0; i < rd.FieldCount; i++)
                    row.Add(TableResultHelpers.ToText(rd.GetValue(i)));
                t.Rows.Add(row);
            }

            return t;
        }
    }
}
