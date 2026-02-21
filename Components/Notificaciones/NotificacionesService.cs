using System.Data;
using Microsoft.Data.SqlClient;

namespace RRHHGM.Components.Notificaciones;

/// <summary>
/// Servicio ADO.NET para Notificaciones.
/// - Lista notificaciones del usuario logueado.
/// - Inserta notificaciones (Admin).
/// - Marca como leída.
/// - No modifica el esquema de la BD.
/// </summary>
public sealed class NotificacionesService
{
    private readonly string _cs;

    // rrhh.usuario (puede variar con sufijo)
    private bool _usrColsResolved;
    private string _usrColabIdCol = "Colaborador_idColaborador1";
    private string _usrCedulaCol = "Colaborador_Persona_Cedula1";

    // rrhh.notificaciones (FK puede variar)
    private bool _nfColsResolved;
    private string _nfColabIdCol = "Colaborador_idColaborador";
    private string _nfCedulaCol = "Colaborador_Persona_Cedula1";

    public NotificacionesService(IConfiguration cfg)
    {
        _cs = cfg.GetConnectionString("DefaultConnection")
              ?? cfg.GetConnectionString("RRHH")
              ?? throw new InvalidOperationException("No se encontró ConnectionString (DefaultConnection/RRHH).");
    }

    public sealed class NotificacionRowDto
    {
        public int IdNotificacion { get; set; }
        public DateTime FechaNotificacion { get; set; }
        public string DatoNotificacion { get; set; } = string.Empty;
        public bool Leida { get; set; }

        public int ColaboradorId { get; set; }
        public long Cedula { get; set; }
    }

    public sealed class ColaboradorLookupDto
    {
        public int IdColaborador { get; set; }
        public long Cedula { get; set; }
        public string NombreCompleto { get; set; } = string.Empty;

        public string Key => $"{IdColaborador}|{Cedula}";
    }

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

    public async Task<(bool ok, string? error, List<NotificacionRowDto> list)> GetMisNotificacionesAsync(string username, bool soloNoLeidas)
    {
        try
        {
            await using var con = new SqlConnection(_cs);
            await con.OpenAsync();

            await EnsureUsuarioColsAsync(con);
            await EnsureNotifColsAsync(con);

            var (okU, errU, colabId, cedula) = await TryGetColaboradorAsync(con, username);
            if (!okU) return (false, errU, new List<NotificacionRowDto>());

            var where = soloNoLeidas ? " AND (n.Leida = 0x00 OR n.Leida IS NULL)" : "";

            var sql = $@"
SELECT n.idNotificacion, n.FechaNotificacion, n.DatoNotificacion, n.Leida,
       n.{_nfColabIdCol}, n.{_nfCedulaCol}
FROM rrhh.notificaciones n
WHERE n.{_nfColabIdCol} = @colabId
  AND n.{_nfCedulaCol} = @cedula
  {where}
ORDER BY n.FechaNotificacion DESC, n.idNotificacion DESC;";

            await using var cmd = new SqlCommand(sql, con);
            cmd.Parameters.Add("@colabId", SqlDbType.Int).Value = colabId;
            cmd.Parameters.Add("@cedula", SqlDbType.BigInt).Value = cedula;

            var list = new List<NotificacionRowDto>();
            await using var rd = await cmd.ExecuteReaderAsync();

            while (await rd.ReadAsync())
            {
                list.Add(new NotificacionRowDto
                {
                    IdNotificacion = Convert.ToInt32(rd.GetValue(0)),
                    FechaNotificacion = Convert.ToDateTime(rd.GetValue(1)).Date,
                    DatoNotificacion = rd.IsDBNull(2) ? "" : rd.GetString(2),
                    Leida = ToBoolBinary1(rd.IsDBNull(3) ? null : rd.GetValue(3)),
                    ColaboradorId = Convert.ToInt32(rd.GetValue(4)),
                    Cedula = Convert.ToInt64(rd.GetValue(5))
                });
            }

            return (true, null, list);
        }
        catch (Exception ex)
        {
            return (false, ex.Message, new List<NotificacionRowDto>());
        }
    }

