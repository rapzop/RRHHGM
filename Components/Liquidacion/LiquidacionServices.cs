using System.Data;
using System.Globalization;
using Microsoft.Data.SqlClient;

namespace RRHHGM.Components.Liquidacion
{
    public sealed class TipoLiquidacionDto
    {
        public int Id { get; set; }
        public string Descripcion { get; set; } = string.Empty;
    }

    public sealed class ColaboradorLiteDto
    {
        public int IdColaborador { get; set; }
        public long Cedula { get; set; }
        public string NombreCompleto { get; set; } = string.Empty;
        public DateTime FechaIngreso { get; set; }
        public decimal SalarioMensual { get; set; }
        public string EstadoTexto { get; set; } = "Activo";
    }

    public sealed class LiquidacionCalculoDto
    {
        public int ColaboradorId { get; set; }
        public long Cedula { get; set; }
        public string NombreCompleto { get; set; } = string.Empty;

        public DateTime FechaIngreso { get; set; }
        public DateTime FechaLiquidacion { get; set; }

        public int TipoLiquidacionId { get; set; }
        public string TipoDescripcion { get; set; } = string.Empty;

        public decimal PromedioMensual6m { get; set; }
        public decimal SalarioDiario { get; set; }

        public int PreavisoDias { get; set; }
        public decimal PreavisoMonto { get; set; }

        public decimal CesantiaDias { get; set; }
        public decimal CesantiaMonto { get; set; }

        public decimal AguinaldoProporcional { get; set; }

        public int VacacionesDias { get; set; }
        public decimal VacacionesMonto { get; set; }

        public decimal Total { get; set; }

        public bool IncluyePreaviso { get; set; } = true;
        public bool IncluyeCesantia { get; set; } = true;
    }

    public sealed class LiquidacionHistDto
    {
        public int IdLiquidacion { get; set; }
        public DateTime FechaLiquidacion { get; set; }
        public string Tipo { get; set; } = string.Empty;
        public decimal Monto { get; set; }
    }

    public sealed class LiquidacionService
    {
        private readonly string _cs;
        private readonly CultureInfo _cr = new("es-CR");

        public LiquidacionService(IConfiguration configuration)
        {
            _cs = configuration.GetConnectionString("RRHH")
                  ?? configuration.GetConnectionString("DefaultConnection")
                  ?? configuration["ConnectionStrings:RRHH"]
                  ?? configuration["ConnectionStrings:DefaultConnection"]
                  ?? throw new InvalidOperationException("No se encontró ConnectionString RRHH/DefaultConnection.");
        }

        public async Task<List<TipoLiquidacionDto>> GetTiposAsync()
        {
            var list = new List<TipoLiquidacionDto>();

            await using var con = new SqlConnection(_cs);
            await con.OpenAsync();

            const string sql = "SELECT idLiquidacion, Descrpcion FROM rrhh.tipoliquidacion ORDER BY idLiquidacion;";
            await using var cmd = new SqlCommand(sql, con);
            await using var rd = await cmd.ExecuteReaderAsync();
            while (await rd.ReadAsync())
            {
                list.Add(new TipoLiquidacionDto
                {
                    Id = rd.GetInt32(0),
                    Descripcion = rd.IsDBNull(1) ? string.Empty : rd.GetString(1)
                });
            }

            return list;
        }

