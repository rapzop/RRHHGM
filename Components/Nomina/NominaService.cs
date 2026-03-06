using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Threading.Tasks;

namespace RRHHGM.Components.Nomina
{
    // DTO que usa la UI (Admin/Colaborador)
    public sealed class NominaRowDto
    {
        public int IdNomina { get; set; }

        public int ColaboradorId { get; set; }
        public long Cedula { get; set; }

        public string NombreCompleto { get; set; } = string.Empty;

        public DateTime PeriodoInicio { get; set; }
        public DateTime PeriodoFinaliza { get; set; }
        public DateTime FechaPago { get; set; }

        // Montos
        public decimal SalarioBase { get; set; }          // salario base del período (ya proporcional si aplica)
        public decimal HorasExtras { get; set; }          // monto (si no se usa aún, queda 0)
        public decimal SalarioBruto { get; set; }         // SalarioBase + HorasExtras

        public decimal Ccss { get; set; }
        public decimal Renta { get; set; }
        public decimal PermisosSinGoce { get; set; }      // si no se calcula aún, queda 0 (o se deriva del resto)
        public decimal Deducciones { get; set; }          // total deducciones guardadas en BD
        public decimal SalarioNeto { get; set; }          // guardado en BD (o recalculado y clamped)

        public int Feriados { get; set; }                 // CantFeriados

        // ====== Detalle calculado (no requiere cambios de BD) ======
        public int DiasLaborables { get; set; }           // L-V dentro del período
        public int DiasTrabajados { get; set; }           // días con horas marcadas (>0)
        public int DiasFaltados { get; set; }             // días laborables sin marca y sin feriado/incapacidad/permiso

        public int DiasIncapConGoce { get; set; }
        public int DiasIncapSinGoce { get; set; }

        public int DiasPermisoConGoce { get; set; }
        public int DiasPermisoSinGoce { get; set; }

        public decimal HorasEsperadas { get; set; }       // DiasLaborables * 8
        public decimal HorasTrabajadas { get; set; }      // suma de HorasTotales del horario (cap 8 por día)
        public decimal HorasPagadas { get; set; }         // incluye feriados + goce (cap 8 por día)

        public bool Activo { get; set; }
        public string EstadoTexto { get; set; } = "Activo";
    }

    public sealed class NominaService
    {
        private readonly string _cs;

        // Columnas reales para rrhh.horesextras (se detectan dinámicamente con sys.columns)
        private string _heColabIdCol = "Colaborador_idColaborador";
        private string _heCedulaCol = "Colaborador_Persona_Cedula1";

        // Cache de tabla/columna de feriados (se detecta dinámicamente igual que en Vacaciones)
        private (string schema, string table, string dateColumn)? _feriados;

        // Estados (ASCII) utilizados en tablas de solicitudes
        private static readonly byte[] ESTADO_A = new byte[] { 0x41 }; // 'A' Aprobado/Activo

        public NominaService(IConfiguration config)
        {
            _cs = config.GetConnectionString("RRHH")
                  ?? throw new InvalidOperationException("No se encontró ConnectionString 'RRHH'.");
        }

        // -------------------------
        // CONSULTAS (ADMIN)
        // -------------------------
        public async Task<List<NominaRowDto>> GetNominaPeriodoAsync(DateTime inicio, DateTime fin)
        {
            inicio = inicio.Date;
            fin = fin.Date;

            await using var con = new SqlConnection(_cs);
            await con.OpenAsync();

            // No mostrar colaboradores inactivos en nómina (requisito tutor)
            const string sql = @"
SELECT
    n.idNomina,
    n.Colaborador_idColaborador,
    n.Colaborador_Persona_Cedula1,
    ISNULL(p.Nombre,'') AS Nombre,
    ISNULL(p.Apellido1,'') AS Apellido1,
    ISNULL(p.Apellido2,'') AS Apellido2,
    n.PeriodoInicio,
    n.PeriodoFinaliza,
    n.FechaPago,
    n.salarioBase,
    n.HorasExtras,
    n.Deducciones,
    n.SalarioNeto,
    n.CantFeriados,
    n.Estado
FROM rrhh.nomina n
INNER JOIN rrhh.colaborador c
    ON c.idColaborador = n.Colaborador_idColaborador
   AND c.Persona_Cedula1 = n.Colaborador_Persona_Cedula1
LEFT JOIN rrhh.persona p ON p.Cedula = n.Colaborador_Persona_Cedula1
WHERE n.PeriodoInicio = @ini
  AND n.PeriodoFinaliza = @fin
  AND c.Estado = @estadoActivo
ORDER BY n.Colaborador_idColaborador ASC;";

            await using var cmd = new SqlCommand(sql, con);
            cmd.Parameters.AddWithValue("@ini", inicio);
            cmd.Parameters.AddWithValue("@fin", fin);

            cmd.Parameters.Add("@estadoActivo", SqlDbType.Binary, 1).Value = ESTADO_A;

            var list = await ReadNominaAsync(cmd);
            await FillDetallesAsync(con, null, list);
            return list;
        }

