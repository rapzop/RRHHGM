using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Text;
using Microsoft.Data.SqlClient;
using RRHHGM.Components.Bitacora;

namespace RRHHGM.Components.AdminTools;

/// <summary>
/// Servicio genérico para inspeccionar y editar tablas del esquema rrhh.
/// - Permite listar tablas, leer páginas de datos, actualizar y eliminar por PK.
/// - Cada modificación se registra en rrhh.bitacora mediante BitacoraService.
/// - No modifica el esquema de la base de datos.
/// </summary>
public sealed class TablaEditorService
{
    private readonly string _cs;
    private readonly BitacoraService _bitacora;

    public TablaEditorService(IConfiguration configuration, BitacoraService bitacora)
    {
        _bitacora = bitacora;
        _cs = configuration.GetConnectionString("RRHH")
              ?? configuration.GetConnectionString("DefaultConnection")
              ?? configuration["ConnectionStrings:RRHH"]
              ?? configuration["ConnectionStrings:DefaultConnection"]
              ?? throw new InvalidOperationException("No se encontró ConnectionString RRHH/DefaultConnection.");
    }

    public sealed class DbTableDto
    {
        public string Schema { get; set; } = "rrhh";
        public string Name { get; set; } = string.Empty;
        public string Display => $"{Schema}.{Name}";
    }

    public sealed class DbColumnDto
    {
        public string Name { get; set; } = string.Empty;
        public string DataType { get; set; } = string.Empty;
        public bool IsNullable { get; set; }
        public bool IsIdentity { get; set; }
        public bool IsComputed { get; set; }
        public int MaxLength { get; set; }
        public byte Precision { get; set; }
        public byte Scale { get; set; }
        public bool IsPrimaryKey { get; set; }

        public bool IsEditable => !IsPrimaryKey && !IsIdentity && !IsComputed && !IsRowVersion;
        public bool IsRowVersion => DataType.Equals("timestamp", StringComparison.OrdinalIgnoreCase)
                                 || DataType.Equals("rowversion", StringComparison.OrdinalIgnoreCase);
        public bool IsBinary => DataType.Contains("binary", StringComparison.OrdinalIgnoreCase);
    }

    public sealed class TableDataResult
    {
        public DbTableDto Table { get; set; } = new();
        public List<DbColumnDto> Columns { get; set; } = new();
        public List<Dictionary<string, object?>> Rows { get; set; } = new();
        public List<string> PrimaryKeyColumns { get; set; } = new();
        public int Skip { get; set; }
        public int Take { get; set; }
    }

    public async Task<List<DbTableDto>> GetTablesAsync()
    {
        await using var con = new SqlConnection(_cs);
        await con.OpenAsync();

        const string sql = @"
SELECT s.name AS [Schema], t.name AS [Table]
FROM sys.tables t
JOIN sys.schemas s ON s.schema_id = t.schema_id
WHERE s.name = 'rrhh'
ORDER BY t.name;";

        await using var cmd = new SqlCommand(sql, con);
        await using var rd = await cmd.ExecuteReaderAsync();

        var list = new List<DbTableDto>();
        while (await rd.ReadAsync())
        {
            list.Add(new DbTableDto
            {
                Schema = rd.IsDBNull(0) ? "rrhh" : rd.GetString(0),
                Name = rd.IsDBNull(1) ? string.Empty : rd.GetString(1)
            });
        }

        // Se deja rrhh.bitacora al final para evitar borrado accidental.
        list = list
            .OrderBy(t => t.Name.Equals("bitacora", StringComparison.OrdinalIgnoreCase) ? 1 : 0)
            .ThenBy(t => t.Name)
            .ToList();

        return list;
    }

