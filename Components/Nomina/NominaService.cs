using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using System.Data;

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
        public bool Activo { get; set; }
        public string EstadoTexto { get; set; } = "Activo";
    }

    public sealed class NominaService
    {
        private readonly string _cs;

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
WHERE n.PeriodoInicio = @ini
  AND n.PeriodoFinaliza = @fin
ORDER BY n.Colaborador_idColaborador ASC;";

            await using var cmd = new SqlCommand(sql, con);
            cmd.Parameters.AddWithValue("@ini", inicio);
            cmd.Parameters.AddWithValue("@fin", fin);

            return await ReadNominaAsync(cmd);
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

            return await ReadNominaAsync(cmd);
        }

        // -------------------------
        // CÁLCULO MASIVO (ADMIN)
        // -------------------------
        public async Task<(bool ok, string? error)> CalcularPlanillaMasivoAsync(DateTime inicio, DateTime fin, DateTime fechaPago, bool sobrescribir)
        {
            inicio = inicio.Date;
            fin = fin.Date;
            fechaPago = fechaPago.Date;

            var diasPeriodo = (fin - inicio).Days + 1;
            if (diasPeriodo <= 0) return (false, "El período es inválido (Fecha final < Fecha inicio).");

            await using var con = new SqlConnection(_cs);
            await con.OpenAsync();

            await using var tx = await con.BeginTransactionAsync();

            try
            {
                // Se filtra solo colaboradores activos. Si en tu BD el activo NO es 0x41, se ajusta aquí.
                var estadoActivo = new byte[] { 0x41 };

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
                    // 1) Días trabajados en el período (se usa rrhh.horario)
                    var diasTrabajados = await GetDiasTrabajadosAsync(con, (SqlTransaction)tx, c.colabId, c.cedula, inicio, fin);

                    // 2) Salario base del período (quincenal)
                    //    Se calcula baseQuincena = salarioMensual / 2
                    //    y luego se prorratea por días trabajados / días del período.
                    var baseQuincena = Decimal.Round(c.salarioMensual / 2m, 2);

                    decimal salarioBasePeriodo;
                    if (diasTrabajados <= 0) salarioBasePeriodo = 0m;
                    else salarioBasePeriodo = Decimal.Round(baseQuincena * diasTrabajados / diasPeriodo, 2);

                    // 3) Horas extra (monto). Si no se calcula aún, queda 0.
                    var horasExtraMonto = 0m;

                    var salarioBruto = Decimal.Round(salarioBasePeriodo + horasExtraMonto, 2);

                    // 4) Deducciones
                    var ccss = CalcularCcss(salarioBruto);
                    var renta = CalcularRenta(salarioBruto);
                    var permisosSinGoce = 0m;

                    var deducciones = Decimal.Round(ccss + renta + permisosSinGoce, 2);

                    // 5) Neto no puede ser negativo
                    var neto = Decimal.Round(salarioBruto - deducciones, 2);
                    if (neto < 0m) neto = 0m;

                    var feriados = 0;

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

        private static async Task<int> GetDiasTrabajadosAsync(SqlConnection con, SqlTransaction tx, int colabId, long cedula, DateTime ini, DateTime fin)
        {
            const string sql = @"
SELECT COUNT(DISTINCT h.FechaInicio)
FROM rrhh.horario h
WHERE h.Colaborador_idColaborador = @colabId
  AND h.Colaborador_Persona_Cedula1 = @cedula
  AND h.FechaInicio BETWEEN @ini AND @fin;";

            await using var cmd = new SqlCommand(sql, con, tx);
            cmd.Parameters.AddWithValue("@colabId", colabId);
            cmd.Parameters.AddWithValue("@cedula", cedula);
            cmd.Parameters.AddWithValue("@ini", ini);
            cmd.Parameters.AddWithValue("@fin", fin);

            return Convert.ToInt32(await cmd.ExecuteScalarAsync());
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
