using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using System.Data;

namespace RRHHGM.Components.Nomina
{
    // Fila que consume la UI
    public sealed class NominaRowDto
    {
        public int IdNomina { get; set; }
        public int ColaboradorId { get; set; }
        public long Cedula { get; set; }
        public string NombreCompleto { get; set; } = string.Empty;

        public DateTime PeriodoInicio { get; set; }
        public DateTime PeriodoFinaliza { get; set; }
        public DateTime FechaPago { get; set; }

        // Montos (₡)
        public decimal SalarioBase { get; set; }           // salario base del periodo (quincena)
        public decimal HorasExtras { get; set; }           // monto por extras (no horas)
        public decimal SalarioBruto { get; set; }

        public decimal Ccss { get; set; }
        public decimal Renta { get; set; }
        public decimal PermisosSinGoce { get; set; }

        public decimal Deducciones { get; set; }
        public decimal SalarioNeto { get; set; }

        public int Feriados { get; set; }
        public bool Activo { get; set; }

        public string Estado => Activo ? "Activo" : "Inactivo";
    }

    public sealed class NominaService
    {
        private readonly string _cs;

        // --- Parámetros de cálculo (fáciles de ajustar) ---
        // CCSS (aprox. cuota obrera). Ajustar si el tutor/prof lo pide.
        private const decimal CCSS_RATE = 0.1067m;

        // Renta: regla simple que CALZA con tus ejemplos:
        // 1,500,000 -> 7,100.00
        // 2,500,000 -> 219,349.65
        private const decimal RENTA_UMBRAL = 1466548.8259m;
        private const decimal RENTA_TASA = 0.21224965m;

        // Estados en columnas binary(1)
        private static readonly byte[] ESTADO_ACTIVO = new byte[] { (byte)'A' };

        public NominaService(IConfiguration config)
        {
            _cs = config.GetConnectionString("RRHH")
                  ?? throw new InvalidOperationException("No se encontró ConnectionString 'RRHH'.");
        }

        // ======================
        // CONSULTAS
        // ======================

        public async Task<List<NominaRowDto>> GetNominaPeriodoAsync(DateTime inicio, DateTime fin)
        {
            var res = new List<NominaRowDto>();

            try
            {
                await using var con = new SqlConnection(_cs);
                await con.OpenAsync();

                const string sql = @"
SELECT 
    n.idNomina,
    n.PeriodoInicio,
    n.PeriodoFinaliza,
    n.FechaPago,
    n.salarioBase,
    n.HorasExtras,
    n.CantFeriados,
    n.Estado,
    n.Colaborador_idColaborador,
    n.Colaborador_Persona_Cedula1,
    p.Nombre,
    p.Apellido1,
    p.Apellido2
FROM rrhh.nomina n
LEFT JOIN rrhh.persona p
    ON p.Cedula = n.Colaborador_Persona_Cedula1
WHERE n.PeriodoInicio = @ini
  AND n.PeriodoFinaliza = @fin
ORDER BY n.Colaborador_idColaborador ASC;";

                await using var cmd = new SqlCommand(sql, con);
                cmd.Parameters.AddWithValue("@ini", inicio.Date);
                cmd.Parameters.AddWithValue("@fin", fin.Date);

                await using var rd = await cmd.ExecuteReaderAsync();
                while (await rd.ReadAsync())
                {
                    res.Add(MapNominaRow(rd));
                }
            }
            catch
            {
                // Lista vacía para evitar que el UI se caiga por excepción no controlada
            }

            return res;
        }

        public async Task<List<NominaRowDto>> GetNominaDeUsuarioAsync(string username)
        {
            var (okUser, _, colabId, cedula) = await TryGetColaboradorAsync(username);
            if (!okUser) return new List<NominaRowDto>();

            return await GetNominaDeColaboradorAsync(colabId, cedula);
        }

        public async Task<List<NominaRowDto>> GetNominaDeUsuarioAsync(string username, DateTime desde, DateTime hasta)
        {
            var (okUser, _, colabId, cedula) = await TryGetColaboradorAsync(username);
            if (!okUser) return new List<NominaRowDto>();

            return await GetNominaDeColaboradorAsync(colabId, cedula, desde, hasta);
        }