    public async Task<TableDataResult> GetTableDataAsync(string schema, string table, int skip, int take)
    {
        schema = (schema ?? "rrhh").Trim();
        table = (table ?? string.Empty).Trim();

        EnsureIdentifier(schema);
        EnsureIdentifier(table);

        skip = Math.Max(0, skip);
        take = take <= 0 ? 25 : Math.Min(take, 200);

        await using var con = new SqlConnection(_cs);
        await con.OpenAsync();

        var pk = await GetPrimaryKeyColumnsAsync(con, schema, table);
        var cols = await GetColumnsAsync(con, schema, table, pk);

        // Orden: por PK si existe, si no por la primera columna.
        var orderBy = pk.Count > 0
            ? string.Join(", ", pk.Select(c => $"[{c}]"))
            : (cols.Count > 0 ? $"[{cols[0].Name}]" : "(SELECT 1)");

        var selectCols = cols.Count > 0
            ? string.Join(", ", cols.Select(c => $"[{c.Name}]"))
            : "*";

        var sql = $@"
SELECT {selectCols}
FROM [{schema}].[{table}]
ORDER BY {orderBy}
OFFSET @skip ROWS FETCH NEXT @take ROWS ONLY;";

        await using var cmd = new SqlCommand(sql, con);
        cmd.Parameters.Add("@skip", SqlDbType.Int).Value = skip;
        cmd.Parameters.Add("@take", SqlDbType.Int).Value = take;

        var rows = new List<Dictionary<string, object?>>();
        await using var rd = await cmd.ExecuteReaderAsync();
        while (await rd.ReadAsync())
        {
            var row = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
            for (var i = 0; i < rd.FieldCount; i++)
            {
                var name = rd.GetName(i);
                var val = rd.IsDBNull(i) ? null : rd.GetValue(i);
                row[name] = val;
            }
            rows.Add(row);
        }

        return new TableDataResult
        {
            Table = new DbTableDto { Schema = schema, Name = table },
            Columns = cols,
            Rows = rows,
            PrimaryKeyColumns = pk,
            Skip = skip,
            Take = take
        };
    }

    public async Task<(bool ok, string? error)> UpdateRowAsync(
        string username,
        string schema,
        string table,
        Dictionary<string, object?> key,
        Dictionary<string, string?> newValues)
    {
        schema = (schema ?? "rrhh").Trim();
        table = (table ?? string.Empty).Trim();
        EnsureIdentifier(schema);
        EnsureIdentifier(table);

        // La bitácora se mantiene como solo lectura.
        if (schema.Equals("rrhh", StringComparison.OrdinalIgnoreCase)
            && table.Equals("bitacora", StringComparison.OrdinalIgnoreCase))
            return (false, "La tabla rrhh.bitacora es de solo lectura.");

        await using var con = new SqlConnection(_cs);
        await con.OpenAsync();

        var pk = await GetPrimaryKeyColumnsAsync(con, schema, table);
        if (pk.Count == 0)
            return (false, "La tabla no tiene llave primaria; no se puede actualizar de forma segura.");

        foreach (var pkc in pk)
        {
            if (!key.ContainsKey(pkc))
                return (false, $"Falta el valor de PK: {pkc}.");
        }

        var cols = await GetColumnsAsync(con, schema, table, pk);
        var editable = cols.Where(c => c.IsEditable).ToList();

        // Se construye SET solo con columnas presentes en newValues.
        var setPairs = new List<string>();
        var parameters = new List<SqlParameter>();

        foreach (var col in editable)
        {
            if (!newValues.TryGetValue(col.Name, out var input))
                continue;

            if (!TryConvertInput(input, col, out var dbValue, out var convErr))
                return (false, $"{col.Name}: {convErr}");

            var pName = "@p_" + col.Name;
            setPairs.Add($"[{col.Name}] = {pName}");
            parameters.Add(CreateParameter(pName, col, dbValue));
        }

        if (setPairs.Count == 0)
            return (false, "No hay cambios para guardar.");

        var where = string.Join(" AND ", pk.Select(c => $"[{c}] = @k_{c}"));
        var sql = $"UPDATE [{schema}].[{table}] SET {string.Join(", ", setPairs)} WHERE {where};";

        await using var cmd = new SqlCommand(sql, con);

        foreach (var p in parameters)
            cmd.Parameters.Add(p);

        foreach (var pkc in pk)
        {
            var colMeta = cols.FirstOrDefault(c => c.Name.Equals(pkc, StringComparison.OrdinalIgnoreCase));
            // Si no se conoce el tipo, se envía como string.
            var pkParam = colMeta is null
                ? new SqlParameter("@k_" + pkc, key[pkc] ?? DBNull.Value)
                : CreateParameter("@k_" + pkc, colMeta, key[pkc]);

            cmd.Parameters.Add(pkParam);
        }

        try
        {
            var rows = await cmd.ExecuteNonQueryAsync();
            if (rows == 0)
                return (false, "No se encontró la fila para actualizar.");

            // Bitácora
            var desc = $"UPDATE {schema}.{table} | PK={KeyToText(pk, key)} | Cols={string.Join(",", setPairs.Select(s => s.Split('=')[0].Trim()))}";
            _ = await _bitacora.LogAsync(username, "UPDATE", desc);

            return (true, null);
        }
        catch (SqlException ex) when (ex.Number == 547)
        {
            return (false, "No se pudo actualizar porque existe una restricción de referencia (FK).");
        }
        catch (Exception ex)
        {
            return (false, ex.Message);
        }
    }

