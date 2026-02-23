using System.Data;
using Microsoft.Data.SqlClient;

namespace RRHHGM.Components.Reportes
{
    public sealed class DepartamentoDto
    {
        public int Id { get; set; }
        public string Nombre { get; set; } = string.Empty;
    }

    public sealed class PuestoDto
    {
        public int Id { get; set; }
        public string Nombre { get; set; } = string.Empty;
    }

    public sealed class MantenimientosService
    {
        private readonly string _cs;

        public MantenimientosService(IConfiguration configuration)
        {
            _cs = configuration.GetConnectionString("RRHH")
                  ?? configuration.GetConnectionString("DefaultConnection")
                  ?? configuration["ConnectionStrings:RRHH"]
                  ?? configuration["ConnectionStrings:DefaultConnection"]
                  ?? throw new InvalidOperationException("No se encontró ConnectionString RRHH/DefaultConnection.");
        }

        // =========================
        // Departamentos
        // =========================
        public async Task<List<DepartamentoDto>> GetDepartamentosAsync()
        {
            await using var con = new SqlConnection(_cs);
            await con.OpenAsync();

            const string sql = "SELECT idDepartamento, NombreDepartamento FROM rrhh.departamento ORDER BY idDepartamento;";
            await using var cmd = new SqlCommand(sql, con);
            await using var rd = await cmd.ExecuteReaderAsync();

            var list = new List<DepartamentoDto>();
            while (await rd.ReadAsync())
            {
                list.Add(new DepartamentoDto
                {
                    Id = rd.GetInt32(0),
                    Nombre = rd.IsDBNull(1) ? string.Empty : rd.GetString(1)
                });
            }

            return list;
        }

        public async Task<(bool ok, string? error)> CrearDepartamentoAsync(string nombre)
        {
            if (string.IsNullOrWhiteSpace(nombre))
                return (false, "El nombre del departamento es requerido.");

            await using var con = new SqlConnection(_cs);
            await con.OpenAsync();

            const string selMax = "SELECT ISNULL(MAX(idDepartamento), 0) FROM rrhh.departamento;";
            int nextId;
            await using (var cmdM = new SqlCommand(selMax, con))
            {
                nextId = Convert.ToInt32(await cmdM.ExecuteScalarAsync()) + 1;
            }

            const string ins = "INSERT INTO rrhh.departamento (idDepartamento, NombreDepartamento) VALUES (@id, @nombre);";
            await using var cmd = new SqlCommand(ins, con);
            cmd.Parameters.AddWithValue("@id", nextId);
            cmd.Parameters.AddWithValue("@nombre", nombre.Trim());

            try
            {
                await cmd.ExecuteNonQueryAsync();
                return (true, null);
            }
            catch (Exception ex)
            {
                return (false, ex.Message);
            }
        }

        public async Task<(bool ok, string? error)> ActualizarDepartamentoAsync(int id, string nombre)
        {
            if (id <= 0) return (false, "Id inválido.");
            if (string.IsNullOrWhiteSpace(nombre)) return (false, "Nombre requerido.");

            await using var con = new SqlConnection(_cs);
            await con.OpenAsync();

            const string upd = "UPDATE rrhh.departamento SET NombreDepartamento = @nombre WHERE idDepartamento = @id;";
            await using var cmd = new SqlCommand(upd, con);
            cmd.Parameters.AddWithValue("@id", id);
            cmd.Parameters.AddWithValue("@nombre", nombre.Trim());

            try
            {
                await cmd.ExecuteNonQueryAsync();
                return (true, null);
            }
            catch (Exception ex)
            {
                return (false, ex.Message);
            }
        }