        public async Task<List<ColaboradorLiteDto>> GetColaboradoresAsync(bool incluirInactivos = true)
        {
            var rows = new List<ColaboradorLiteDto>();

            await using var con = new SqlConnection(_cs);
            await con.OpenAsync();

            const string sql = @"
SELECT
    c.idColaborador,
    c.Persona_Cedula1,
    LTRIM(RTRIM(COALESCE(p.Nombre,'') + ' ' + COALESCE(p.Apellido1,'') + ' ' + COALESCE(p.Apellido2,''))) AS NombreCompleto,
    c.FechaIngreso,
    c.SalarioBase,
    c.Estado
FROM rrhh.colaborador c
LEFT JOIN rrhh.persona p ON p.Cedula = c.Persona_Cedula1
ORDER BY c.idColaborador ASC;";

            await using var cmd = new SqlCommand(sql, con);
            await using var rd = await cmd.ExecuteReaderAsync();
            while (await rd.ReadAsync())
            {
                var estadoBytes = (byte[])rd.GetValue(5);
                var activo = estadoBytes.Length > 0 && (estadoBytes[0] == 0x41 || estadoBytes[0] == 0x01);
                if (!incluirInactivos && !activo) continue;

                rows.Add(new ColaboradorLiteDto
                {
                    IdColaborador = rd.GetInt32(0),
                    Cedula = rd.GetInt64(1),
                    NombreCompleto = rd.IsDBNull(2) ? string.Empty : rd.GetString(2),
                    FechaIngreso = Convert.ToDateTime(rd.GetValue(3), _cr),
                    SalarioMensual = Convert.ToDecimal(rd.GetValue(4), _cr),
                    EstadoTexto = activo ? "Activo" : "Inactivo"
                });
            }

            return rows;
        }