        // -------------------------
        // CONSULTAS (COLABORADOR)
        // -------------------------
        public async Task<List<NominaRowDto>> GetNominaDeUsuarioAsync(string username)
        {
            var (okUser, _, colabId, cedula) = await TryGetColaboradorAsync(username);
            if (!okUser) return new List<NominaRowDto>();

            await using var con = new SqlConnection(_cs);
            await con.OpenAsync();

            const string sql = @"
SELECT
    n.idNomina,
    n.Colaborador_idColaborador,
    n.Colaborador_Persona_Cedula1,
    ISNULL(p.Nombre,'') AS Nombre,
    ISNULL(p.Apellido1,'') AS Apellido1,
    ISNULL(p.Apellido2,'') AS Apellido2,
    n.PeriodoInicio,
    n.PeriodoFinaliza,
    n.FechaPago,
    n.salarioBase,
    n.HorasExtras,
    n.Deducciones,
    n.SalarioNeto,
    n.CantFeriados,
    n.Estado
FROM rrhh.nomina n
LEFT JOIN rrhh.persona p ON p.Cedula = n.Colaborador_Persona_Cedula1
WHERE n.Colaborador_idColaborador = @colabId
  AND n.Colaborador_Persona_Cedula1 = @cedula
ORDER BY n.FechaPago DESC, n.PeriodoInicio DESC;";

            await using var cmd = new SqlCommand(sql, con);
            cmd.Parameters.AddWithValue("@colabId", colabId);
            cmd.Parameters.AddWithValue("@cedula", cedula);

            var list = await ReadNominaAsync(cmd);
            await FillDetallesAsync(con, null, list);
            return list;
        }

