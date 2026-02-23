using System;
using System.Collections.Generic;
using System.Data;
using Microsoft.Data.SqlClient;

namespace RRHHGM.Components.Bitacora;

/// <summary>
/// Servicio ADO.NET para registrar y consultar la bitácora del sistema.
/// - Registra acciones relevantes (INSERT/UPDATE/DELETE/LOGIN/etc.).
/// - No modifica el esquema de la base de datos.
/// - Se maneja el registro de forma tolerante: el fallo de bitácora no debe tumbar la acción del usuario.
/// </summary>
public sealed class BitacoraService
{
    private readonly string _cs;

    public BitacoraService(IConfiguration configuration)
    {
        _cs = configuration.GetConnectionString("RRHH")
              ?? configuration.GetConnectionString("DefaultConnection")
              ?? configuration["ConnectionStrings:RRHH"]
              ?? configuration["ConnectionStrings:DefaultConnection"]
              ?? throw new InvalidOperationException("No se encontró ConnectionString RRHH/DefaultConnection.");
    }

    public sealed class BitacoraRowDto
    {
        public int IdBitacora { get; set; }
        public DateTime Fecha { get; set; }
        public string Accion { get; set; } = string.Empty;
        public string Descripcion { get; set; } = string.Empty;
        public int UsuarioId { get; set; }
        public int ColaboradorId { get; set; }
        public long Cedula { get; set; }
        public string NombreUsuario { get; set; } = string.Empty;
    }

    /// <summary>
    /// Inserta un registro en rrhh.bitacora.
    /// El método es "safe": si ocurre una excepción, se retorna ok=false en lugar de lanzar.
    /// </summary>
    public async Task<(bool ok, string? error)> LogAsync(string username, string accion, string descripcion)
    {
        try
        {
            username = (username ?? string.Empty).Trim();
            accion = (accion ?? string.Empty).Trim();
            descripcion = (descripcion ?? string.Empty).Trim();

            if (username.Length == 0)
                return (false, "Usuario no disponible para bitácora.");

            if (accion.Length == 0)
                accion = "INFO";

            if (descripcion.Length == 0)
                descripcion = "(sin descripción)";

            if (descripcion.Length > 250)
                descripcion = descripcion[..250];

            await using var con = new SqlConnection(_cs);
            await con.OpenAsync();

            // 1) Se resuelven los ids del usuario (u.idusuario + relación a colaborador)
            var (okU, errU, uid, colabId, cedula) = await TryGetUsuarioIdsAsync(con, username);
            if (!okU)
                return (false, errU);

            // 2) Siguiente idBitacora
            const string selMax = "SELECT ISNULL(MAX(idBitacora), 0) FROM rrhh.bitacora;";
            int nextId;
            await using (var cmdM = new SqlCommand(selMax, con))
            {
                var obj = await cmdM.ExecuteScalarAsync();
                nextId = (obj is null || obj == DBNull.Value) ? 1 : Convert.ToInt32(obj) + 1;
            }

            // 3) Insert
            const string ins = @"
INSERT INTO rrhh.bitacora
(idBitacora, fecha, Accion, Descripcion, Usuario_idusuario, Usuario_Colaborador_idColaborador1, Usuario_Colaborador_Persona_Cedula1)
VALUES
(@id, @fecha, @accion, @desc, @uid, @cid, @ced);";

            await using var cmd = new SqlCommand(ins, con);
            cmd.Parameters.Add("@id", SqlDbType.Int).Value = nextId;
            cmd.Parameters.Add("@fecha", SqlDbType.Date).Value = DateTime.Today;
            cmd.Parameters.Add("@accion", SqlDbType.VarChar, 20).Value = accion;
            cmd.Parameters.Add("@desc", SqlDbType.VarChar, 250).Value = descripcion;
            cmd.Parameters.Add("@uid", SqlDbType.Int).Value = uid;
            cmd.Parameters.Add("@cid", SqlDbType.Int).Value = colabId;
            cmd.Parameters.Add("@ced", SqlDbType.BigInt).Value = cedula;

            await cmd.ExecuteNonQueryAsync();
            return (true, null);
        }
        catch (Exception ex)
        {
            return (false, ex.Message);
        }
    }