    public async Task<(bool ok, string? error)> DeleteRowAsync(
        string username,
        string schema,
        string table,
        Dictionary<string, object?> key)
    {
        schema = (schema ?? "rrhh").Trim();
        table = (table ?? string.Empty).Trim();
        EnsureIdentifier(schema);
        EnsureIdentifier(table);

        if (schema.Equals("rrhh", StringComparison.OrdinalIgnoreCase)
            && table.Equals("bitacora", StringComparison.OrdinalIgnoreCase))
            return (false, "La tabla rrhh.bitacora es de solo lectura.");

        await using var con = new SqlConnection(_cs);
        await con.OpenAsync();

        var pk = await GetPrimaryKeyColumnsAsync(con, schema, table);
        if (pk.Count == 0)
            return (false, "La tabla no tiene llave primaria; no se puede eliminar de forma segura.");

        foreach (var pkc in pk)
        {
            if (!key.ContainsKey(pkc))
                return (false, $"Falta el valor de PK: {pkc}.");
        }

        var cols = await GetColumnsAsync(con, schema, table, pk);
        var where = string.Join(" AND ", pk.Select(c => $"[{c}] = @k_{c}"));
        var sql = $"DELETE FROM [{schema}].[{table}] WHERE {where};";

        await using var cmd = new SqlCommand(sql, con);
        foreach (var pkc in pk)
        {
            var colMeta = cols.FirstOrDefault(c => c.Name.Equals(pkc, StringComparison.OrdinalIgnoreCase));
            var pkParam = colMeta is null
                ? new SqlParameter("@k_" + pkc, key[pkc] ?? DBNull.Value)
                : CreateParameter("@k_" + pkc, colMeta, key[pkc]);

            cmd.Parameters.Add(pkParam);
        }

        try
        {
            var rows = await cmd.ExecuteNonQueryAsync();
            if (rows == 0)
                return (false, "No se encontró la fila para eliminar.");

            var desc = $"DELETE {schema}.{table} | PK={KeyToText(pk, key)}";
            _ = await _bitacora.LogAsync(username, "DELETE", desc);

            return (true, null);
        }
        catch (SqlException ex) when (ex.Number == 547)
        {
            return (false, "No se puede eliminar: existen registros relacionados (FK).");
        }
        catch (Exception ex)
        {
            return (false, ex.Message);
        }
    }

    // =========================
    // Metadata
    // =========================