        // -------------------------
        // CÁLCULO MASIVO (ADMIN)
        // -------------------------
        public async Task<(bool ok, string? error)> CalcularPlanillaMasivoAsync(DateTime inicio, DateTime fin, DateTime fechaPago, bool sobrescribir)
        {
            inicio = inicio.Date;
            fin = fin.Date;
            fechaPago = fechaPago.Date;

            // Regla del proyecto (según tutor): no permitir calcular planillas de meses pasados.
            // El cálculo se realiza únicamente dentro del mes actual (quincena / fin de mes).
            var hoy = DateTime.Today;
            if (inicio.Year != hoy.Year || inicio.Month != hoy.Month ||
                fin.Year != hoy.Year || fin.Month != hoy.Month ||
                fechaPago.Year != hoy.Year || fechaPago.Month != hoy.Month)
            {
                return (false, "Solo se permite calcular planilla dentro del mes actual.");
            }

            var diasPeriodo = (fin - inicio).Days + 1;
            if (diasPeriodo <= 0) return (false, "El período es inválido (Fecha final < Fecha inicio).");

            await using var con = new SqlConnection(_cs);
            await con.OpenAsync();

            // Detectar columnas reales de rrhh.horesextras para sumar horas aprobadas
            try
            {
                await DetectarColumnasHorasExtraAsync(con);
            }
            catch
            {
                // Si falla, se continúa (el monto de horas extra quedará en 0).
            }

            await using var tx = await con.BeginTransactionAsync();

            try
            {
                // Se filtra solo colaboradores activos. Si en tu BD el activo NO es 0x41, se ajusta aquí.
                var estadoActivo = ESTADO_A;

                const string sqlColabs = @"
SELECT c.idColaborador, c.Persona_Cedula1, c.SalarioBase
FROM rrhh.colaborador c
WHERE c.Estado = @estadoActivo
ORDER BY c.idColaborador ASC;";

                var colabs = new List<(int colabId, long cedula, decimal salarioMensual)>();

                await using (var cmdCol = new SqlCommand(sqlColabs, con, (SqlTransaction)tx))
                {
                    cmdCol.Parameters.Add("@estadoActivo", SqlDbType.Binary, 1).Value = estadoActivo;

                    await using var rd = await cmdCol.ExecuteReaderAsync();
                    while (await rd.ReadAsync())
                    {
                        var colabId = Convert.ToInt32(rd.GetValue(0));
                        var cedula = Convert.ToInt64(rd.GetValue(1));
                        var salarioMensual = Convert.ToDecimal(rd.GetValue(2));
                        colabs.Add((colabId, cedula, salarioMensual));
                    }
                }

                // El siguiente idNomina se calcula porque NO es identity (IsIdentity = 0).
                const string selMax = @"SELECT ISNULL(MAX(idNomina), 0) FROM rrhh.nomina;";
                int nextId;
                await using (var cmdMax = new SqlCommand(selMax, con, (SqlTransaction)tx))
                {
                    nextId = Convert.ToInt32(await cmdMax.ExecuteScalarAsync()) + 1;
                }

                foreach (var c in colabs)
                {
                    // ===== Requisito tutor =====
                    // Horas reales 1..8 (o 0) según HorasTotales en rrhh.horario.
                    // Feriados se pagan sin marca si caen en día laborable.
                    // Incapacidades se separan con/sin goce.
                    // Permisos se separan con/sin goce.

                    var det = await GetDetallePeriodoAsync(con, (SqlTransaction)tx, c.colabId, c.cedula, inicio, fin);

                    // Salario base por horas pagadas (permite 1..8 horas por día).
                    var salarioBasePeriodo = Decimal.Round(
                        CalcularSalarioBasePorHoras(c.salarioMensual, det.HorasPagadasPorDia),
                        2);

                    // 3) Horas extra (monto)
                    //    Se toma rrhh.horesextras (Estado = 'A') dentro del periodo.
                    //    Monto = horasAprobadas * tarifaHora * 1.5
                    var horasExtraAprobadas = 0m;
                    try
                    {
                        horasExtraAprobadas = await GetHorasExtraAprobadasAsync(con, (SqlTransaction)tx, inicio, fin, c.colabId, c.cedula);
                    }
                    catch
                    {
                        horasExtraAprobadas = 0m;
                    }

                    var horasExtraMonto = Decimal.Round(
                        CalcularMontoHorasExtra(c.salarioMensual, inicio.Year, inicio.Month, horasExtraAprobadas),
                        2);

                    var salarioBruto = Decimal.Round(salarioBasePeriodo + horasExtraMonto, 2);

                    // 4) Deducciones
                    var ccss = CalcularCcss(salarioBruto);
                    var renta = CalcularRenta(salarioBruto);
                    var permisosSinGoce = 0m;

                    var deducciones = Decimal.Round(ccss + renta + permisosSinGoce, 2);

                    // 5) Neto no puede ser negativo
                    var neto = Decimal.Round(salarioBruto - deducciones, 2);
                    if (neto < 0m) neto = 0m;

                    var feriados = det.Feriados;

                    // 6) ¿Existe ya nómina para ese colaborador y período?
                    const string selExist = @"
SELECT TOP(1) idNomina
FROM rrhh.nomina
WHERE Colaborador_idColaborador = @colabId
  AND Colaborador_Persona_Cedula1 = @cedula
  AND PeriodoInicio = @ini
  AND PeriodoFinaliza = @fin;";

                    int? idExist = null;
                    await using (var cmdExist = new SqlCommand(selExist, con, (SqlTransaction)tx))
                    {
                        cmdExist.Parameters.AddWithValue("@colabId", c.colabId);
                        cmdExist.Parameters.AddWithValue("@cedula", c.cedula);
                        cmdExist.Parameters.AddWithValue("@ini", inicio);
                        cmdExist.Parameters.AddWithValue("@fin", fin);

                        var v = await cmdExist.ExecuteScalarAsync();
                        if (v != null && v != DBNull.Value)
                            idExist = Convert.ToInt32(v);
                    }

                    if (idExist.HasValue && !sobrescribir)
                    {
                        // Si no se permite sobrescribir, se ignora el registro existente.
                        continue;
                    }

                    if (idExist.HasValue)
                    {
                        const string upd = @"
UPDATE rrhh.nomina
SET PeriodoInicio = @ini,
    PeriodoFinaliza = @fin,
    salarioBase = @salBase,
    Deducciones = @ded,
    SalarioNeto = @neto,
    Estado = @estado,
    HorasExtras = @horasExtra,
    FechaPago = @fechaPago,
    CantFeriados = @feriados
WHERE idNomina = @idNomina;";

                        await using var cmdUpd = new SqlCommand(upd, con, (SqlTransaction)tx);
                        cmdUpd.Parameters.AddWithValue("@ini", inicio);
                        cmdUpd.Parameters.AddWithValue("@fin", fin);
                        cmdUpd.Parameters.AddWithValue("@salBase", salarioBasePeriodo);
                        cmdUpd.Parameters.AddWithValue("@ded", deducciones);
                        cmdUpd.Parameters.AddWithValue("@neto", neto);
                        cmdUpd.Parameters.Add("@estado", SqlDbType.Binary, 1).Value = estadoActivo;
                        cmdUpd.Parameters.AddWithValue("@horasExtra", horasExtraMonto);
                        cmdUpd.Parameters.AddWithValue("@fechaPago", fechaPago);
                        cmdUpd.Parameters.AddWithValue("@feriados", feriados);
                        cmdUpd.Parameters.AddWithValue("@idNomina", idExist.Value);

                        await cmdUpd.ExecuteNonQueryAsync();
                    }
                    else
                    {
                        const string ins = @"
INSERT INTO rrhh.nomina
(idNomina, PeriodoInicio, PeriodoFinaliza, salarioBase, Deducciones, SalarioNeto, Estado, HorasExtras, FechaPago, CantFeriados, Colaborador_idColaborador, Colaborador_Persona_Cedula1)
VALUES
(@idNomina, @ini, @fin, @salBase, @ded, @neto, @estado, @horasExtra, @fechaPago, @feriados, @colabId, @cedula);";

                        await using var cmdIns = new SqlCommand(ins, con, (SqlTransaction)tx);
                        cmdIns.Parameters.AddWithValue("@idNomina", nextId++);
                        cmdIns.Parameters.AddWithValue("@ini", inicio);
                        cmdIns.Parameters.AddWithValue("@fin", fin);
                        cmdIns.Parameters.AddWithValue("@salBase", salarioBasePeriodo);
                        cmdIns.Parameters.AddWithValue("@ded", deducciones);
                        cmdIns.Parameters.AddWithValue("@neto", neto);
                        cmdIns.Parameters.Add("@estado", SqlDbType.Binary, 1).Value = estadoActivo;
                        cmdIns.Parameters.AddWithValue("@horasExtra", horasExtraMonto);
                        cmdIns.Parameters.AddWithValue("@fechaPago", fechaPago);
                        cmdIns.Parameters.AddWithValue("@feriados", feriados);
                        cmdIns.Parameters.AddWithValue("@colabId", c.colabId);
                        cmdIns.Parameters.AddWithValue("@cedula", c.cedula);

                        await cmdIns.ExecuteNonQueryAsync();
                    }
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

        // -------------------------
        // HELPERS
        // -------------------------
        private static decimal CalcularCcss(decimal salarioBruto)
        {
            // Se usa 10.67% (ejemplo: 450,000 -> 48,015)
            return Decimal.Round(salarioBruto * 0.1067m, 2);
        }

        private static decimal CalcularRenta(decimal salarioBruto)
        {
            // Esta versión deja renta en 0 para salarios bajos
            // y aplica una retención simple para poder probar el requisito.
            // Si más adelante se requiere la tabla progresiva oficial, se reemplaza aquí.
            const decimal umbral = 1466549m;
            const decimal tasa = 0.21224965m;

            if (salarioBruto <= umbral) return 0m;

            return Decimal.Round((salarioBruto - umbral) * tasa, 2);
        }

        // =========================
        // Horas extra (monto)
        // =========================

        private static decimal CalcularMontoHorasExtra(decimal salarioMensual, int year, int month, decimal horasExtraAprobadas)
        {
            if (horasExtraAprobadas <= 0m) return 0m;
            if (salarioMensual <= 0m) return 0m;

            var diasLaborables = ContarDiasLaborablesMes(year, month);
            if (diasLaborables <= 0) return 0m;

            var horasBaseMes = diasLaborables * 8m;
            if (horasBaseMes <= 0m) return 0m;

            var tarifaHora = salarioMensual / horasBaseMes;
            const decimal factorExtra = 1.5m;
            return horasExtraAprobadas * tarifaHora * factorExtra;
        }

        private static int ContarDiasLaborablesMes(int year, int month)
        {
            var ini = new DateTime(year, month, 1);
            var fin = ini.AddMonths(1).AddDays(-1);
            var c = 0;
            for (var d = ini; d <= fin; d = d.AddDays(1))
            {
                if (d.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday) continue;
                c++;
            }
            return c;
        }

        // =========================
        // Cálculo detallado por horas/días
        // =========================

        private sealed class NominaDetalle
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

            // Mapa día->horas pagadas para calcular salario por mes (maneja rangos que crucen mes)
            public Dictionary<DateTime, decimal> HorasPagadasPorDia { get; } = new();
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
            // Rate por MES: salarioMensual / (días laborables del mes * 8)
            // Luego se multiplica por horas pagadas de cada día.
            var cacheDiasMes = new Dictionary<(int y, int m), int>();

            decimal total = 0m;
            foreach (var kv in horasPagadasPorDia)
            {
                var day = kv.Key;
                var horas = kv.Value;

                if (horas <= 0m) continue;

                var key = (day.Year, day.Month);
                if (!cacheDiasMes.TryGetValue(key, out var diasMes))
                {
                    diasMes = CountLaborablesEnMes(day.Year, day.Month);
                    if (diasMes <= 0) diasMes = 1;
                    cacheDiasMes[key] = diasMes;
                }

                var rateHora = salarioMensual / (diasMes * 8m);
                total += rateHora * horas;
            }

            return total;
        }

        private async Task FillDetallesAsync(SqlConnection con, SqlTransaction? tx, List<NominaRowDto> rows)
        {
            if (rows.Count == 0) return;

            foreach (var r in rows)
            {
                var det = await GetDetallePeriodoAsync(con, tx, r.ColaboradorId, r.Cedula, r.PeriodoInicio, r.PeriodoFinaliza);
                r.DiasLaborables = det.DiasLaborables;
                r.DiasTrabajados = det.DiasTrabajados;
                r.DiasFaltados = det.DiasFaltados;

                r.DiasIncapConGoce = det.DiasIncapConGoce;
                r.DiasIncapSinGoce = det.DiasIncapSinGoce;

                r.DiasPermisoConGoce = det.DiasPermisoConGoce;
                r.DiasPermisoSinGoce = det.DiasPermisoSinGoce;

                r.Feriados = det.Feriados;

                r.HorasEsperadas = det.HorasEsperadas;
                r.HorasTrabajadas = det.HorasTrabajadas;
                r.HorasPagadas = det.HorasPagadas;
            }
        }

        private async Task<NominaDetalle> GetDetallePeriodoAsync(SqlConnection con, SqlTransaction? tx, int colabId, long cedula, DateTime ini, DateTime fin)
        {
            ini = ini.Date;
            fin = fin.Date;

            var det = new NominaDetalle();

            // 1) Feriados (set de fechas)
            var feriadosSet = await GetFeriadosSetAsync(con, tx, ini, fin);

            // 2) Horario: fecha -> horas trabajadas
            var horasPorDia = await GetHorasHorarioAsync(con, tx, colabId, cedula, ini, fin);

            // 3) Permisos aprobados: por día (horas) y full day
            var permisos = await GetPermisosAsync(con, tx, colabId, cedula, ini, fin);

            // 4) Incapacidades aprobadas (con/sin goce)
            var incaps = await GetIncapacidadesAsync(con, tx, colabId, cedula, ini, fin);

            for (var d = ini; d <= fin; d = d.AddDays(1))
            {
                var day = d.Date;
                if (!EsLaborable(day)) continue;

                det.DiasLaborables++;
                det.HorasEsperadas += 8m;

                var esFeriado = feriadosSet.Contains(day);
                if (esFeriado)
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
                    // Incapacidad sin goce: no se paga.
                    continue;
                }

                // Permisos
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

                // Horas trabajadas reales del horario
                var horasTrabajo = horasPorDia.TryGetValue(day, out var h) ? h : 0m;
                horasTrabajo = Cap8(horasTrabajo);
                if (horasTrabajo > 0m)
                {
                    det.DiasTrabajados++;
                    det.HorasTrabajadas += horasTrabajo;
                }

                // Permisos parciales: si son con goce, suman horas pagadas
                var horasPagadasDia = horasTrabajo;
                if (perm.horasConGoce > 0m)
                {
                    // Cuenta el día como permiso con goce (parcial)
                    det.DiasPermisoConGoce++;
                    horasPagadasDia = Cap8(horasPagadasDia + perm.horasConGoce);
                }

                if (perm.horasSinGoce > 0m)
                {
                    // Cuenta el día como permiso sin goce (parcial)
                    det.DiasPermisoSinGoce++;
                }

                // Permiso sin goce parcial no suma; reduce pago de manera natural si no trabajó esas horas.

                horasPagadasDia = Cap8(horasPagadasDia);
                det.HorasPagadas += horasPagadasDia;
                det.HorasPagadasPorDia[day] = horasPagadasDia;

                // Faltas: día laborable sin marca y sin cobertura (feriado/incapacidad/permiso)
                if (horasTrabajo <= 0m && horasPagadasDia <= 0m && !tienePermiso)
                {
                    // Si no hay permiso parcial con goce y no hay horas, cuenta como falta
                    det.DiasFaltados++;
                }
            }

            // Redondeos finales
            det.HorasEsperadas = Decimal.Round(det.HorasEsperadas, 2);
            det.HorasTrabajadas = Decimal.Round(det.HorasTrabajadas, 2);
            det.HorasPagadas = Decimal.Round(det.HorasPagadas, 2);

            return det;
        }

        private async Task<HashSet<DateTime>> GetFeriadosSetAsync(SqlConnection con, SqlTransaction? tx, DateTime ini, DateTime fin)
        {
            var set = new HashSet<DateTime>();

            var fer = await DetectarFeriadosAsync(con, tx);
            if (fer is null) return set;

            var (schema, table, col) = fer.Value;
            var sql = $"SELECT {Quote(col)} FROM {Quote(schema)}.{Quote(table)} WHERE {Quote(col)} >= @ini AND {Quote(col)} <= @fin;";

            await using var cmd = new SqlCommand(sql, con, tx);
            cmd.Parameters.AddWithValue("@ini", ini);
            cmd.Parameters.AddWithValue("@fin", fin);

            await using var rd = await cmd.ExecuteReaderAsync();
            while (await rd.ReadAsync())
            {
                if (!rd.IsDBNull(0))
                {
                    var dt = Convert.ToDateTime(rd.GetValue(0)).Date;
                    set.Add(dt);
                }
            }

            return set;
        }

        private async Task<(string schema, string table, string dateColumn)?> DetectarFeriadosAsync(SqlConnection con, SqlTransaction? tx)
        {
            if (_feriados.HasValue) return _feriados;

            string findTables =
                "SELECT TABLE_SCHEMA, TABLE_NAME " +
                "FROM INFORMATION_SCHEMA.TABLES " +
                "WHERE TABLE_TYPE='BASE TABLE' " +
                "AND (TABLE_SCHEMA IN ('rrhh','dbo')) " +
                "AND (TABLE_NAME LIKE '%feriado%' OR TABLE_NAME LIKE '%feriados%');";

            var candidates = new List<(string schema, string table)>();
            await using (var cmd = new SqlCommand(findTables, con, tx))
            await using (var rd = await cmd.ExecuteReaderAsync())
            {
                while (await rd.ReadAsync())
                    candidates.Add((rd.GetString(0), rd.GetString(1)));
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

        private static string Quote(string name) => $"[{name.Replace("]", "]]")}]";

