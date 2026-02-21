using System.Data;
using System.Globalization;
using Microsoft.Data.SqlClient;

namespace RRHHGM.Components.Aguinaldo
{
    public sealed class AguinaldoRowDto
    {
        public int Ano { get; set; }
        public int ColaboradorId { get; set; }
        public long Cedula { get; set; }
        public string NombreCompleto { get; set; } = string.Empty;

        public decimal TotalDevengado { get; set; }
        public int MesesConsiderados { get; set; }

        public decimal MontoCalculado { get; set; }
        public bool ExisteEnBd { get; set; }
        public decimal? MontoGuardado { get; set; }
        public DateTime? FechaPago { get; set; }

        public string EstadoTexto { get; set; } = "Activo";
    }

    public sealed class AguinaldoService
    {
        private readonly string _cs;
        private readonly CultureInfo _cr = new("es-CR");

        public AguinaldoService(IConfiguration configuration)
        {
            _cs = configuration.GetConnectionString("RRHH")
                  ?? configuration.GetConnectionString("DefaultConnection")
                  ?? configuration["ConnectionStrings:RRHH"]
                  ?? configuration["ConnectionStrings:DefaultConnection"]
                  ?? throw new InvalidOperationException("No se encontró ConnectionString RRHH/DefaultConnection.");
        }

        public async Task<List<AguinaldoRowDto>> GetAguinaldoAnoAdminAsync(int ano)
        {
            var ini = new DateTime(ano - 1, 12, 1);
            var fin = new DateTime(ano, 11, 30);

            await using var con = new SqlConnection(_cs);
            await con.OpenAsync();

            // Se calcula total devengado (salarioBase + horasExtras) en la ventana legal (1 dic - 30 nov)
            const string sql = @"
WITH pagos AS (
    SELECT
        n.Colaborador_idColaborador  AS ColabId,
        n.Colaborador_Persona_Cedula1 AS Cedula,
        SUM(ISNULL(n.salarioBase,0) + ISNULL(n.HorasExtras,0)) AS TotalDevengado,
        COUNT(DISTINCT (YEAR(n.FechaPago) * 100 + MONTH(n.FechaPago))) AS Meses
    FROM rrhh.nomina n
    WHERE n.FechaPago >= @ini AND n.FechaPago <= @fin
    GROUP BY n.Colaborador_idColaborador, n.Colaborador_Persona_Cedula1
)
SELECT
    c.idColaborador,
    c.Persona_Cedula1,
    LTRIM(RTRIM(COALESCE(p.Nombre,'') + ' ' + COALESCE(p.Apellido1,'') + ' ' + COALESCE(p.Apellido2,''))) AS NombreCompleto,
    c.Estado,
    ISNULL(pa.TotalDevengado, 0) AS TotalDevengado,
    ISNULL(pa.Meses, 0) AS Meses,
    a.Monto,
    a.FechaPago
FROM rrhh.colaborador c
LEFT JOIN rrhh.persona p ON p.Cedula = c.Persona_Cedula1
LEFT JOIN pagos pa ON pa.ColabId = c.idColaborador AND pa.Cedula = c.Persona_Cedula1
LEFT JOIN rrhh.aguinaldo a ON a.Ano = @ano AND a.Colaborador_idColaborador = c.idColaborador AND a.Colaborador_Persona_Cedula1 = c.Persona_Cedula1
ORDER BY c.idColaborador ASC;";

            await using var cmd = new SqlCommand(sql, con);
            cmd.Parameters.AddWithValue("@ano", ano);
            cmd.Parameters.AddWithValue("@ini", ini);
            cmd.Parameters.AddWithValue("@fin", fin);

            var rows = new List<AguinaldoRowDto>();
            await using var rd = await cmd.ExecuteReaderAsync();
            while (await rd.ReadAsync())
            {
                var colabId = rd.GetInt32(0);
                var cedula = rd.GetInt64(1);
                var nombre = rd.IsDBNull(2) ? string.Empty : rd.GetString(2);

                var estadoBytes = (byte[])rd.GetValue(3);
                var activo = estadoBytes.Length > 0 && (estadoBytes[0] == 0x41 || estadoBytes[0] == 0x01);

                var total = rd.IsDBNull(4) ? 0m : Convert.ToDecimal(rd.GetValue(4), _cr);
                var meses = rd.IsDBNull(5) ? 0 : Convert.ToInt32(rd.GetValue(5), _cr);

                // Regla MTSS: suma salarios ordinarios y extraordinarios (1 dic - 30 nov) / 12
                var calculado = Decimal.Round(total / 12m, 2);

                decimal? montoGuardado = null;
                DateTime? fechaPago = null;
                var existe = !rd.IsDBNull(6) && !rd.IsDBNull(7);
                if (!rd.IsDBNull(6)) montoGuardado = Convert.ToDecimal(rd.GetValue(6), _cr);
                if (!rd.IsDBNull(7))
                {
                    // FechaPago en BD es DATE; SqlDataReader lo expone como DateTime
                    fechaPago = Convert.ToDateTime(rd.GetValue(7), _cr);
                }

                rows.Add(new AguinaldoRowDto
                {
                    Ano = ano,
                    ColaboradorId = colabId,
                    Cedula = cedula,
                    NombreCompleto = nombre,
                    TotalDevengado = total,
                    MesesConsiderados = meses,
                    MontoCalculado = calculado,
                    ExisteEnBd = existe,
                    MontoGuardado = montoGuardado,
                    FechaPago = fechaPago,
                    EstadoTexto = activo ? "Activo" : "Inactivo"
                });
            }

            return rows;
        }