    public async Task<List<BitacoraRowDto>> BuscarAsync(
        DateTime? desde,
        DateTime? hasta,
        string? accion,
        string? nombreUsuario,
        int top = 200)
    {
        top = top <= 0 ? 200 : Math.Min(top, 2000);

        await using var con = new SqlConnection(_cs);
        await con.OpenAsync();

        accion = (accion ?? string.Empty).Trim();
        nombreUsuario = (nombreUsuario ?? string.Empty).Trim();

        const string sql = @"
SELECT TOP(@top)
    b.idBitacora,
    b.fecha,
    b.Accion,
    b.Descripcion,
    b.Usuario_idusuario,
    b.Usuario_Colaborador_idColaborador1,
    b.Usuario_Colaborador_Persona_Cedula1,
    ISNULL(u.NombreUsuario, '') AS NombreUsuario
FROM rrhh.bitacora b
LEFT JOIN rrhh.usuario u ON u.idusuario = b.Usuario_idusuario
WHERE (@desde IS NULL OR b.fecha >= @desde)
  AND (@hasta IS NULL OR b.fecha <= @hasta)
  AND (@accion = '' OR b.Accion = @accion)
  AND (@user = '' OR u.NombreUsuario LIKE '%' + @user + '%')
ORDER BY b.idBitacora DESC;";

        await using var cmd = new SqlCommand(sql, con);
        cmd.Parameters.Add("@top", SqlDbType.Int).Value = top;
        cmd.Parameters.Add("@desde", SqlDbType.Date).Value = (object?)desde?.Date ?? DBNull.Value;
        cmd.Parameters.Add("@hasta", SqlDbType.Date).Value = (object?)hasta?.Date ?? DBNull.Value;
        cmd.Parameters.Add("@accion", SqlDbType.VarChar, 20).Value = accion;
        cmd.Parameters.Add("@user", SqlDbType.VarChar, 50).Value = nombreUsuario;

        var list = new List<BitacoraRowDto>();
        await using var rd = await cmd.ExecuteReaderAsync();
        while (await rd.ReadAsync())
        {
            list.Add(new BitacoraRowDto
            {
                IdBitacora = Convert.ToInt32(rd.GetValue(0)),
                Fecha = Convert.ToDateTime(rd.GetValue(1)).Date,
                Accion = rd.IsDBNull(2) ? string.Empty : rd.GetString(2),
                Descripcion = rd.IsDBNull(3) ? string.Empty : rd.GetString(3),
                UsuarioId = rd.IsDBNull(4) ? 0 : Convert.ToInt32(rd.GetValue(4)),
                ColaboradorId = rd.IsDBNull(5) ? 0 : Convert.ToInt32(rd.GetValue(5)),
                Cedula = rd.IsDBNull(6) ? 0 : Convert.ToInt64(rd.GetValue(6)),
                NombreUsuario = rd.IsDBNull(7) ? string.Empty : rd.GetString(7)
            });
        }

        return list;
    }

    // =========================
    // Helpers
    // =========================

    private static async Task<(bool ok, string? error, int uid, int colabId, long cedula)> TryGetUsuarioIdsAsync(SqlConnection con, string username)
    {
        // En el esquema actual, la tabla rrhh.usuario tiene la relación hacia colaborador.
        const string sql = @"
SELECT TOP(1)
    u.idusuario,
    u.Colaborador_idColaborador1,
    u.Colaborador_Persona_Cedula1
FROM rrhh.usuario u
WHERE u.NombreUsuario = @u;";

        await using var cmd = new SqlCommand(sql, con);
        cmd.Parameters.Add("@u", SqlDbType.VarChar, 50).Value = username;

        await using var rd = await cmd.ExecuteReaderAsync();
        if (!await rd.ReadAsync())
            return (false, "No se encontró el usuario para bitácora.", 0, 0, 0);

        if (rd.IsDBNull(0) || rd.IsDBNull(1) || rd.IsDBNull(2))
            return (false, "El usuario no tiene relación completa a colaborador (para bitácora).", 0, 0, 0);

        var uid = Convert.ToInt32(rd.GetValue(0));
        var cid = Convert.ToInt32(rd.GetValue(1));
        var ced = Convert.ToInt64(rd.GetValue(2));
        return (true, null, uid, cid, ced);
    }
}