        // =========================
        // Horas Extra: detección de columnas y sumatoria
        // =========================

        private static byte[] EstadoToDb(string estado)
        {
            if (string.IsNullOrWhiteSpace(estado)) estado = "P";
            var ch = char.ToUpperInvariant(estado[0]);
            return new[] { (byte)ch };
        }

        private async Task DetectarColumnasHorasExtraAsync(SqlConnection con)
        {
            const string sql = @"
SELECT c.name
FROM sys.columns c
JOIN sys.tables t ON c.object_id = t.object_id
JOIN sys.schemas s ON t.schema_id = s.schema_id
WHERE s.name = 'rrhh'
  AND t.name = 'horesextras'
ORDER BY c.column_id;";

            var cols = new List<string>();
            await using (var cmd = new SqlCommand(sql, con))
            await using (var rd = await cmd.ExecuteReaderAsync())
            {
                while (await rd.ReadAsync()) cols.Add(rd.GetString(0));
            }

            var colabId = cols.FirstOrDefault(c => c.Equals("Colaborador_idColaborador", StringComparison.OrdinalIgnoreCase))
                         ?? cols.FirstOrDefault(c => c.EndsWith("_idColaborador", StringComparison.OrdinalIgnoreCase))
                         ?? cols.FirstOrDefault(c => c.Contains("Colaborador", StringComparison.OrdinalIgnoreCase) && c.Contains("id", StringComparison.OrdinalIgnoreCase));

            var cedula = cols.FirstOrDefault(c => c.Equals("Colaborador_Persona_Cedula1", StringComparison.OrdinalIgnoreCase))
                        ?? cols.FirstOrDefault(c => c.EndsWith("Cedula1", StringComparison.OrdinalIgnoreCase))
                        ?? cols.FirstOrDefault(c => c.Contains("Cedula", StringComparison.OrdinalIgnoreCase));

            if (!string.IsNullOrWhiteSpace(colabId)) _heColabIdCol = colabId;
            if (!string.IsNullOrWhiteSpace(cedula)) _heCedulaCol = cedula;
        }