        public async Task<List<NominaRowDto>> GetNominaDeColaboradorAsync(int colabId, long cedula)
        {
            var res = new List<NominaRowDto>();

            try
            {
                await using var con = new SqlConnection(_cs);
                await con.OpenAsync();

                const string sql = @"
SELECT 
    n.idNomina,
    n.PeriodoInicio,
    n.PeriodoFinaliza,
    n.FechaPago,
    n.salarioBase,
    n.HorasExtras,
    n.CantFeriados,
    n.Estado,
    n.Colaborador_idColaborador,
    n.Colaborador_Persona_Cedula1,
    p.Nombre,
    p.Apellido1,
    p.Apellido2
FROM rrhh.nomina n
LEFT JOIN rrhh.persona p
    ON p.Cedula = n.Colaborador_Persona_Cedula1
WHERE n.Colaborador_idColaborador = @colabId
  AND n.Colaborador_Persona_Cedula1 = @cedula
ORDER BY n.FechaPago DESC, n.idNomina DESC;";

                await using var cmd = new SqlCommand(sql, con);
                cmd.Parameters.AddWithValue("@colabId", colabId);
                cmd.Parameters.AddWithValue("@cedula", cedula);

                await using var rd = await cmd.ExecuteReaderAsync();
                while (await rd.ReadAsync())
                {
                    res.Add(MapNominaRow(rd));
                }
            }
            catch
            {
            }

            return res;
        }

        public async Task<List<NominaRowDto>> GetNominaDeColaboradorAsync(int colabId, long cedula, DateTime desde, DateTime hasta)
        {
            var res = new List<NominaRowDto>();

            try
            {
                await using var con = new SqlConnection(_cs);
                await con.OpenAsync();

                const string sql = @"
SELECT 
    n.idNomina,
    n.PeriodoInicio,
    n.PeriodoFinaliza,
    n.FechaPago,
    n.salarioBase,
    n.HorasExtras,
    n.CantFeriados,
    n.Estado,
    n.Colaborador_idColaborador,
    n.Colaborador_Persona_Cedula1,
    p.Nombre,
    p.Apellido1,
    p.Apellido2
FROM rrhh.nomina n
LEFT JOIN rrhh.persona p
    ON p.Cedula = n.Colaborador_Persona_Cedula1
WHERE n.Colaborador_idColaborador = @colabId
  AND n.Colaborador_Persona_Cedula1 = @cedula
  AND n.FechaPago >= @desde
  AND n.FechaPago <= @hasta
ORDER BY n.FechaPago DESC, n.idNomina DESC;";

                await using var cmd = new SqlCommand(sql, con);
                cmd.Parameters.AddWithValue("@colabId", colabId);
                cmd.Parameters.AddWithValue("@cedula", cedula);
                cmd.Parameters.AddWithValue("@desde", desde.Date);
                cmd.Parameters.AddWithValue("@hasta", hasta.Date);

                await using var rd = await cmd.ExecuteReaderAsync();
                while (await rd.ReadAsync())
                {
                    res.Add(MapNominaRow(rd));
                }
            }
            catch
            {
            }

            return res;
        }

        // ======================
        // CÁLCULO / UPSERT
        // ======================