    private static async Task<List<string>> GetPrimaryKeyColumnsAsync(SqlConnection con, string schema, string table)
    {
        const string sql = @"
SELECT c.name
FROM sys.indexes i
JOIN sys.index_columns ic ON i.object_id = ic.object_id AND i.index_id = ic.index_id
JOIN sys.columns c ON ic.object_id = c.object_id AND ic.column_id = c.column_id
JOIN sys.tables t ON t.object_id = i.object_id
JOIN sys.schemas s ON s.schema_id = t.schema_id
WHERE i.is_primary_key = 1
  AND s.name = @schema
  AND t.name = @table
ORDER BY ic.key_ordinal;";

        await using var cmd = new SqlCommand(sql, con);
        cmd.Parameters.Add("@schema", SqlDbType.NVarChar, 128).Value = schema;
        cmd.Parameters.Add("@table", SqlDbType.NVarChar, 128).Value = table;

        var list = new List<string>();
        await using var rd = await cmd.ExecuteReaderAsync();
        while (await rd.ReadAsync())
        {
            if (!rd.IsDBNull(0))
                list.Add(rd.GetString(0));
        }

        return list;
    }

    private static async Task<List<DbColumnDto>> GetColumnsAsync(SqlConnection con, string schema, string table, List<string> pk)
    {
        const string sql = @"
SELECT
    c.name AS ColumnName,
    t.name AS DataType,
    c.is_nullable,
    c.is_identity,
    c.is_computed,
    c.max_length,
    c.precision,
    c.scale
FROM sys.columns c
JOIN sys.tables tb ON tb.object_id = c.object_id
JOIN sys.schemas s ON s.schema_id = tb.schema_id
JOIN sys.types t ON t.user_type_id = c.user_type_id
WHERE s.name = @schema AND tb.name = @table
ORDER BY c.column_id;";

        await using var cmd = new SqlCommand(sql, con);
        cmd.Parameters.Add("@schema", SqlDbType.NVarChar, 128).Value = schema;
        cmd.Parameters.Add("@table", SqlDbType.NVarChar, 128).Value = table;

        var list = new List<DbColumnDto>();
        await using var rd = await cmd.ExecuteReaderAsync();
        while (await rd.ReadAsync())
        {
            var name = rd.IsDBNull(0) ? string.Empty : rd.GetString(0);
            var dt = rd.IsDBNull(1) ? string.Empty : rd.GetString(1);

            list.Add(new DbColumnDto
            {
                Name = name,
                DataType = dt,
                IsNullable = !rd.IsDBNull(2) && rd.GetBoolean(2),
                IsIdentity = !rd.IsDBNull(3) && rd.GetBoolean(3),
                IsComputed = !rd.IsDBNull(4) && rd.GetBoolean(4),
                MaxLength = rd.IsDBNull(5) ? 0 : Convert.ToInt32(rd.GetValue(5)),
                Precision = rd.IsDBNull(6) ? (byte)0 : rd.GetByte(6),
                Scale = rd.IsDBNull(7) ? (byte)0 : rd.GetByte(7),
                IsPrimaryKey = pk.Any(p => p.Equals(name, StringComparison.OrdinalIgnoreCase))
            });
        }

        return list;
    }

    // =========================
    // Conversiones
    // =========================

    private static bool TryConvertInput(string? input, DbColumnDto col, out object? value, out string error)
    {
        error = string.Empty;

        // Se permite limpiar a NULL si la columna lo soporta.
        if (string.IsNullOrWhiteSpace(input))
        {
            if (col.IsNullable)
            {
                value = DBNull.Value;
                return true;
            }

            // Si no es nullable, no se permite vacío.
            value = null;
            error = "La columna no permite NULL.";
            return false;
        }

        var txt = input.Trim();

        try
        {
            switch (col.DataType.ToLowerInvariant())
            {
                case "int":
                    value = int.Parse(txt);
                    return true;
                case "bigint":
                    value = long.Parse(txt);
                    return true;
                case "smallint":
                    value = short.Parse(txt);
                    return true;
                case "tinyint":
                    value = byte.Parse(txt);
                    return true;
                case "bit":
                    value = txt is "1" or "true" or "True" or "TRUE";
                    return true;
                case "decimal":
                case "numeric":
                case "money":
                case "smallmoney":
                    value = decimal.Parse(txt, System.Globalization.CultureInfo.InvariantCulture);
                    return true;
                case "float":
                case "real":
                    value = double.Parse(txt, System.Globalization.CultureInfo.InvariantCulture);
                    return true;
                case "date":
                case "datetime":
                case "datetime2":
                case "smalldatetime":
                    value = DateTime.Parse(txt, System.Globalization.CultureInfo.InvariantCulture).Date;
                    return true;
                case "time":
                    value = TimeSpan.Parse(txt, System.Globalization.CultureInfo.InvariantCulture);
                    return true;
                case "uniqueidentifier":
                    value = Guid.Parse(txt);
                    return true;
                default:
                    // Texto y otros tipos: se envía como string.
                    value = txt;
                    return true;
            }
        }
        catch (Exception ex)
        {
            value = null;
            error = ex.Message;
            return false;
        }
    }