        private async Task<decimal> GetHorasExtraAprobadasAsync(
            SqlConnection con,
            SqlTransaction tx,
            DateTime ini,
            DateTime fin,
            int colabId,
            long cedula)
        {
            var sql = $@"
SELECT SUM(COALESCE(HorasOtorgadas, 0))
FROM rrhh.horesextras
WHERE FechaSolicitud >= @ini AND FechaSolicitud <= @fin
  AND Estado = @estadoA
  AND {Quote(_heColabIdCol)} = @colabId
  AND {Quote(_heCedulaCol)} = @cedula;";

            await using var cmd = new SqlCommand(sql, con, tx);
            cmd.Parameters.AddWithValue("@ini", ini);
            cmd.Parameters.AddWithValue("@fin", fin);
            cmd.Parameters.Add("@estadoA", SqlDbType.Binary, 1).Value = EstadoToDb("A");
            cmd.Parameters.AddWithValue("@colabId", colabId);
            cmd.Parameters.AddWithValue("@cedula", cedula);

            var v = await cmd.ExecuteScalarAsync();
            if (v == null || v == DBNull.Value) return 0m;
            return Convert.ToDecimal(v);
        }

        private async Task<Dictionary<DateTime, decimal>> GetHorasHorarioAsync(SqlConnection con, SqlTransaction? tx, int colabId, long cedula, DateTime ini, DateTime fin)
        {
            var dict = new Dictionary<DateTime, decimal>();

            const string sql = @"
SELECT h.FechaInicio, h.HorasTotales, h.HoraEntrada, h.HoraSalida
FROM rrhh.horario h
WHERE h.Colaborador_idColaborador = @colabId
  AND h.Colaborador_Persona_Cedula1 = @cedula
  AND h.FechaInicio BETWEEN @ini AND @fin;";

            await using var cmd = new SqlCommand(sql, con, tx);
            cmd.Parameters.AddWithValue("@colabId", colabId);
            cmd.Parameters.AddWithValue("@cedula", cedula);
            cmd.Parameters.AddWithValue("@ini", ini);
            cmd.Parameters.AddWithValue("@fin", fin);

            await using var rd = await cmd.ExecuteReaderAsync();
            while (await rd.ReadAsync())
            {
                var fecha = rd.GetDateTime(0).Date;
                decimal horas = 0m;

                // 1) Preferir HorasTotales si existe
                if (!rd.IsDBNull(1))
                {
                    if (rd.GetValue(1) is TimeSpan ts)
                        horas = (decimal)ts.TotalHours;
                    else
                        horas = Convert.ToDecimal(rd.GetValue(1));
                }
                else
                {
                    // 2) Fallback: calcular con HoraEntrada y HoraSalida
                    if (!rd.IsDBNull(2) && !rd.IsDBNull(3)
                        && rd.GetValue(2) is TimeSpan he
                        && rd.GetValue(3) is TimeSpan hs)
                    {
                        var diff = hs - he;
                        if (diff.TotalHours > 0)
                            horas = (decimal)diff.TotalHours;
                    }
                }

                horas = Decimal.Round(Cap8(horas), 2);
                dict[fecha] = horas;
            }

            return dict;
        }