        public async Task<(bool ok, string? error)> CalcularYGuardarMasivoAsync(int ano, DateTime fechaPago, bool sobrescribir)
        {
            fechaPago = fechaPago.Date;

            var ini = new DateTime(ano - 1, 12, 1);
            var fin = new DateTime(ano, 11, 30);

            await using var con = new SqlConnection(_cs);
            await con.OpenAsync();
            await using var tx = await con.BeginTransactionAsync();

            try
            {
                // Trae totales calculados por colaborador desde nómina
                const string sqlTotales = @"
SELECT
    n.Colaborador_idColaborador AS ColabId,
    n.Colaborador_Persona_Cedula1 AS Cedula,
    SUM(ISNULL(n.salarioBase,0) + ISNULL(n.HorasExtras,0)) AS TotalDevengado
FROM rrhh.nomina n
WHERE n.FechaPago >= @ini AND n.FechaPago <= @fin
GROUP BY n.Colaborador_idColaborador, n.Colaborador_Persona_Cedula1;";

                var totales = new List<(int colabId, long cedula, decimal total)>();
                await using (var cmdT = new SqlCommand(sqlTotales, con, (SqlTransaction)tx))
                {
                    cmdT.Parameters.AddWithValue("@ini", ini);
                    cmdT.Parameters.AddWithValue("@fin", fin);

                    await using var rd = await cmdT.ExecuteReaderAsync();
                    while (await rd.ReadAsync())
                    {
                        var colabId = rd.GetInt32(0);
                        var cedula = rd.GetInt64(1);
                        var total = rd.IsDBNull(2) ? 0m : Convert.ToDecimal(rd.GetValue(2), _cr);
                        totales.Add((colabId, cedula, total));
                    }
                }

                // Itera todos los colaboradores (activos e inactivos) para que el reporte sea completo.
                const string sqlColabs = @"SELECT idColaborador, Persona_Cedula1 FROM rrhh.colaborador ORDER BY idColaborador;";
                var colabs = new List<(int colabId, long cedula)>();
                await using (var cmdC = new SqlCommand(sqlColabs, con, (SqlTransaction)tx))
                {
                    await using var rd = await cmdC.ExecuteReaderAsync();
                    while (await rd.ReadAsync())
                    {
                        colabs.Add((rd.GetInt32(0), rd.GetInt64(1)));
                    }
                }

                foreach (var c in colabs)
                {
                    var total = totales.FirstOrDefault(x => x.colabId == c.colabId && x.cedula == c.cedula).total;
                    var monto = Decimal.Round(total / 12m, 2);

                    // ¿Existe ya?
                    const string selExist = @"
SELECT COUNT(1)
FROM rrhh.aguinaldo a
WHERE a.Ano = @ano
  AND a.Colaborador_idColaborador = @colabId
  AND a.Colaborador_Persona_Cedula1 = @cedula;";

                    var existe = false;
                    await using (var cmdE = new SqlCommand(selExist, con, (SqlTransaction)tx))
                    {
                        cmdE.Parameters.AddWithValue("@ano", ano);
                        cmdE.Parameters.AddWithValue("@colabId", c.colabId);
                        cmdE.Parameters.AddWithValue("@cedula", c.cedula);

                        existe = Convert.ToInt32(await cmdE.ExecuteScalarAsync()) > 0;
                    }

                    if (existe && !sobrescribir)
                        continue;

                    if (existe)
                    {
                        const string upd = @"
UPDATE rrhh.aguinaldo
SET Monto = @monto,
    FechaPago = @fechaPago
WHERE Ano = @ano
  AND Colaborador_idColaborador = @colabId
  AND Colaborador_Persona_Cedula1 = @cedula;";

                        await using var cmdU = new SqlCommand(upd, con, (SqlTransaction)tx);
                        cmdU.Parameters.AddWithValue("@monto", monto);
                        cmdU.Parameters.AddWithValue("@fechaPago", fechaPago);
                        cmdU.Parameters.AddWithValue("@ano", ano);
                        cmdU.Parameters.AddWithValue("@colabId", c.colabId);
                        cmdU.Parameters.AddWithValue("@cedula", c.cedula);
                        await cmdU.ExecuteNonQueryAsync();
                    }
                    else
                    {
                        const string ins = @"
INSERT INTO rrhh.aguinaldo (Ano, Monto, FechaPago, Colaborador_idColaborador, Colaborador_Persona_Cedula1)
VALUES (@ano, @monto, @fechaPago, @colabId, @cedula);";

                        await using var cmdI = new SqlCommand(ins, con, (SqlTransaction)tx);
                        cmdI.Parameters.AddWithValue("@ano", ano);
                        cmdI.Parameters.AddWithValue("@monto", monto);
                        cmdI.Parameters.AddWithValue("@fechaPago", fechaPago);
                        cmdI.Parameters.AddWithValue("@colabId", c.colabId);
                        cmdI.Parameters.AddWithValue("@cedula", c.cedula);
                        await cmdI.ExecuteNonQueryAsync();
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

        public async Task<List<AguinaldoRowDto>> GetAguinaldosDeUsuarioAsync(string username)
        {
            var (okUser, _, colabId, cedula) = await TryGetColaboradorAsync(username);
            if (!okUser) return new List<AguinaldoRowDto>();

            await using var con = new SqlConnection(_cs);
            await con.OpenAsync();

            const string sql = @"
SELECT
    a.Ano,
    a.Monto,
    a.FechaPago,
    a.Colaborador_idColaborador,
    a.Colaborador_Persona_Cedula1,
    LTRIM(RTRIM(COALESCE(p.Nombre,'') + ' ' + COALESCE(p.Apellido1,'') + ' ' + COALESCE(p.Apellido2,''))) AS NombreCompleto
FROM rrhh.aguinaldo a
LEFT JOIN rrhh.persona p ON p.Cedula = a.Colaborador_Persona_Cedula1
WHERE a.Colaborador_idColaborador = @colabId
  AND a.Colaborador_Persona_Cedula1 = @cedula
ORDER BY a.Ano DESC;";

            await using var cmd = new SqlCommand(sql, con);
            cmd.Parameters.AddWithValue("@colabId", colabId);
            cmd.Parameters.AddWithValue("@cedula", cedula);

            var rows = new List<AguinaldoRowDto>();
            await using var rd = await cmd.ExecuteReaderAsync();
            while (await rd.ReadAsync())
            {
                var ano = rd.GetInt32(0);
                var monto = Convert.ToDecimal(rd.GetValue(1), _cr);
                var fecha = Convert.ToDateTime(rd.GetValue(2), _cr);
                var nombre = rd.IsDBNull(5) ? string.Empty : rd.GetString(5);

                rows.Add(new AguinaldoRowDto
                {
                    Ano = ano,
                    ColaboradorId = rd.GetInt32(3),
                    Cedula = rd.GetInt64(4),
                    NombreCompleto = nombre,
                    ExisteEnBd = true,
                    MontoGuardado = monto,
                    FechaPago = fecha,
                    MontoCalculado = monto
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

            var colabId = Convert.ToInt32(rd.GetValue(0), _cr);
            var cedula = Convert.ToInt64(rd.GetValue(1), _cr);
            return (true, null, colabId, cedula);
        }
    }
}
