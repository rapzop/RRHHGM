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

    public sealed class LiquidacionNominaDetalleDto
    {
        public DateTime PeriodoInicio { get; set; }
        public DateTime PeriodoFinaliza { get; set; }

        public int DiasLaborables { get; set; }
        public int DiasTrabajados { get; set; }
        public int DiasFaltados { get; set; }
        public int DiasIncapConGoce { get; set; }
        public int DiasIncapSinGoce { get; set; }
        public int DiasPermisoConGoce { get; set; }
        public int DiasPermisoSinGoce { get; set; }
        public int Feriados { get; set; }

        public decimal HorasTrabajadas { get; set; }
        public decimal HorasPagadas { get; set; }

        public decimal SalarioBasePeriodo { get; set; }
        public decimal HorasExtrasMonto { get; set; }
        public decimal SalarioBruto { get; set; }
        public decimal Ccss { get; set; }
        public decimal Renta { get; set; }
        public decimal PermisosSinGoceMonto { get; set; }
        public decimal Deducciones { get; set; }
        public decimal SalarioNeto { get; set; }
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

        public int VacacionesDisponibles { get; set; }
        public int VacacionesDias { get; set; }
        public decimal VacacionesMonto { get; set; }

        public int PreavisoDias { get; set; }
        public decimal PreavisoMonto { get; set; }

        public decimal CesantiaDias { get; set; }
        public decimal CesantiaMonto { get; set; }
        public bool OtorgaCesantiaPorTipo { get; set; }

        public decimal AguinaldoProporcional { get; set; }
        public decimal MontoNominaPendiente { get; set; }
        public decimal Total { get; set; }

        public bool IncluyePreaviso { get; set; } = true;
        public bool IncluyeCesantia { get; set; } = true;

        public LiquidacionNominaDetalleDto NominaDetalle { get; set; } = new();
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
        private sealed class NominaDetalleInterno
        {
            public int DiasLaborables { get; set; }
            public int DiasTrabajados { get; set; }
            public int DiasFaltados { get; set; }
            public int DiasIncapConGoce { get; set; }
            public int DiasIncapSinGoce { get; set; }
            public int DiasPermisoConGoce { get; set; }
            public int DiasPermisoSinGoce { get; set; }
            public int Feriados { get; set; }
            public decimal HorasEsperadas { get; set; }
            public decimal HorasTrabajadas { get; set; }
            public decimal HorasPagadas { get; set; }
            public Dictionary<DateTime, decimal> HorasPagadasPorDia { get; } = new();
        }

        private readonly string _cs;
        private readonly CultureInfo _cr = new("es-CR");
        private (string schema, string table, string dateColumn)? _feriados;

        private static readonly byte[] EstadoActivo = { (byte)'A' };
        private static readonly byte[] EstadoInactivo = { (byte)'I' };
        private static readonly byte[] EstadoAprobado = { (byte)'A' };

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

            const string sql = @"
SELECT idLiquidacion, Descrpcion
FROM rrhh.tipoliquidacion
ORDER BY idLiquidacion;";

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

        public async Task<List<ColaboradorLiteDto>> GetColaboradoresAsync(bool incluirInactivos = false)
        {
            var rows = new List<ColaboradorLiteDto>();

            await using var con = new SqlConnection(_cs);
            await con.OpenAsync();

            var sql = @"
SELECT
    c.idColaborador,
    c.Persona_Cedula1,
    LTRIM(RTRIM(COALESCE(p.Nombre,'') + ' ' + COALESCE(p.Apellido1,'') + ' ' + COALESCE(p.Apellido2,''))) AS NombreCompleto,
    c.FechaIngreso,
    c.SalarioBase,
    c.Estado
FROM rrhh.colaborador c
LEFT JOIN rrhh.persona p ON p.Cedula = c.Persona_Cedula1
" + (incluirInactivos ? string.Empty : "WHERE c.Estado = @estadoActivo\n") + @"
ORDER BY c.idColaborador ASC;";

            await using var cmd = new SqlCommand(sql, con);
            if (!incluirInactivos)
                cmd.Parameters.Add("@estadoActivo", SqlDbType.Binary, 1).Value = EstadoActivo;

            await using var rd = await cmd.ExecuteReaderAsync();
            while (await rd.ReadAsync())
            {
                var estado = rd.IsDBNull(5) ? Array.Empty<byte>() : (byte[])rd.GetValue(5);
                var activo = estado.Length > 0 && (estado[0] == EstadoActivo[0] || estado[0] == 0x01);
                if (!incluirInactivos && !activo)
                    continue;

                rows.Add(new ColaboradorLiteDto
                {
                    IdColaborador = rd.GetInt32(0),
                    Cedula = Convert.ToInt64(rd.GetValue(1), _cr),
                    NombreCompleto = rd.IsDBNull(2) ? string.Empty : rd.GetString(2),
                    FechaIngreso = Convert.ToDateTime(rd.GetValue(3), _cr),
                    SalarioMensual = Convert.ToDecimal(rd.GetValue(4), _cr),
                    EstadoTexto = activo ? "Activo" : "Inactivo"
                });
            }

            return rows;
        }

        public async Task<int> GetVacacionesDisponiblesAsync(int colabId, long cedula, DateTime fechaCorte)
        {
            await using var con = new SqlConnection(_cs);
            await con.OpenAsync();
            return await GetSaldoVacacionesAsync(con, null, colabId, cedula, fechaCorte.Date);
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

                const string sqlBase = @"
SELECT
    c.FechaIngreso,
    c.SalarioBase,
    LTRIM(RTRIM(COALESCE(p.Nombre,'') + ' ' + COALESCE(p.Apellido1,'') + ' ' + COALESCE(p.Apellido2,''))) AS NombreCompleto,
    tl.Descrpcion
FROM rrhh.colaborador c
LEFT JOIN rrhh.persona p ON p.Cedula = c.Persona_Cedula1
LEFT JOIN rrhh.tipoliquidacion tl ON tl.idLiquidacion = @tipo
WHERE c.idColaborador = @colabId
  AND c.Persona_Cedula1 = @cedula;";

                DateTime fechaIngreso;
                decimal salarioMensual;
                string nombre;
                string tipoDesc;

                await using (var cmdBase = new SqlCommand(sqlBase, con))
                {
                    cmdBase.Parameters.AddWithValue("@tipo", tipoLiquidacionId);
                    cmdBase.Parameters.AddWithValue("@colabId", colabId);
                    cmdBase.Parameters.AddWithValue("@cedula", cedula);

                    await using var rd = await cmdBase.ExecuteReaderAsync();
                    if (!await rd.ReadAsync())
                        return (false, "No se encontró el colaborador con ese Id/Cédula.", null);

                    fechaIngreso = Convert.ToDateTime(rd.GetValue(0), _cr);
                    salarioMensual = Convert.ToDecimal(rd.GetValue(1), _cr);
                    nombre = rd.IsDBNull(2) ? string.Empty : rd.GetString(2);
                    tipoDesc = rd.IsDBNull(3) ? string.Empty : rd.GetString(3);
                }

                if (fechaLiquidacion < fechaIngreso)
                    return (false, "La fecha de liquidación no puede ser menor que la fecha de ingreso.", null);

                var vacacionesDisponibles = await GetSaldoVacacionesAsync(con, null, colabId, cedula, fechaLiquidacion);
                if (vacacionesPendientesDias > vacacionesDisponibles)
                    return (false, $"El colaborador solo tiene {vacacionesDisponibles} día(s) de vacaciones disponible(s).", null);

                var ini6 = fechaLiquidacion.AddMonths(-6);
                var (total6m, meses6m) = await GetTotalesNominaAsync(con, colabId, cedula, ini6, fechaLiquidacion);
                var promedioMensual6m = meses6m <= 0
                    ? salarioMensual
                    : decimal.Round(total6m / meses6m, 2);

                var salarioDiario = decimal.Round(promedioMensual6m / 30m, 6);
                var otorgaCesantia = TipoOtorgaCesantia(tipoDesc);
                incluyeCesantia = otorgaCesantia;

                var mesesServicio = MesesEntre(fechaIngreso, fechaLiquidacion);
                var preavisoDias = CalcularDiasPreaviso(mesesServicio);
                var cesantiaDias = CalcularDiasCesantia(mesesServicio);

                var inicioPeriodoNomina = new DateTime(fechaLiquidacion.Year, fechaLiquidacion.Month, 1);
                var nominaDetalle = await GetDetalleLiquidacionNominaAsync(con, null, colabId, cedula, salarioMensual, inicioPeriodoNomina, fechaLiquidacion);
                var montoNominaPendiente = nominaDetalle.SalarioNeto;

                var iniAguinaldo = fechaLiquidacion.Month >= 12
                    ? new DateTime(fechaLiquidacion.Year, 12, 1)
                    : new DateTime(fechaLiquidacion.Year - 1, 12, 1);

                var (totalAgu, _) = await GetTotalesNominaAsync(con, colabId, cedula, iniAguinaldo, fechaLiquidacion);
                var aguinaldoProporcional = decimal.Round(totalAgu / 12m, 2);

                var vacacionesMonto = decimal.Round(salarioDiario * vacacionesPendientesDias, 2);
                var preavisoMonto = incluyePreaviso ? decimal.Round(salarioDiario * preavisoDias, 2) : 0m;
                var cesantiaMonto = incluyeCesantia ? decimal.Round(salarioDiario * cesantiaDias, 2) : 0m;

                var total = decimal.Round(
                    montoNominaPendiente + preavisoMonto + cesantiaMonto + aguinaldoProporcional + vacacionesMonto,
                    2);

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
                    VacacionesDisponibles = vacacionesDisponibles,
                    VacacionesDias = vacacionesPendientesDias,
                    VacacionesMonto = vacacionesMonto,
                    PreavisoDias = preavisoDias,
                    PreavisoMonto = preavisoMonto,
                    CesantiaDias = cesantiaDias,
                    CesantiaMonto = cesantiaMonto,
                    OtorgaCesantiaPorTipo = otorgaCesantia,
                    AguinaldoProporcional = aguinaldoProporcional,
                    MontoNominaPendiente = montoNominaPendiente,
                    Total = total,
                    IncluyePreaviso = incluyePreaviso,
                    IncluyeCesantia = incluyeCesantia,
                    NominaDetalle = nominaDetalle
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
            var sqlTx = (SqlTransaction)tx;

            try
            {
                const string selExist = @"
SELECT TOP (1) l.idLiquidacion
FROM rrhh.liquidacion l
WHERE l.Colaborador_idColaborador = @colabId
  AND l.Colaborador_Persona_Cedula1 = @cedula
  AND CAST(l.Fechaliquidacion AS date) = @fecha
  AND l.TipoLiquidacion_idLiquidacion = @tipo
ORDER BY l.idLiquidacion DESC;";

                int? idExist = null;
                await using (var cmdExist = new SqlCommand(selExist, con, sqlTx))
                {
                    cmdExist.Parameters.AddWithValue("@colabId", dto.ColaboradorId);
                    cmdExist.Parameters.AddWithValue("@cedula", dto.Cedula);
                    cmdExist.Parameters.AddWithValue("@fecha", dto.FechaLiquidacion.Date);
                    cmdExist.Parameters.AddWithValue("@tipo", dto.TipoLiquidacionId);

                    var val = await cmdExist.ExecuteScalarAsync();
                    if (val is not null && val != DBNull.Value)
                        idExist = Convert.ToInt32(val, _cr);
                }

                if (idExist.HasValue && !sobrescribir)
                    return (false, "Ya existe una liquidación para ese colaborador/fecha/tipo. Active 'Sobrescribir' si desea reemplazarla.");

                if (idExist.HasValue)
                {
                    const string upd = @"
UPDATE rrhh.liquidacion
SET MontoLiquidacion = @monto
WHERE idLiquidacion = @id;";

                    await using var cmdUpd = new SqlCommand(upd, con, sqlTx);
                    cmdUpd.Parameters.AddWithValue("@monto", dto.Total);
                    cmdUpd.Parameters.AddWithValue("@id", idExist.Value);
                    await cmdUpd.ExecuteNonQueryAsync();
                }
                else
                {
                    const string selMax = "SELECT ISNULL(MAX(idLiquidacion), 0) FROM rrhh.liquidacion;";
                    int nextId;
                    await using (var cmdMax = new SqlCommand(selMax, con, sqlTx))
                    {
                        nextId = Convert.ToInt32(await cmdMax.ExecuteScalarAsync(), _cr) + 1;
                    }

                    const string ins = @"
INSERT INTO rrhh.liquidacion
(idLiquidacion, MontoLiquidacion, Fechaliquidacion, TipoLiquidacion_idLiquidacion, Colaborador_idColaborador, Colaborador_Persona_Cedula1)
VALUES
(@id, @monto, @fecha, @tipo, @colabId, @cedula);";

                    await using var cmdIns = new SqlCommand(ins, con, sqlTx);
                    cmdIns.Parameters.AddWithValue("@id", nextId);
                    cmdIns.Parameters.AddWithValue("@monto", dto.Total);
                    cmdIns.Parameters.AddWithValue("@fecha", dto.FechaLiquidacion.Date);
                    cmdIns.Parameters.AddWithValue("@tipo", dto.TipoLiquidacionId);
                    cmdIns.Parameters.AddWithValue("@colabId", dto.ColaboradorId);
                    cmdIns.Parameters.AddWithValue("@cedula", dto.Cedula);
                    await cmdIns.ExecuteNonQueryAsync();
                }

                await DesactivarColaboradorAsync(con, sqlTx, dto.ColaboradorId, dto.Cedula);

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
WHERE l.Colaborador_idColaborador = @colabId
  AND l.Colaborador_Persona_Cedula1 = @cedula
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

        private async Task<LiquidacionNominaDetalleDto> GetDetalleLiquidacionNominaAsync(
            SqlConnection con,
            SqlTransaction? tx,
            int colabId,
            long cedula,
            decimal salarioMensual,
            DateTime inicio,
            DateTime fin)
        {
            var det = await GetDetallePeriodoAsync(con, tx, colabId, cedula, inicio, fin);
            var horasExtraMonto = decimal.Round(
                await GetHorasExtraMontoAsync(con, tx, colabId, cedula, salarioMensual, inicio, fin),
                2);

            var salarioBasePeriodo = decimal.Round(CalcularSalarioBasePorHoras(salarioMensual, det.HorasPagadasPorDia), 2);
            var salarioBruto = decimal.Round(salarioBasePeriodo + horasExtraMonto, 2);
            var ccss = CalcularCcss(salarioBruto);
            var renta = CalcularRenta(salarioBruto, inicio, fin);
            var permisosSinGoceMonto = 0m;
            var deducciones = decimal.Round(ccss + renta + permisosSinGoceMonto, 2);
            var neto = decimal.Round(salarioBruto - deducciones, 2);
            if (neto < 0m) neto = 0m;

            return new LiquidacionNominaDetalleDto
            {
                PeriodoInicio = inicio.Date,
                PeriodoFinaliza = fin.Date,
                DiasLaborables = det.DiasLaborables,
                DiasTrabajados = det.DiasTrabajados,
                DiasFaltados = det.DiasFaltados,
                DiasIncapConGoce = det.DiasIncapConGoce,
                DiasIncapSinGoce = det.DiasIncapSinGoce,
                DiasPermisoConGoce = det.DiasPermisoConGoce,
                DiasPermisoSinGoce = det.DiasPermisoSinGoce,
                Feriados = det.Feriados,
                HorasTrabajadas = decimal.Round(det.HorasTrabajadas, 2),
                HorasPagadas = decimal.Round(det.HorasPagadas, 2),
                SalarioBasePeriodo = salarioBasePeriodo,
                HorasExtrasMonto = horasExtraMonto,
                SalarioBruto = salarioBruto,
                Ccss = ccss,
                Renta = renta,
                PermisosSinGoceMonto = permisosSinGoceMonto,
                Deducciones = deducciones,
                SalarioNeto = neto
            };
        }

        private async Task<NominaDetalleInterno> GetDetallePeriodoAsync(SqlConnection con, SqlTransaction? tx, int colabId, long cedula, DateTime ini, DateTime fin)
        {
            ini = ini.Date;
            fin = fin.Date;

            var det = new NominaDetalleInterno();
            var feriadosSet = await GetFeriadosSetAsync(con, tx, ini, fin);
            var horasPorDia = await GetHorasHorarioAsync(con, tx, colabId, cedula, ini, fin);
            var vacaciones = await GetVacacionesAsync(con, tx, colabId, cedula, ini, fin);
            var permisos = await GetPermisosAsync(con, tx, colabId, cedula, ini, fin);
            var incaps = await GetIncapacidadesAsync(con, tx, colabId, cedula, ini, fin);

            for (var d = ini; d <= fin; d = d.AddDays(1))
            {
                var day = d.Date;
                if (!EsLaborable(day))
                    continue;

                det.DiasLaborables++;
                det.HorasEsperadas += 8m;

                if (feriadosSet.Contains(day))
                {
                    det.Feriados++;
                    det.HorasPagadas += 8m;
                    det.HorasPagadasPorDia[day] = 8m;
                    continue;
                }

                var incGoce = incaps.TryGetValue(day, out var incInfo) && incInfo.goce;
                var incSin = incaps.TryGetValue(day, out incInfo) && incInfo.sinGoce;

                if (incGoce)
                {
                    det.DiasIncapConGoce++;
                    det.HorasPagadas += 8m;
                    det.HorasPagadasPorDia[day] = 8m;
                    continue;
                }
                if (incSin)
                {
                    det.DiasIncapSinGoce++;
                    det.HorasPagadasPorDia[day] = 0m;
                    continue;
                }

                if (vacaciones.Contains(day))
                {
                    det.HorasPagadas += 8m;
                    det.HorasPagadasPorDia[day] = 8m;
                    continue;
                }

                permisos.TryGetValue(day, out var perm);
                var tienePermiso = perm.fullDayConGoce || perm.fullDaySinGoce || perm.horasConGoce > 0m || perm.horasSinGoce > 0m;

                if (perm.fullDayConGoce)
                {
                    det.DiasPermisoConGoce++;
                    det.HorasPagadas += 8m;
                    det.HorasPagadasPorDia[day] = 8m;
                    continue;
                }
                if (perm.fullDaySinGoce)
                {
                    det.DiasPermisoSinGoce++;
                    det.HorasPagadasPorDia[day] = 0m;
                    continue;
                }

                var horasTrabajo = horasPorDia.TryGetValue(day, out var h) ? h : 0m;
                horasTrabajo = Cap8(horasTrabajo);
                if (horasTrabajo > 0m)
                {
                    det.DiasTrabajados++;
                    det.HorasTrabajadas += horasTrabajo;
                }

                var horasPagadasDia = horasTrabajo;
                if (perm.horasConGoce > 0m)
                {
                    det.DiasPermisoConGoce++;
                    horasPagadasDia = Cap8(horasPagadasDia + perm.horasConGoce);
                }

                if (perm.horasSinGoce > 0m)
                    det.DiasPermisoSinGoce++;

                horasPagadasDia = Cap8(horasPagadasDia);
                det.HorasPagadas += horasPagadasDia;
                det.HorasPagadasPorDia[day] = horasPagadasDia;

                if (horasTrabajo <= 0m && horasPagadasDia <= 0m && !tienePermiso)
                    det.DiasFaltados++;
            }

            det.HorasEsperadas = decimal.Round(det.HorasEsperadas, 2);
            det.HorasTrabajadas = decimal.Round(det.HorasTrabajadas, 2);
            det.HorasPagadas = decimal.Round(det.HorasPagadas, 2);
            return det;
        }

        private async Task<HashSet<DateTime>> GetFeriadosSetAsync(SqlConnection con, SqlTransaction? tx, DateTime ini, DateTime fin)
        {
            var set = new HashSet<DateTime>();
            var fer = await DetectarFeriadosAsync(con, tx);
            if (fer is null)
                return set;

            var (schema, table, col) = fer.Value;
            var sql = $"SELECT {Quote(col)} FROM {Quote(schema)}.{Quote(table)} WHERE {Quote(col)} >= @ini AND {Quote(col)} <= @fin;";

            await using var cmd = new SqlCommand(sql, con, tx);
            cmd.Parameters.AddWithValue("@ini", ini.Date);
            cmd.Parameters.AddWithValue("@fin", fin.Date);

            await using var rd = await cmd.ExecuteReaderAsync();
            while (await rd.ReadAsync())
            {
                if (!rd.IsDBNull(0))
                    set.Add(Convert.ToDateTime(rd.GetValue(0), _cr).Date);
            }

            return set;
        }

        private async Task<(string schema, string table, string dateColumn)?> DetectarFeriadosAsync(SqlConnection con, SqlTransaction? tx)
        {
            if (_feriados.HasValue)
                return _feriados;

            const string findTables = @"
SELECT TABLE_SCHEMA, TABLE_NAME
FROM INFORMATION_SCHEMA.TABLES
WHERE TABLE_TYPE = 'BASE TABLE'
  AND TABLE_SCHEMA IN ('rrhh','dbo')
  AND (TABLE_NAME LIKE '%feriado%' OR TABLE_NAME LIKE '%feriados%');";

            var candidates = new List<(string schema, string table)>();
            await using (var cmd = new SqlCommand(findTables, con, tx))
            await using (var rd = await cmd.ExecuteReaderAsync())
            {
                while (await rd.ReadAsync())
                    candidates.Add((rd.GetString(0), rd.GetString(1)));
            }

            foreach (var c in candidates)
            {
                const string findCol = @"
SELECT TOP 1 COLUMN_NAME
FROM INFORMATION_SCHEMA.COLUMNS
WHERE TABLE_SCHEMA = @s
  AND TABLE_NAME = @t
  AND DATA_TYPE IN ('date','datetime','datetime2','smalldatetime')
ORDER BY ORDINAL_POSITION;";

                await using var cmd2 = new SqlCommand(findCol, con, tx);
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

        private async Task<Dictionary<DateTime, decimal>> GetHorasHorarioAsync(SqlConnection con, SqlTransaction? tx, int colabId, long cedula, DateTime ini, DateTime fin)
        {
            var dict = new Dictionary<DateTime, decimal>();

            const string sql = @"
;WITH marcas AS
(
    SELECT
        CONVERT(date, h.FechaInicio) AS Fecha,
        CASE
            WHEN h.HorasTotales IS NOT NULL
                THEN DATEDIFF(SECOND, CAST('00:00:00' AS time), CAST(h.HorasTotales AS time)) / 3600.0
            WHEN h.HoraEntrada IS NOT NULL
             AND h.HoraSalida IS NOT NULL
             AND CAST(h.HoraSalida AS time) > CAST(h.HoraEntrada AS time)
                THEN DATEDIFF(SECOND, CAST(h.HoraEntrada AS time), CAST(h.HoraSalida AS time)) / 3600.0
            ELSE 0.0
        END AS HorasMarca
    FROM rrhh.horario h
    WHERE h.Colaborador_idColaborador = @colabId
      AND h.Colaborador_Persona_Cedula1 = @cedula
      AND CONVERT(date, h.FechaInicio) BETWEEN @ini AND @fin
)
SELECT
    m.Fecha,
    CAST(
        CASE
            WHEN SUM(CASE WHEN m.HorasMarca > 0 THEN m.HorasMarca ELSE 0 END) > 8.0
                THEN 8.0
            ELSE SUM(CASE WHEN m.HorasMarca > 0 THEN m.HorasMarca ELSE 0 END)
        END
    AS decimal(10,2)) AS HorasDia
FROM marcas m
GROUP BY m.Fecha
ORDER BY m.Fecha;";

            await using var cmd = new SqlCommand(sql, con, tx);
            cmd.Parameters.AddWithValue("@colabId", colabId);
            cmd.Parameters.AddWithValue("@cedula", cedula);
            cmd.Parameters.Add("@ini", SqlDbType.Date).Value = ini.Date;
            cmd.Parameters.Add("@fin", SqlDbType.Date).Value = fin.Date;

            await using var rd = await cmd.ExecuteReaderAsync();
            while (await rd.ReadAsync())
            {
                var fecha = rd.GetDateTime(0).Date;
                var horas = rd.IsDBNull(1) ? 0m : Convert.ToDecimal(rd.GetValue(1), _cr);
                horas = decimal.Round(Cap8(horas), 2);
                if (horas > 0m)
                    dict[fecha] = horas;
            }

            return dict;
        }

        private async Task<HashSet<DateTime>> GetVacacionesAsync(SqlConnection con, SqlTransaction? tx, int colabId, long cedula, DateTime ini, DateTime fin)
        {
            var set = new HashSet<DateTime>();

            const string sql = @"
SELECT v.FechaInicio, v.FechaFin
FROM rrhh.vacaciones v
WHERE v.Colaborador_idColaborador = @colabId
  AND v.Colaborador_Persona_Cedula = @cedula
  AND (v.Estado = @estadoA OR v.Estado = 0x01)
  AND v.FechaInicio <= @fin
  AND v.FechaFin >= @ini;";

            await using var cmd = new SqlCommand(sql, con, tx);
            cmd.Parameters.AddWithValue("@colabId", colabId);
            cmd.Parameters.AddWithValue("@cedula", cedula);
            cmd.Parameters.AddWithValue("@ini", ini.Date);
            cmd.Parameters.AddWithValue("@fin", fin.Date);
            cmd.Parameters.Add("@estadoA", SqlDbType.Binary, 1).Value = EstadoAprobado;

            await using var rd = await cmd.ExecuteReaderAsync();
            while (await rd.ReadAsync())
            {
                var f1 = rd.GetDateTime(0).Date;
                var f2 = rd.GetDateTime(1).Date;
                for (var d = f1; d <= f2; d = d.AddDays(1))
                {
                    if (d < ini || d > fin || !EsLaborable(d))
                        continue;
                    set.Add(d);
                }
            }

            return set;
        }

        private async Task<Dictionary<DateTime, (bool fullDayConGoce, bool fullDaySinGoce, decimal horasConGoce, decimal horasSinGoce)>> GetPermisosAsync(
            SqlConnection con, SqlTransaction? tx, int colabId, long cedula, DateTime ini, DateTime fin)
        {
            var dict = new Dictionary<DateTime, (bool fullDayConGoce, bool fullDaySinGoce, decimal horasConGoce, decimal horasSinGoce)>();

            const string sql = @"
SELECT p.FechaInicio, p.FechaFinaliza, p.DiasPermiso, p.HoraPermiso, p.ConGoceSalarial
FROM rrhh.permiso p
WHERE p.Colaborador_idColaborador = @colabId
  AND p.Colaborador_Persona_Cedula1 = @cedula
  AND p.Estado = @estadoA
  AND p.FechaInicio <= @fin
  AND p.FechaFinaliza >= @ini;";

            await using var cmd = new SqlCommand(sql, con, tx);
            cmd.Parameters.AddWithValue("@colabId", colabId);
            cmd.Parameters.AddWithValue("@cedula", cedula);
            cmd.Parameters.AddWithValue("@ini", ini.Date);
            cmd.Parameters.AddWithValue("@fin", fin.Date);
            cmd.Parameters.Add("@estadoA", SqlDbType.Binary, 1).Value = EstadoAprobado;

            await using var rd = await cmd.ExecuteReaderAsync();
            while (await rd.ReadAsync())
            {
                var f1 = rd.GetDateTime(0).Date;
                var f2 = rd.GetDateTime(1).Date;
                var dias = rd.IsDBNull(2) ? 0 : Convert.ToInt32(rd.GetValue(2), _cr);

                TimeSpan? horaPerm = null;
                if (!rd.IsDBNull(3) && rd.GetValue(3) is TimeSpan ts)
                    horaPerm = ts;

                var goce = false;
                if (!rd.IsDBNull(4))
                {
                    var b = (byte[])rd.GetValue(4);
                    var c = b.Length > 0 ? (char)b[0] : 'N';
                    goce = c == 'S' || c == 's' || c == '1';
                }

                if (dias >= 1)
                {
                    for (var d = f1; d <= f2; d = d.AddDays(1))
                    {
                        if (d < ini || d > fin || !EsLaborable(d))
                            continue;

                        if (!dict.TryGetValue(d, out var acc))
                            acc = (false, false, 0m, 0m);

                        if (goce) acc.fullDayConGoce = true;
                        else acc.fullDaySinGoce = true;

                        dict[d] = acc;
                    }
                    continue;
                }

                if (horaPerm.HasValue)
                {
                    var d = f1;
                    if (d < ini || d > fin || !EsLaborable(d))
                        continue;

                    var horas = Cap8((decimal)horaPerm.Value.TotalHours);
                    if (!dict.TryGetValue(d, out var acc))
                        acc = (false, false, 0m, 0m);

                    if (goce) acc.horasConGoce = Cap8(acc.horasConGoce + horas);
                    else acc.horasSinGoce = Cap8(acc.horasSinGoce + horas);

                    dict[d] = acc;
                }
            }

            foreach (var key in dict.Keys.ToList())
            {
                var v = dict[key];
                if (v.fullDayConGoce)
                    v.fullDaySinGoce = false;
                dict[key] = v;
            }

            return dict;
        }

        private async Task<Dictionary<DateTime, (bool goce, bool sinGoce)>> GetIncapacidadesAsync(
            SqlConnection con, SqlTransaction? tx, int colabId, long cedula, DateTime ini, DateTime fin)
        {
            var dict = new Dictionary<DateTime, (bool goce, bool sinGoce)>();

            const string sql = @"
SELECT i.fechaInicio, i.fechaFinaliza, ISNULL(t.Descripcion,'') AS TipoDesc
FROM rrhh.incapacidades i
LEFT JOIN rrhh.TipoIncapacidad t ON t.idIncapacidad = i.TipoIncapacidad_idIncapacidad
WHERE i.Colaborador_idColaborador = @colabId
  AND i.Colaborador_Persona_Cedula1 = @cedula
  AND i.Estado = @estadoA
  AND i.fechaInicio <= @fin
  AND i.fechaFinaliza >= @ini;";

            await using var cmd = new SqlCommand(sql, con, tx);
            cmd.Parameters.AddWithValue("@colabId", colabId);
            cmd.Parameters.AddWithValue("@cedula", cedula);
            cmd.Parameters.AddWithValue("@ini", ini.Date);
            cmd.Parameters.AddWithValue("@fin", fin.Date);
            cmd.Parameters.Add("@estadoA", SqlDbType.Binary, 1).Value = EstadoAprobado;

            await using var rd = await cmd.ExecuteReaderAsync();
            while (await rd.ReadAsync())
            {
                var f1 = rd.GetDateTime(0).Date;
                var f2 = rd.GetDateTime(1).Date;
                var desc = rd.IsDBNull(2) ? string.Empty : rd.GetString(2);

                var sinGoce = desc.ToUpperInvariant().Contains("SIN GOCE");
                var conGoce = !sinGoce;

                for (var d = f1; d <= f2; d = d.AddDays(1))
                {
                    if (d < ini || d > fin || !EsLaborable(d))
                        continue;

                    if (!dict.TryGetValue(d, out var acc))
                        acc = (false, false);

                    if (conGoce) acc.goce = true;
                    if (sinGoce) acc.sinGoce = true;
                    if (acc.goce) acc.sinGoce = false;
                    dict[d] = acc;
                }
            }

            return dict;
        }

        private async Task<int> GetSaldoVacacionesAsync(SqlConnection con, SqlTransaction? tx, int colabId, long cedula, DateTime fechaCorte)
        {
            var fechaIngreso = await GetFechaIngresoAsync(con, tx, colabId, cedula);
            var acumulados = CalcularDiasAcumulados(fechaIngreso, fechaCorte.Date);
            var usados = await GetDiasVacacionesUsadosAsync(con, tx, colabId, cedula, fechaCorte.Date);
            var pendientes = await GetDiasVacacionesPendientesAsync(con, tx, colabId, cedula, fechaCorte.Date);

            return Math.Max(0, acumulados - usados - pendientes);
        }

        private async Task<DateTime> GetFechaIngresoAsync(SqlConnection con, SqlTransaction? tx, int colabId, long cedula)
        {
            const string sql = @"
SELECT TOP 1 FechaIngreso
FROM rrhh.colaborador
WHERE idColaborador = @id
  AND Persona_Cedula1 = @cedula;";

            await using var cmd = tx is null
                ? new SqlCommand(sql, con)
                : new SqlCommand(sql, con, tx);

            cmd.Parameters.AddWithValue("@id", colabId);
            cmd.Parameters.AddWithValue("@cedula", cedula);

            var obj = await cmd.ExecuteScalarAsync();
            if (obj is null || obj is DBNull)
                return DateTime.Today;

            return Convert.ToDateTime(obj, _cr).Date;
        }

        private async Task<int> GetDiasVacacionesUsadosAsync(SqlConnection con, SqlTransaction? tx, int colabId, long cedula, DateTime fechaCorte)
        {
            var y0 = new DateTime(fechaCorte.Year, 1, 1);
            var y1 = y0.AddYears(1);

            const string sql = @"
SELECT COALESCE(SUM(v.CantidadDias),0)
FROM rrhh.vacaciones v
WHERE v.Colaborador_idColaborador = @id
  AND v.Colaborador_Persona_Cedula = @cedula
  AND v.fechaInicio >= @y0
  AND v.fechaInicio < @y1
  AND (v.Estado = @estadoA OR v.Estado = 0x01);";

            await using var cmd = tx is null
                ? new SqlCommand(sql, con)
                : new SqlCommand(sql, con, tx);

            cmd.Parameters.AddWithValue("@id", colabId);
            cmd.Parameters.AddWithValue("@cedula", cedula);
            cmd.Parameters.AddWithValue("@y0", y0);
            cmd.Parameters.AddWithValue("@y1", y1);
            cmd.Parameters.Add("@estadoA", SqlDbType.Binary, 1).Value = EstadoAprobado;

            var obj = await cmd.ExecuteScalarAsync();
            return obj is null || obj is DBNull ? 0 : Convert.ToInt32(obj, _cr);
        }

        private async Task<int> GetDiasVacacionesPendientesAsync(SqlConnection con, SqlTransaction? tx, int colabId, long cedula, DateTime fechaCorte)
        {
            var y0 = new DateTime(fechaCorte.Year, 1, 1);
            var y1 = y0.AddYears(1);

            const string sql = @"
SELECT COALESCE(SUM(v.CantidadDias),0)
FROM rrhh.vacaciones v
WHERE v.Colaborador_idColaborador = @id
  AND v.Colaborador_Persona_Cedula = @cedula
  AND v.FechaSolicitud >= @y0
  AND v.FechaSolicitud < @y1
  AND (v.Estado = @estadoP OR v.Estado = 0x00);";

            await using var cmd = tx is null
                ? new SqlCommand(sql, con)
                : new SqlCommand(sql, con, tx);

            cmd.Parameters.AddWithValue("@id", colabId);
            cmd.Parameters.AddWithValue("@cedula", cedula);
            cmd.Parameters.AddWithValue("@y0", y0);
            cmd.Parameters.AddWithValue("@y1", y1);
            cmd.Parameters.Add("@estadoP", SqlDbType.Binary, 1).Value = new[] { (byte)'P' };

            var obj = await cmd.ExecuteScalarAsync();
            return obj is null || obj is DBNull ? 0 : Convert.ToInt32(obj, _cr);
        }

        private static int CalcularDiasAcumulados(DateTime fechaIngreso, DateTime fechaCorte)
        {
            // Misma regla que VacacionesService:
            // - 1 día por cada mes del año actual.
            // - El mes actual sí cuenta.
            // - Si ingresó después del día 1, el mes de ingreso no cuenta.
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

        private async Task<(decimal total, int meses)> GetTotalesNominaAsync(SqlConnection con, int colabId, long cedula, DateTime ini, DateTime fin)
        {
            const string sql = @"
SELECT
    SUM(ISNULL(n.salarioBase, 0) + ISNULL(n.HorasExtras, 0)) AS Total,
    COUNT(DISTINCT (YEAR(n.FechaPago) * 100 + MONTH(n.FechaPago))) AS Meses
FROM rrhh.nomina n
WHERE n.Colaborador_idColaborador = @colabId
  AND n.Colaborador_Persona_Cedula1 = @cedula
  AND n.FechaPago >= @ini
  AND n.FechaPago <= @fin;";

            await using var cmd = new SqlCommand(sql, con);
            cmd.Parameters.AddWithValue("@colabId", colabId);
            cmd.Parameters.AddWithValue("@cedula", cedula);
            cmd.Parameters.AddWithValue("@ini", ini.Date);
            cmd.Parameters.AddWithValue("@fin", fin.Date);

            await using var rd = await cmd.ExecuteReaderAsync();
            if (!await rd.ReadAsync())
                return (0m, 0);

            var total = rd.IsDBNull(0) ? 0m : Convert.ToDecimal(rd.GetValue(0), _cr);
            var meses = rd.IsDBNull(1) ? 0 : Convert.ToInt32(rd.GetValue(1), _cr);
            return (total, meses);
        }

        private async Task<decimal> GetHorasExtraMontoAsync(
            SqlConnection con,
            SqlTransaction? tx,
            int colabId,
            long cedula,
            decimal salarioMensual,
            DateTime ini,
            DateTime fin)
        {
            const string sql = @"
SELECT
    he.FechaSolicitud,
    he.HorasTrabajo,
    he.HorasOtorgadas,
    he.MontoHoraExtra
FROM rrhh.horesextras he
WHERE he.Colaborador_idColaborador = @colabId
  AND he.Colaborador_Persona_Cedula1 = @cedula
  AND CONVERT(date, he.FechaSolicitud) BETWEEN @ini AND @fin
  AND (he.Estado = @estadoA OR he.Estado = 0x01);";

            decimal total = 0m;

            await using var cmd = new SqlCommand(sql, con, tx);
            cmd.Parameters.AddWithValue("@colabId", colabId);
            cmd.Parameters.AddWithValue("@cedula", cedula);
            cmd.Parameters.AddWithValue("@ini", ini.Date);
            cmd.Parameters.AddWithValue("@fin", fin.Date);
            cmd.Parameters.Add("@estadoA", SqlDbType.Binary, 1).Value = EstadoAprobado;

            await using var rd = await cmd.ExecuteReaderAsync();
            while (await rd.ReadAsync())
            {
                var fecha = rd.GetDateTime(0).Date;
                var horasTrabajo = rd.IsDBNull(1) ? 0m : Convert.ToDecimal(rd.GetValue(1), _cr);
                var horasOtorgadas = rd.IsDBNull(2) ? 0m : Convert.ToDecimal(rd.GetValue(2), _cr);
                var montoRegistrado = rd.IsDBNull(3) ? 0m : Convert.ToDecimal(rd.GetValue(3), _cr);

                var horasAplicables = horasOtorgadas > 0m ? horasOtorgadas : horasTrabajo;
                if (horasAplicables <= 0m)
                    continue;

                var monto = montoRegistrado > 0m
                    ? montoRegistrado
                    : CalcularMontoHoraExtra(salarioMensual, fecha, horasAplicables);

                total += monto;
            }

            return total;
        }

        private static bool TipoOtorgaCesantia(string tipoDescripcion)
        {
            var s = (tipoDescripcion ?? string.Empty).Trim().ToUpperInvariant();
            if (string.IsNullOrWhiteSpace(s))
                return false;
            if (s.Contains("SIN RESPONSABILIDAD"))
                return false;
            return s.Contains("RESPONSABILIDAD");
        }

        private static bool EsLaborable(DateTime d)
            => d.DayOfWeek != DayOfWeek.Saturday && d.DayOfWeek != DayOfWeek.Sunday;

        private static decimal Cap8(decimal h)
        {
            if (h < 0m) return 0m;
            if (h > 8m) return 8m;
            return h;
        }

        private static int CountLaborablesEnMes(int year, int month)
        {
            var first = new DateTime(year, month, 1);
            var last = first.AddMonths(1).AddDays(-1);
            var n = 0;
            for (var d = first; d <= last; d = d.AddDays(1))
                if (EsLaborable(d)) n++;
            return n;
        }

        private static decimal CalcularSalarioBasePorHoras(decimal salarioMensual, Dictionary<DateTime, decimal> horasPagadasPorDia)
        {
            var cacheDiasMes = new Dictionary<(int y, int m), int>();
            decimal total = 0m;

            foreach (var kv in horasPagadasPorDia)
            {
                var day = kv.Key;
                var horas = kv.Value;
                if (horas <= 0m)
                    continue;

                var key = (day.Year, day.Month);
                if (!cacheDiasMes.TryGetValue(key, out var diasMes))
                {
                    diasMes = CountLaborablesEnMes(day.Year, day.Month);
                    if (diasMes <= 0) diasMes = 1;
                    cacheDiasMes[key] = diasMes;
                }

                var tarifaHora = salarioMensual / (diasMes * 8m);
                total += tarifaHora * horas;
            }

            return total;
        }

        private static decimal CalcularTarifaHora(decimal salarioMensual, DateTime fecha)
        {
            var diasMes = CountLaborablesEnMes(fecha.Year, fecha.Month);
            if (diasMes <= 0) diasMes = 1;
            return salarioMensual / (diasMes * 8m);
        }

        private static decimal CalcularMontoHoraExtra(decimal salarioMensual, DateTime fecha, decimal horasExtraOtorgadas)
        {
            if (horasExtraOtorgadas <= 0m)
                return 0m;
            return CalcularTarifaHora(salarioMensual, fecha) * 1.5m * horasExtraOtorgadas;
        }

        private static decimal CalcularCcss(decimal salarioBruto)
            => decimal.Round(salarioBruto * 0.1067m, 2);

        private static decimal CalcularRenta(decimal salarioBrutoPeriodo, DateTime periodoInicio, DateTime periodoFinaliza)
        {
            var ini = periodoInicio.Date;
            var fin = periodoFinaliza.Date;
            if (fin < ini) (ini, fin) = (fin, ini);

            var diasPeriodo = (fin - ini).Days + 1;
            if (diasPeriodo <= 0) diasPeriodo = 1;

            decimal factor;
            if (ini.Year == fin.Year && ini.Month == fin.Month)
            {
                var diasMes = DateTime.DaysInMonth(ini.Year, ini.Month);
                factor = diasMes / (decimal)diasPeriodo;
            }
            else
            {
                factor = diasPeriodo <= 16 ? 2m : 1m;
            }

            if (factor < 1m) factor = 1m;

            var salarioMensualEq = salarioBrutoPeriodo * factor;
            var impuestoMensual = CalcularRentaMensual2026(salarioMensualEq);
            var impuestoPeriodo = impuestoMensual / factor;
            if (impuestoPeriodo < 0m) impuestoPeriodo = 0m;
            return decimal.Round(impuestoPeriodo, 2);
        }

        private static decimal CalcularRentaMensual2026(decimal salarioMensual)
        {
            const decimal t0 = 918000m;
            const decimal t1 = 1347000m;
            const decimal t2 = 2364000m;
            const decimal t3 = 4727000m;

            if (salarioMensual <= t0) return 0m;

            decimal impuesto = 0m;
            var base10 = Math.Min(salarioMensual, t1) - t0;
            if (base10 > 0m) impuesto += base10 * 0.10m;

            if (salarioMensual > t1)
            {
                var base15 = Math.Min(salarioMensual, t2) - t1;
                if (base15 > 0m) impuesto += base15 * 0.15m;
            }

            if (salarioMensual > t2)
            {
                var base20 = Math.Min(salarioMensual, t3) - t2;
                if (base20 > 0m) impuesto += base20 * 0.20m;
            }

            if (salarioMensual > t3)
            {
                var base25 = salarioMensual - t3;
                if (base25 > 0m) impuesto += base25 * 0.25m;
            }

            return impuesto;
        }

        private static int MesesEntre(DateTime inicio, DateTime fin)
        {
            var months = (fin.Year - inicio.Year) * 12 + (fin.Month - inicio.Month);
            if (fin.Day < inicio.Day)
                months--;
            return Math.Max(0, months);
        }

        private static int CalcularDiasPreaviso(int mesesServicio)
        {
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

            var fullYears = mesesServicio / 12;
            var remMonths = mesesServicio % 12;
            var yearsRecognized = Math.Min(fullYears, 8);

            decimal dias = 0m;
            for (var y = 1; y <= yearsRecognized; y++)
                dias += tabla[y];

            if (fullYears < 8 && remMonths > 6)
            {
                var nextYear = yearsRecognized + 1;
                if (tabla.TryGetValue(nextYear, out var add))
                    dias += add;
            }

            return decimal.Round(dias, 2);
        }

        private static async Task DesactivarColaboradorAsync(SqlConnection con, SqlTransaction tx, int colabId, long cedula)
        {
            const string sql = @"
UPDATE rrhh.colaborador
SET Estado = @estadoInactivo
WHERE idColaborador = @colabId
  AND Persona_Cedula1 = @cedula;";

            await using var cmd = new SqlCommand(sql, con, tx);
            cmd.Parameters.Add("@estadoInactivo", SqlDbType.Binary, 1).Value = EstadoInactivo;
            cmd.Parameters.AddWithValue("@colabId", colabId);
            cmd.Parameters.AddWithValue("@cedula", cedula);
            await cmd.ExecuteNonQueryAsync();
        }

        private static string Quote(string name) => $"[{name.Replace("]", "]]")}]";
    }
}