    private static SqlParameter CreateParameter(string name, DbColumnDto col, object? value)
    {
        var p = new SqlParameter(name, value ?? DBNull.Value);

        // Se setea un SqlDbType cuando es posible, para conversiones más estables.
        p.SqlDbType = col.DataType.ToLowerInvariant() switch
        {
            "int" => SqlDbType.Int,
            "bigint" => SqlDbType.BigInt,
            "smallint" => SqlDbType.SmallInt,
            "tinyint" => SqlDbType.TinyInt,
            "bit" => SqlDbType.Bit,
            "decimal" or "numeric" => SqlDbType.Decimal,
            "money" => SqlDbType.Money,
            "smallmoney" => SqlDbType.SmallMoney,
            "float" => SqlDbType.Float,
            "real" => SqlDbType.Real,
            "date" => SqlDbType.Date,
            "datetime" => SqlDbType.DateTime,
            "datetime2" => SqlDbType.DateTime2,
            "smalldatetime" => SqlDbType.SmallDateTime,
            "time" => SqlDbType.Time,
            "uniqueidentifier" => SqlDbType.UniqueIdentifier,
            "nvarchar" => SqlDbType.NVarChar,
            "varchar" => SqlDbType.VarChar,
            "nchar" => SqlDbType.NChar,
            "char" => SqlDbType.Char,
            "text" => SqlDbType.Text,
            "ntext" => SqlDbType.NText,
            "varbinary" => SqlDbType.VarBinary,
            "binary" => SqlDbType.Binary,
            _ => SqlDbType.Variant
        };

        if (p.SqlDbType is SqlDbType.Decimal)
        {
            p.Precision = col.Precision;
            p.Scale = col.Scale;
        }

        // Longitud para strings.
        if (p.SqlDbType is SqlDbType.NVarChar or SqlDbType.VarChar or SqlDbType.NChar or SqlDbType.Char)
        {
            // max_length viene en bytes; -1 indica MAX.
            var len = col.MaxLength;
            if (len is > 0 and < 4000) p.Size = len;
            else if (len == -1) p.Size = -1;
        }

        return p;
    }

    private static string KeyToText(List<string> pkCols, Dictionary<string, object?> key)
    {
        var parts = new List<string>();
        foreach (var c in pkCols)
        {
            var v = key.TryGetValue(c, out var obj) ? obj : null;
            parts.Add($"{c}={ValueToShort(obj)}");
        }
        return string.Join(";", parts);
    }

    private static string ValueToShort(object? obj)
    {
        if (obj is null || obj == DBNull.Value) return "NULL";
        if (obj is byte[] b) return Convert.ToBase64String(b);
        return obj.ToString() ?? string.Empty;
    }

    private static void EnsureIdentifier(string s)
    {
        if (string.IsNullOrWhiteSpace(s))
            throw new InvalidOperationException("Identificador inválido.");

        foreach (var ch in s)
        {
            if (!(char.IsLetterOrDigit(ch) || ch == '_'))
                throw new InvalidOperationException("Identificador inválido.");
        }
    }
}