        private async Task<Dictionary<DateTime, (bool fullDayConGoce, bool fullDaySinGoce, decimal horasConGoce, decimal horasSinGoce)>> GetPermisosAsync(
            SqlConnection con, SqlTransaction? tx, int colabId, long cedula, DateTime ini, DateTime fin)
        {
            // Importante: usar tupla *nombrada* para poder acceder a .fullDayConGoce, .horasConGoce, etc.
            var dict = new Dictionary<DateTime, (bool fullDayConGoce, bool fullDaySinGoce, decimal horasConGoce, decimal horasSinGoce)>();

            const string sql = @"
SELECT p.FechaInicio, p.FechaFinaliza, p.DiasPermiso, p.HoraPermiso, p.Estado, p.ConGoceSalarial
FROM rrhh.permiso p
WHERE p.Colaborador_idColaborador = @colabId
  AND p.Colaborador_Persona_Cedula1 = @cedula
  AND p.Estado = @estadoA
  AND p.FechaInicio <= @fin
  AND p.FechaFinaliza >= @ini;";

            await using var cmd = new SqlCommand(sql, con, tx);
            cmd.Parameters.AddWithValue("@colabId", colabId);
            cmd.Parameters.AddWithValue("@cedula", cedula);
            cmd.Parameters.AddWithValue("@ini", ini);
            cmd.Parameters.AddWithValue("@fin", fin);
            cmd.Parameters.Add("@estadoA", SqlDbType.Binary, 1).Value = ESTADO_A;

            await using var rd = await cmd.ExecuteReaderAsync();
            while (await rd.ReadAsync())
            {
                var f1 = rd.GetDateTime(0).Date;
                var f2 = rd.GetDateTime(1).Date;
                var dias = rd.IsDBNull(2) ? 0 : Convert.ToInt32(rd.GetValue(2));

                TimeSpan? horaPerm = null;
                if (!rd.IsDBNull(3))
                {
                    if (rd.GetValue(3) is TimeSpan ts) horaPerm = ts;
                }

                var goce = false;
                if (!rd.IsDBNull(5))
                {
                    var b = (byte[])rd.GetValue(5);
                    var c = b.Length > 0 ? (char)b[0] : 'N';
                    goce = (c == 'S' || c == 's' || c == '1');
                }

                // Full day: si DiasPermiso >= 1
                if (dias >= 1)
                {
                    for (var d = f1; d <= f2; d = d.AddDays(1))
                    {
                        if (d < ini || d > fin) continue;
                        if (!EsLaborable(d)) continue;

                        if (!dict.TryGetValue(d, out var acc)) acc = (false, false, 0m, 0m);
                        if (goce) acc.Item1 = true; else acc.Item2 = true;
                        dict[d] = acc;
                    }
                    continue;
                }

                // Parcial: se aplica solo en FechaInicio
                if (horaPerm.HasValue)
                {
                    var d = f1;
                    if (d < ini || d > fin) continue;
                    if (!EsLaborable(d)) continue;

                    var horas = Cap8((decimal)horaPerm.Value.TotalHours);
                    if (!dict.TryGetValue(d, out var acc)) acc = (false, false, 0m, 0m);
                    if (goce) acc.Item3 += horas; else acc.Item4 += horas;
                    // cap en 8
                    acc.Item3 = Cap8(acc.Item3);
                    acc.Item4 = Cap8(acc.Item4);
                    dict[d] = acc;
                }
            }

            // Normaliza: si hay full day sin goce y full day con goce el mismo día, gana con goce.
            foreach (var k in dict.Keys.ToList())
            {
                var v = dict[k];
                if (v.fullDayConGoce) v.fullDaySinGoce = false;
                dict[k] = v;
            }

            return dict;
        }