        public async Task<(bool ok, string? error)> EliminarDepartamentoAsync(int id)
        {
            if (id <= 0) return (false, "Id inválido.");

            await using var con = new SqlConnection(_cs);
            await con.OpenAsync();

            const string del = "DELETE FROM rrhh.departamento WHERE idDepartamento = @id;";
            await using var cmd = new SqlCommand(del, con);
            cmd.Parameters.AddWithValue("@id", id);

            try
            {
                await cmd.ExecuteNonQueryAsync();
                return (true, null);
            }
            catch (SqlException ex) when (ex.Number == 547)
            {
                // Se informa de forma amigable cuando existe FK (por ejemplo, colaboradores asociados al departamento).
                return (false, "No se puede eliminar el departamento: existen registros relacionados (FK).\nPrimero se deben reasignar o eliminar los registros dependientes.");
            }
            catch (Exception ex)
            {
                // Si hay FK (colaboradores) puede fallar
                return (false, ex.Message);
            }
        }

        // =========================
        // Puestos
        // =========================
        public async Task<List<PuestoDto>> GetPuestosAsync()
        {
            await using var con = new SqlConnection(_cs);
            await con.OpenAsync();

            const string sql = "SELECT idPuesto, nombrePuesto FROM rrhh.puesto ORDER BY idPuesto;";
            await using var cmd = new SqlCommand(sql, con);
            await using var rd = await cmd.ExecuteReaderAsync();

            var list = new List<PuestoDto>();
            while (await rd.ReadAsync())
            {
                list.Add(new PuestoDto
                {
                    Id = rd.GetInt32(0),
                    Nombre = rd.IsDBNull(1) ? string.Empty : rd.GetString(1)
                });
            }

            return list;
        }

        public async Task<(bool ok, string? error)> CrearPuestoAsync(string nombre)
        {
            if (string.IsNullOrWhiteSpace(nombre))
                return (false, "El nombre del puesto es requerido.");

            await using var con = new SqlConnection(_cs);
            await con.OpenAsync();

            const string selMax = "SELECT ISNULL(MAX(idPuesto), 0) FROM rrhh.puesto;";
            int nextId;
            await using (var cmdM = new SqlCommand(selMax, con))
            {
                nextId = Convert.ToInt32(await cmdM.ExecuteScalarAsync()) + 1;
            }

            const string ins = "INSERT INTO rrhh.puesto (idPuesto, nombrePuesto) VALUES (@id, @nombre);";
            await using var cmd = new SqlCommand(ins, con);
            cmd.Parameters.AddWithValue("@id", nextId);
            cmd.Parameters.AddWithValue("@nombre", nombre.Trim());

            try
            {
                await cmd.ExecuteNonQueryAsync();
                return (true, null);
            }
            catch (Exception ex)
            {
                return (false, ex.Message);
            }
        }

        public async Task<(bool ok, string? error)> ActualizarPuestoAsync(int id, string nombre)
        {
            if (id <= 0) return (false, "Id inválido.");
            if (string.IsNullOrWhiteSpace(nombre)) return (false, "Nombre requerido.");

            await using var con = new SqlConnection(_cs);
            await con.OpenAsync();

            const string upd = "UPDATE rrhh.puesto SET nombrePuesto = @nombre WHERE idPuesto = @id;";
            await using var cmd = new SqlCommand(upd, con);
            cmd.Parameters.AddWithValue("@id", id);
            cmd.Parameters.AddWithValue("@nombre", nombre.Trim());

            try
            {
                await cmd.ExecuteNonQueryAsync();
                return (true, null);
            }
            catch (Exception ex)
            {
                return (false, ex.Message);
            }
        }

        public async Task<(bool ok, string? error)> EliminarPuestoAsync(int id)
        {
            if (id <= 0) return (false, "Id inválido.");

            await using var con = new SqlConnection(_cs);
            await con.OpenAsync();

            const string del = "DELETE FROM rrhh.puesto WHERE idPuesto = @id;";
            await using var cmd = new SqlCommand(del, con);
            cmd.Parameters.AddWithValue("@id", id);

            try
            {
                await cmd.ExecuteNonQueryAsync();
                return (true, null);
            }
            catch (SqlException ex) when (ex.Number == 547)
            {
                // Se informa de forma amigable cuando existe FK (por ejemplo, colaboradores asociados al puesto).
                return (false, "No se puede eliminar el puesto: existen colaboradores u otros registros relacionados (FK).\nPrimero se deben reasignar o eliminar los registros dependientes.");
            }
            catch (Exception ex)
            {
                return (false, ex.Message);
            }
        }
    }
}