    public async Task<(bool ok, string? error)> CrearAsync(int colabId, long cedula, string mensaje)
    {
        try
        {
            mensaje = (mensaje ?? "").Trim();
            if (mensaje.Length == 0) return (false, "Debe ingresar el mensaje.");
            if (mensaje.Length > 100) return (false, "El mensaje no puede superar 100 caracteres.");

            await using var con = new SqlConnection(_cs);
            await con.OpenAsync();

            await EnsureNotifColsAsync(con);

            // En esta BD el PK incluye idNotificacion + colaborador, así que se genera un consecutivo por colaborador.
            var nextId = await GetNextIdAsync(con, colabId, cedula);

            const string sql = @"
INSERT INTO rrhh.notificaciones
(idNotificacion, FechaNotificacion, DatoNotificacion, Leida, Colaborador_idColaborador, Colaborador_Persona_Cedula1)
VALUES
(@id, @fecha, @dato, @leida, @colabId, @cedula);";

            await using var cmd = new SqlCommand(sql, con);
            cmd.Parameters.Add("@id", SqlDbType.Int).Value = nextId;
            cmd.Parameters.Add("@fecha", SqlDbType.Date).Value = DateTime.Today;
            cmd.Parameters.Add("@dato", SqlDbType.VarChar, 100).Value = mensaje;
            cmd.Parameters.Add("@leida", SqlDbType.Binary, 1).Value = new byte[] { 0x00 }; // no leída
            cmd.Parameters.Add("@colabId", SqlDbType.Int).Value = colabId;
            cmd.Parameters.Add("@cedula", SqlDbType.BigInt).Value = cedula;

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

    public async Task<(bool ok, string? error)> MarcarLeidaAsync(int idNotificacion, int colabId, long cedula)
    {
        try
        {
            await using var con = new SqlConnection(_cs);
            await con.OpenAsync();

            await EnsureNotifColsAsync(con);

            var sql = $@"
UPDATE rrhh.notificaciones
SET Leida = @leida
WHERE idNotificacion = @id
  AND {_nfColabIdCol} = @colabId
  AND {_nfCedulaCol} = @cedula;";

            await using var cmd = new SqlCommand(sql, con);
            cmd.Parameters.Add("@leida", SqlDbType.Binary, 1).Value = new byte[] { 0x01 };
            cmd.Parameters.Add("@id", SqlDbType.Int).Value = idNotificacion;
            cmd.Parameters.Add("@colabId", SqlDbType.Int).Value = colabId;
            cmd.Parameters.Add("@cedula", SqlDbType.BigInt).Value = cedula;

            var rows = await cmd.ExecuteNonQueryAsync();
            if (rows == 0) return (false, "No se encontró la notificación.");

            return (true, null);
        }
        catch (Exception ex)
        {
            return (false, ex.Message);
        }
    }

    // ======================
    // Helpers internos
    // ======================

    private async Task<int> GetNextIdAsync(SqlConnection con, int colabId, long cedula)
    {
        await EnsureNotifColsAsync(con);

        var sql = $@"
SELECT ISNULL(MAX(idNotificacion), 0) + 1
FROM rrhh.notificaciones
WHERE {_nfColabIdCol} = @colabId AND {_nfCedulaCol} = @cedula;";

        await using var cmd = new SqlCommand(sql, con);
        cmd.Parameters.Add("@colabId", SqlDbType.Int).Value = colabId;
        cmd.Parameters.Add("@cedula", SqlDbType.BigInt).Value = cedula;

        return Convert.ToInt32(await cmd.ExecuteScalarAsync());
    }

    private static bool ToBoolBinary1(object? dbValue)
    {
        if (dbValue is null) return false;

        // La mayoría de columnas tipo binary(1) vienen como byte[]
        if (dbValue is byte[] b && b.Length > 0)
        {
            var v = b[0];
            if (v == 0x00) return false;
            if (v == 0x01) return true;

            // Compatibilidad si existen cargas ASCII antiguas
            if (v == (byte)'0') return false;
            if (v == (byte)'1') return true;
            if (v == (byte)'N' || v == (byte)'n') return false;
            if (v == (byte)'S' || v == (byte)'s') return true;

            return v != 0x00;
        }

        if (dbValue is bool bo) return bo;
        if (dbValue is int i) return i != 0;

        return false;
    }

    private async Task EnsureUsuarioColsAsync(SqlConnection con)
    {
        if (_usrColsResolved) return;

        if (!await ColumnExistsAsync(con, "rrhh", "usuario", _usrColabIdCol))
            _usrColabIdCol = "Colaborador_idColaborador";

        if (!await ColumnExistsAsync(con, "rrhh", "usuario", _usrCedulaCol))
            _usrCedulaCol = "Colaborador_Persona_Cedula";

        _usrColsResolved = true;
    }

    private async Task EnsureNotifColsAsync(SqlConnection con)
    {
        if (_nfColsResolved) return;

        if (!await ColumnExistsAsync(con, "rrhh", "notificaciones", _nfColabIdCol))
            _nfColabIdCol = "Colaborador_idColaborador1";

        if (!await ColumnExistsAsync(con, "rrhh", "notificaciones", _nfCedulaCol))
            _nfCedulaCol = "Colaborador_Persona_Cedula";

        _nfColsResolved = true;
    }

    private async Task<(bool ok, string? error, int colabId, long cedula)> TryGetColaboradorAsync(SqlConnection con, string username)
    {
        if (string.IsNullOrWhiteSpace(username))
            return (false, "Debe iniciar sesión.", 0, 0);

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