        private async Task<Dictionary<DateTime, (bool goce, bool sinGoce)>> GetIncapacidadesAsync(
            SqlConnection con, SqlTransaction? tx, int colabId, long cedula, DateTime ini, DateTime fin)
        {
            var dict = new Dictionary<DateTime, (bool goce, bool sinGoce)>();

            const string sql = @"
SELECT i.fechaInicio, i.fechaFinaliza, i.Estado, ISNULL(t.Descripcion,'') AS TipoDesc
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
            cmd.Parameters.AddWithValue("@ini", ini);
            cmd.Parameters.AddWithValue("@fin", fin);
            cmd.Parameters.Add("@estadoA", SqlDbType.Binary, 1).Value = ESTADO_A;

            await using var rd = await cmd.ExecuteReaderAsync();
            while (await rd.ReadAsync())
            {
                var f1 = rd.GetDateTime(0).Date;
                var f2 = rd.GetDateTime(1).Date;
                var desc = rd.IsDBNull(3) ? "" : rd.GetString(3);

                var sinGoce = desc.ToUpperInvariant().Contains("SIN GOCE");
                var conGoce = !sinGoce;

                for (var d = f1; d <= f2; d = d.AddDays(1))
                {
                    if (d < ini || d > fin) continue;
                    if (!EsLaborable(d)) continue;

                    if (!dict.TryGetValue(d, out var acc)) acc = (false, false);
                    if (conGoce) acc.goce = true;
                    if (sinGoce) acc.sinGoce = true;
                    // Si hay con goce, anula sin goce para ese día
                    if (acc.goce) acc.sinGoce = false;
                    dict[d] = acc;
                }
            }

            return dict;
        }