        public async Task<(bool ok, string? error, LiquidacionCalculoDto? dto)> CalcularAsync(
            int colabId,
            long cedula,
            int tipoLiquidacionId,
            DateTime fechaLiquidacion,
            int vacacionesPendientesDias,
            bool incluyePreaviso,
            bool incluyeCesantia)
        {
            fechaLiquidacion = fechaLiquidacion.Date;
            vacacionesPendientesDias = Math.Max(0, vacacionesPendientesDias);

            try
            {
                await using var con = new SqlConnection(_cs);
                await con.OpenAsync();

                // 1) Datos base del colaborador
                const string sqlBase = @"
SELECT
    c.FechaIngreso,
    c.SalarioBase,
    LTRIM(RTRIM(COALESCE(p.Nombre,'') + ' ' + COALESCE(p.Apellido1,'') + ' ' + COALESCE(p.Apellido2,''))) AS NombreCompleto,
    tl.Descrpcion
FROM rrhh.colaborador c
LEFT JOIN rrhh.persona p ON p.Cedula = c.Persona_Cedula1
LEFT JOIN rrhh.tipoliquidacion tl ON tl.idLiquidacion = @tipo
WHERE c.idColaborador = @colabId AND c.Persona_Cedula1 = @cedula;";

                DateTime fechaIngreso;
                decimal salarioMensual;
                string nombre;
                string tipoDesc;

                await using (var cmdB = new SqlCommand(sqlBase, con))
                {
                    cmdB.Parameters.AddWithValue("@tipo", tipoLiquidacionId);
                    cmdB.Parameters.AddWithValue("@colabId", colabId);
                    cmdB.Parameters.AddWithValue("@cedula", cedula);

                    await using var rd = await cmdB.ExecuteReaderAsync();
                    if (!await rd.ReadAsync())
                        return (false, "No se encontró el colaborador con ese Id/Cédula.", null);

                    fechaIngreso = Convert.ToDateTime(rd.GetValue(0), _cr);
                    salarioMensual = Convert.ToDecimal(rd.GetValue(1), _cr);
                    nombre = rd.IsDBNull(2) ? string.Empty : rd.GetString(2);
                    tipoDesc = rd.IsDBNull(3) ? string.Empty : rd.GetString(3);
                }

                if (fechaLiquidacion < fechaIngreso)
                    return (false, "La fecha de liquidación no puede ser menor que la fecha de ingreso.", null);

                // 2) Promedio mensual últimos 6 meses (según guía MTSS)
                var ini6 = fechaLiquidacion.AddMonths(-6);
                var (total6m, meses6m) = await GetTotalesNominaAsync(con, colabId, cedula, ini6, fechaLiquidacion);
                decimal promedioMensual6m;
                if (meses6m <= 0)
                {
                    promedioMensual6m = salarioMensual;
                    meses6m = 0;
                }
                else
                {
                    promedioMensual6m = Decimal.Round(total6m / meses6m, 2);
                }

                var salarioDiario = Decimal.Round(promedioMensual6m / 30m, 6);

                // 3) Días de preaviso (0 / 7 / 15 / 30)
                var mesesServicio = MesesEntre(fechaIngreso, fechaLiquidacion);
                var preavisoDias = CalcularDiasPreaviso(mesesServicio);

                // 4) Días de cesantía (tabla art. 29 / Ley 7983)
                var cesantiaDias = CalcularDiasCesantia(mesesServicio);

                // 5) Aguinaldo proporcional (ventana Dec 1 - fecha liquidación, dividido entre 12)
                var iniAguinaldo = (fechaLiquidacion.Month >= 12)
                    ? new DateTime(fechaLiquidacion.Year, 12, 1)
                    : new DateTime(fechaLiquidacion.Year - 1, 12, 1);

                var (totalAgu, _) = await GetTotalesNominaAsync(con, colabId, cedula, iniAguinaldo, fechaLiquidacion);
                var aguinaldoProporcional = Decimal.Round(totalAgu / 12m, 2);

                // 6) Vacaciones pendientes (ingresadas manualmente)
                var vacacionesMonto = Decimal.Round(salarioDiario * vacacionesPendientesDias, 2);

                // 7) Montos
                var preavisoMonto = incluyePreaviso ? Decimal.Round(salarioDiario * preavisoDias, 2) : 0m;
                var cesantiaMonto = incluyeCesantia ? Decimal.Round(salarioDiario * cesantiaDias, 2) : 0m;

                var total = Decimal.Round(preavisoMonto + cesantiaMonto + aguinaldoProporcional + vacacionesMonto, 2);

                var dto = new LiquidacionCalculoDto
                {
                    ColaboradorId = colabId,
                    Cedula = cedula,
                    NombreCompleto = nombre,
                    FechaIngreso = fechaIngreso,
                    FechaLiquidacion = fechaLiquidacion,
                    TipoLiquidacionId = tipoLiquidacionId,
                    TipoDescripcion = tipoDesc,

                    PromedioMensual6m = promedioMensual6m,
                    SalarioDiario = salarioDiario,

                    PreavisoDias = preavisoDias,
                    PreavisoMonto = preavisoMonto,

                    CesantiaDias = cesantiaDias,
                    CesantiaMonto = cesantiaMonto,

                    AguinaldoProporcional = aguinaldoProporcional,

                    VacacionesDias = vacacionesPendientesDias,
                    VacacionesMonto = vacacionesMonto,

                    Total = total,

                    IncluyePreaviso = incluyePreaviso,
                    IncluyeCesantia = incluyeCesantia
                };

                return (true, null, dto);
            }
            catch (Exception ex)
            {
                return (false, ex.Message, null);
            }
        }