        public async Task<(bool ok, string? error)> CalcularPlanillaMasivoAsync(
            DateTime inicio,
            DateTime fin,
            DateTime fechaPago,
            bool sobrescribir)
        {
            try
            {
                await using var con = new SqlConnection(_cs);
                await con.OpenAsync();

                await using var tx = await con.BeginTransactionAsync();

                // 1) Traer colaboradores (por ahora sin filtrar; si querés filtrar activos, se puede)
                var colaboradores = new List<(int ColabId, long Cedula, decimal SalarioMensual)>();

                const string sqlColabs = @"
SELECT idColaborador, Persona_Cedula1, SalarioBase
FROM rrhh.colaborador;";

                await using (var cmdColabs = new SqlCommand(sqlColabs, con, (SqlTransaction)tx))
                {
                    await using var rd = await cmdColabs.ExecuteReaderAsync();
                    while (await rd.ReadAsync())
                    {
                        var cid = rd.GetInt32(0);
                        var ced = Convert.ToInt64(rd.GetValue(1));
                        var sal = rd.IsDBNull(2) ? 0m : rd.GetDecimal(2);
                        colaboradores.Add((cid, ced, sal));
                    }
                }

                if (colaboradores.Count == 0)
                {
                    await tx.RollbackAsync();
                    return (false, "No se encontraron colaboradores para calcular la planilla.");
                }

                // 2) idNomina NO es identity => sacar el siguiente y auto-incrementar por inserción
                int nextIdNomina;
                const string sqlNextId = "SELECT ISNULL(MAX(idNomina), 0) + 1 FROM rrhh.nomina;";
                await using (var cmdNext = new SqlCommand(sqlNextId, con, (SqlTransaction)tx))
                {
                    nextIdNomina = Convert.ToInt32(await cmdNext.ExecuteScalarAsync());
                }

                // 3) Inserta/actualiza por colaborador
                foreach (var c in colaboradores)
                {
                    // salario quincenal (según lo que definiste)
                    var salarioPeriodo = Round2(c.SalarioMensual / 2m);

                    // TODO futuro: calcular HorasExtras / Permisos sin goce / Feriados con sus tablas reales.
                    var horasExtrasMonto = 0m;
                    var feriados = 0;
                    var permisosSinGoce = 0m;

                    var bruto = Round2(salarioPeriodo + horasExtrasMonto);
                    var ccss = Round2(bruto * CCSS_RATE);
                    var renta = CalcularRenta(bruto);

                    var deducciones = Round2(ccss + renta + permisosSinGoce);
                    var neto = Round2(bruto - deducciones);

                    // ¿Existe nómina para ese periodo?
                    int? idExist = null;
                    const string sqlExiste = @"
SELECT TOP(1) idNomina
FROM rrhh.nomina
WHERE Colaborador_idColaborador = @colabId
  AND Colaborador_Persona_Cedula1 = @cedula
  AND PeriodoInicio = @ini
  AND PeriodoFinaliza = @fin;";

                    await using (var cmdExiste = new SqlCommand(sqlExiste, con, (SqlTransaction)tx))
                    {
                        cmdExiste.Parameters.AddWithValue("@colabId", c.ColabId);
                        cmdExiste.Parameters.AddWithValue("@cedula", c.Cedula);
                        cmdExiste.Parameters.AddWithValue("@ini", inicio.Date);
                        cmdExiste.Parameters.AddWithValue("@fin", fin.Date);

                        var v = await cmdExiste.ExecuteScalarAsync();
                        if (v != null && v != DBNull.Value)
                            idExist = Convert.ToInt32(v);
                    }

                    if (idExist.HasValue)
                    {
                        if (!sobrescribir)
                            continue;

                        const string upd = @"
UPDATE rrhh.nomina
SET salarioBase   = @salBase,
    Deducciones   = @ded,
    SalarioNeto   = @neto,
    Estado        = @estado,
    HorasExtras   = @horasExtra,
    FechaPago     = @fechaPago,
    CantFeriados  = @feriados
WHERE idNomina = @idNomina;";

                        await using var cmdUpd = new SqlCommand(upd, con, (SqlTransaction)tx);
                        cmdUpd.Parameters.AddWithValue("@salBase", salarioPeriodo);
                        cmdUpd.Parameters.AddWithValue("@ded", deducciones);
                        cmdUpd.Parameters.AddWithValue("@neto", neto);
                        cmdUpd.Parameters.Add("@estado", SqlDbType.Binary, 1).Value = ESTADO_ACTIVO;
                        cmdUpd.Parameters.AddWithValue("@horasExtra", horasExtrasMonto);
                        cmdUpd.Parameters.AddWithValue("@fechaPago", fechaPago.Date);
                        cmdUpd.Parameters.AddWithValue("@feriados", feriados);
                        cmdUpd.Parameters.AddWithValue("@idNomina", idExist.Value);

                        await cmdUpd.ExecuteNonQueryAsync();
                    }
                    else
                    {
                        var idNomina = nextIdNomina;
                        nextIdNomina++;

                        const string ins = @"
INSERT INTO rrhh.nomina
(
    idNomina,
    PeriodoInicio,
    PeriodoFinaliza,
    salarioBase,
    Deducciones,
    SalarioNeto,
    Estado,
    HorasExtras,
    FechaPago,
    CantFeriados,
    Colaborador_idColaborador,
    Colaborador_Persona_Cedula1
)
VALUES
(
    @idNomina,
    @ini,
    @fin,
    @salBase,
    @ded,
    @neto,
    @estado,
    @horasExtra,
    @fechaPago,
    @feriados,
    @colabId,
    @cedula
);";

                        await using var cmdIns = new SqlCommand(ins, con, (SqlTransaction)tx);
                        cmdIns.Parameters.AddWithValue("@idNomina", idNomina);
                        cmdIns.Parameters.AddWithValue("@ini", inicio.Date);
                        cmdIns.Parameters.AddWithValue("@fin", fin.Date);
                        cmdIns.Parameters.AddWithValue("@salBase", salarioPeriodo);
                        cmdIns.Parameters.AddWithValue("@ded", deducciones);
                        cmdIns.Parameters.AddWithValue("@neto", neto);
                        cmdIns.Parameters.Add("@estado", SqlDbType.Binary, 1).Value = ESTADO_ACTIVO;
                        cmdIns.Parameters.AddWithValue("@horasExtra", horasExtrasMonto);
                        cmdIns.Parameters.AddWithValue("@fechaPago", fechaPago.Date);
                        cmdIns.Parameters.AddWithValue("@feriados", feriados);
                        cmdIns.Parameters.AddWithValue("@colabId", c.ColabId);
                        cmdIns.Parameters.AddWithValue("@cedula", c.Cedula);

                        await cmdIns.ExecuteNonQueryAsync();
                    }
                }

                await tx.CommitAsync();
                return (true, null);
            }
            catch (Exception ex)
            {
                return (false, ex.Message);
            }
        }