        private static async Task<List<NominaRowDto>> ReadNominaAsync(SqlCommand cmd)
        {
            var rows = new List<NominaRowDto>();

            await using var rd = await cmd.ExecuteReaderAsync();
            while (await rd.ReadAsync())
            {
                var nombre = $"{rd.GetString(3)} {rd.GetString(4)} {rd.GetString(5)}".Trim();

                var salarioBase = Convert.ToDecimal(rd.GetValue(9));
                var horasExtras = Convert.ToDecimal(rd.GetValue(10));
                var ded = Convert.ToDecimal(rd.GetValue(11));
                var netoDb = Convert.ToDecimal(rd.GetValue(12));

                var bruto = Decimal.Round(salarioBase + horasExtras, 2);

                var ccss = CalcularCcss(bruto);
                var renta = CalcularRenta(bruto);

                // Se deriva permisos sin goce como "restante" del total guardado.
                var permisos = Decimal.Round(ded - ccss - renta, 2);
                if (permisos < 0m) permisos = 0m;

                var neto = netoDb;
                if (neto < 0m) neto = 0m;

                var estadoBytes = (byte[])rd.GetValue(14);
                var activo = estadoBytes.Length > 0 && (estadoBytes[0] == 0x41 || estadoBytes[0] == 0x01);
                var estadoTxt = activo ? "Activo" : "Inactivo";

                rows.Add(new NominaRowDto
                {
                    IdNomina = Convert.ToInt32(rd.GetValue(0)),
                    ColaboradorId = Convert.ToInt32(rd.GetValue(1)),
                    Cedula = Convert.ToInt64(rd.GetValue(2)),
                    NombreCompleto = nombre,

                    PeriodoInicio = rd.GetDateTime(6),
                    PeriodoFinaliza = rd.GetDateTime(7),
                    FechaPago = rd.GetDateTime(8),

                    SalarioBase = salarioBase,
                    HorasExtras = horasExtras,
                    SalarioBruto = bruto,

                    Ccss = ccss,
                    Renta = renta,
                    PermisosSinGoce = permisos,
                    Deducciones = ded,
                    SalarioNeto = neto,

                    Feriados = Convert.ToInt32(rd.GetValue(13)),
                    Activo = activo,
                    EstadoTexto = estadoTxt
                });
            }

            return rows;
        }

        private async Task<(bool ok, string? error, int colabId, long cedula)> TryGetColaboradorAsync(string username)
        {
            if (string.IsNullOrWhiteSpace(username))
                return (false, "Usuario inválido.", 0, 0);

            await using var con = new SqlConnection(_cs);
            await con.OpenAsync();

            const string sql = @"
SELECT TOP(1) u.Colaborador_idColaborador1, u.Colaborador_Persona_Cedula1
FROM rrhh.usuario u
WHERE u.NombreUsuario = @username;";

            await using var cmd = new SqlCommand(sql, con);
            cmd.Parameters.AddWithValue("@username", username);

            await using var rd = await cmd.ExecuteReaderAsync();
            if (!await rd.ReadAsync())
                return (false, "No se encontró el usuario en rrhh.usuario.", 0, 0);

            if (rd.IsDBNull(0) || rd.IsDBNull(1))
                return (false, "El usuario no está ligado a un Colaborador (id/cedula).", 0, 0);

            var colabId = Convert.ToInt32(rd.GetValue(0));
            var cedula = Convert.ToInt64(rd.GetValue(1));
            return (true, null, colabId, cedula);
        }
    }
}