        public async Task<(bool ok, string? error)> GuardarAsync(LiquidacionCalculoDto dto, bool sobrescribir)
        {
            await using var con = new SqlConnection(_cs);
            await con.OpenAsync();
            await using var tx = await con.BeginTransactionAsync();

            try
            {
                // ¿Existe una liquidación igual (misma fecha y tipo) para el colaborador?
                const string selExist = @"
SELECT TOP(1) l.idLiquidacion
FROM rrhh.liquidacion l
WHERE l.Colaborador_idColaborador = @colabId
  AND l.Colaborador_Persona_Cedula1 = @cedula
  AND l.Fechaliquidacion = @fecha
  AND l.TipoLiquidacion_idLiquidacion = @tipo
ORDER BY l.idLiquidacion DESC;";

                int? idExist = null;
                await using (var cmdE = new SqlCommand(selExist, con, (SqlTransaction)tx))
                {
                    cmdE.Parameters.AddWithValue("@colabId", dto.ColaboradorId);
                    cmdE.Parameters.AddWithValue("@cedula", dto.Cedula);
                    cmdE.Parameters.AddWithValue("@fecha", dto.FechaLiquidacion.Date);
                    cmdE.Parameters.AddWithValue("@tipo", dto.TipoLiquidacionId);

                    var v = await cmdE.ExecuteScalarAsync();
                    if (v != null && v != DBNull.Value)
                        idExist = Convert.ToInt32(v, _cr);
                }

                if (idExist.HasValue && !sobrescribir)
                    return (false, "Ya existe una liquidación para ese colaborador/fecha/tipo. Active 'Sobrescribir' si desea reemplazarla.");

                if (idExist.HasValue)
                {
                    const string upd = @"
UPDATE rrhh.liquidacion
SET MontoLiquidacion = @monto
WHERE idLiquidacion = @id;";

                    await using var cmdU = new SqlCommand(upd, con, (SqlTransaction)tx);
                    cmdU.Parameters.AddWithValue("@monto", dto.Total);
                    cmdU.Parameters.AddWithValue("@id", idExist.Value);
                    await cmdU.ExecuteNonQueryAsync();
                }
                else
                {
                    const string selMax = "SELECT ISNULL(MAX(idLiquidacion), 0) FROM rrhh.liquidacion;";
                    int nextId;
                    await using (var cmdM = new SqlCommand(selMax, con, (SqlTransaction)tx))
                    {
                        nextId = Convert.ToInt32(await cmdM.ExecuteScalarAsync(), _cr) + 1;
                    }

                    const string ins = @"
INSERT INTO rrhh.liquidacion
(idLiquidacion, MontoLiquidacion, Fechaliquidacion, TipoLiquidacion_idLiquidacion, Colaborador_idColaborador, Colaborador_Persona_Cedula1)
VALUES
(@id, @monto, @fecha, @tipo, @colabId, @cedula);";

                    await using var cmdI = new SqlCommand(ins, con, (SqlTransaction)tx);
                    cmdI.Parameters.AddWithValue("@id", nextId);
                    cmdI.Parameters.AddWithValue("@monto", dto.Total);
                    cmdI.Parameters.AddWithValue("@fecha", dto.FechaLiquidacion.Date);
                    cmdI.Parameters.AddWithValue("@tipo", dto.TipoLiquidacionId);
                    cmdI.Parameters.AddWithValue("@colabId", dto.ColaboradorId);
                    cmdI.Parameters.AddWithValue("@cedula", dto.Cedula);
                    await cmdI.ExecuteNonQueryAsync();
                }

                await tx.CommitAsync();
                return (true, null);
            }
            catch (Exception ex)
            {
                await tx.RollbackAsync();
                return (false, ex.Message);
            }
        }

        public async Task<List<LiquidacionHistDto>> GetHistorialAsync(int colabId, long cedula)
        {
            await using var con = new SqlConnection(_cs);
            await con.OpenAsync();

            const string sql = @"
SELECT
    l.idLiquidacion,
    l.Fechaliquidacion,
    tl.Descrpcion,
    l.MontoLiquidacion
FROM rrhh.liquidacion l
LEFT JOIN rrhh.tipoliquidacion tl ON tl.idLiquidacion = l.TipoLiquidacion_idLiquidacion
WHERE l.Colaborador_idColaborador = @colabId AND l.Colaborador_Persona_Cedula1 = @cedula
ORDER BY l.Fechaliquidacion DESC, l.idLiquidacion DESC;";

            await using var cmd = new SqlCommand(sql, con);
            cmd.Parameters.AddWithValue("@colabId", colabId);
            cmd.Parameters.AddWithValue("@cedula", cedula);

            var list = new List<LiquidacionHistDto>();
            await using var rd = await cmd.ExecuteReaderAsync();
            while (await rd.ReadAsync())
            {
                list.Add(new LiquidacionHistDto
                {
                    IdLiquidacion = rd.GetInt32(0),
                    FechaLiquidacion = Convert.ToDateTime(rd.GetValue(1), _cr),
                    Tipo = rd.IsDBNull(2) ? string.Empty : rd.GetString(2),
                    Monto = Convert.ToDecimal(rd.GetValue(3), _cr)
                });
            }

            return list;
        }