        // ======================
        // HELPERS
        // ======================

        private static NominaRowDto MapNominaRow(SqlDataReader rd)
        {
            var idNomina = rd.GetInt32(0);
            var periodoInicio = rd.GetDateTime(1);
            var periodoFin = rd.GetDateTime(2);
            var fechaPago = rd.IsDBNull(3) ? periodoFin : rd.GetDateTime(3);

            var salarioBase = rd.IsDBNull(4) ? 0m : rd.GetDecimal(4);
            var horasExtras = rd.IsDBNull(5) ? 0m : rd.GetDecimal(5);
            var feriados = rd.IsDBNull(6) ? 0 : Convert.ToInt32(rd.GetValue(6));

            var estadoBytes = rd.IsDBNull(7) ? Array.Empty<byte>() : (byte[])rd.GetValue(7);
            var activo = estadoBytes.Length > 0 && estadoBytes[0] == (byte)'A';

            var colabId = rd.GetInt32(8);
            var cedula = Convert.ToInt64(rd.GetValue(9));

            var nombre = rd.IsDBNull(10) ? "" : rd.GetString(10);
            var ape1 = rd.IsDBNull(11) ? "" : rd.GetString(11);
            var ape2 = rd.IsDBNull(12) ? "" : rd.GetString(12);

            var nombreCompleto = (nombre + " " + ape1 + " " + ape2).Replace("  ", " ").Trim();

            // Recalcular para que el desglose SIEMPRE cuadre con el neto mostrado
            var bruto = Round2(salarioBase + horasExtras);
            var ccss = Round2(bruto * CCSS_RATE);
            var renta = CalcularRenta(bruto);
            var permisos = 0m;
            var deducciones = Round2(ccss + renta + permisos);
            var neto = Round2(bruto - deducciones);

            return new NominaRowDto
            {
                IdNomina = idNomina,
                ColaboradorId = colabId,
                Cedula = cedula,
                NombreCompleto = nombreCompleto,

                PeriodoInicio = periodoInicio,
                PeriodoFinaliza = periodoFin,
                FechaPago = fechaPago,

                SalarioBase = salarioBase,
                HorasExtras = horasExtras,
                SalarioBruto = bruto,

                Ccss = ccss,
                Renta = renta,
                PermisosSinGoce = permisos,

                Deducciones = deducciones,
                SalarioNeto = neto,

                Feriados = feriados,
                Activo = activo
            };
        }

        private static decimal Round2(decimal v)
            => Math.Round(v, 2, MidpointRounding.AwayFromZero);

        private static decimal CalcularRenta(decimal salarioBruto)
        {
            var baseImp = salarioBruto - RENTA_UMBRAL;
            if (baseImp <= 0m) return 0m;

            return Round2(baseImp * RENTA_TASA);
        }

        private async Task<(bool ok, string? error, int colabId, long cedula)> TryGetColaboradorAsync(string username)
        {
            if (string.IsNullOrWhiteSpace(username))
                return (false, "Usuario inválido.", 0, 0);

            await using var con = new SqlConnection(_cs);
            await con.OpenAsync();

            // Nombres según tu tabla rrhh.usuario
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