        // =========================
        // Helpers
        // =========================
        private static int MesesEntre(DateTime inicio, DateTime fin)
        {
            // Cuenta meses completos aproximados (sin meterse en días exactos) para reglas 3/6/12.
            var months = (fin.Year - inicio.Year) * 12 + (fin.Month - inicio.Month);
            if (fin.Day < inicio.Day) months--; // si no ha cumplido el día del mes, no cuenta el mes actual
            return Math.Max(0, months);
        }

        private static int CalcularDiasPreaviso(int mesesServicio)
        {
            // Guía MTSS: <3 meses: 0; 3-6: 7; 6-12: 15; >=12: 30.
            if (mesesServicio < 3) return 0;
            if (mesesServicio < 6) return 7;
            if (mesesServicio < 12) return 15;
            return 30;
        }

        private static decimal CalcularDiasCesantia(int mesesServicio)
        {
            if (mesesServicio < 3) return 0m;
            if (mesesServicio < 6) return 7m;
            if (mesesServicio < 12) return 14m;

            // > 1 año: tabla. Se reconoce un máximo de 8 años.
            // Nota: la tabla oficial continúa a partir del año 9, pero la misma guía indica tope de 8 años.
            var tabla = new Dictionary<int, decimal>
            {
                [1] = 19.5m,
                [2] = 20m,
                [3] = 20.5m,
                [4] = 21m,
                [5] = 21.24m,
                [6] = 21.5m,
                [7] = 22m,
                [8] = 22m,
                [9] = 22m,
                [10] = 21.5m,
                [11] = 21m,
                [12] = 20.5m,
                [13] = 20m
            };

            var fullYears = mesesServicio / 12; // al menos 1
            var remMonths = mesesServicio % 12;

            var yearsRecognized = Math.Min(fullYears, 8);
            decimal dias = 0m;

            // Suma años completos reconocidos
            for (var y = 1; y <= yearsRecognized; y++)
            {
                dias += tabla[y];
            }

            // Si tiene fracción superior a 6 meses y aún no llegó al tope de 8, se suma 1 año adicional
            if (fullYears < 8 && remMonths > 6)
            {
                var nextYear = yearsRecognized + 1;
                if (tabla.TryGetValue(nextYear, out var add))
                    dias += add;
            }

            return Decimal.Round(dias, 2);
        }

        private async Task<(decimal total, int meses)> GetTotalesNominaAsync(SqlConnection con, int colabId, long cedula, DateTime ini, DateTime fin)
        {
            const string sql = @"
SELECT
    SUM(ISNULL(n.salarioBase,0) + ISNULL(n.HorasExtras,0)) AS Total,
    COUNT(DISTINCT (YEAR(n.FechaPago) * 100 + MONTH(n.FechaPago))) AS Meses
FROM rrhh.nomina n
WHERE n.Colaborador_idColaborador = @colabId
  AND n.Colaborador_Persona_Cedula1 = @cedula
  AND n.FechaPago >= @ini AND n.FechaPago <= @fin;";

            await using var cmd = new SqlCommand(sql, con);
            cmd.Parameters.AddWithValue("@colabId", colabId);
            cmd.Parameters.AddWithValue("@cedula", cedula);
            cmd.Parameters.AddWithValue("@ini", ini.Date);
            cmd.Parameters.AddWithValue("@fin", fin.Date);

            await using var rd = await cmd.ExecuteReaderAsync();
            if (!await rd.ReadAsync()) return (0m, 0);

            var total = rd.IsDBNull(0) ? 0m : Convert.ToDecimal(rd.GetValue(0), _cr);
            var meses = rd.IsDBNull(1) ? 0 : Convert.ToInt32(rd.GetValue(1), _cr);
            return (total, meses);
        }
    }
}
