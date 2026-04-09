using System.ComponentModel.DataAnnotations;
using System.Data;
using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;

namespace RRHHGM.Components.Usuarios
{
    public sealed class IdNombreDto
    {
        public int Id { get; set; }
        public string Nombre { get; set; } = string.Empty;
    }

    public sealed class ProvinciaDto
    {
        public int Id { get; set; }
        public string Nombre { get; set; } = string.Empty;
    }

    public sealed class CantonDto
    {
        public int Id { get; set; }
        public string Nombre { get; set; } = string.Empty;
        public int ProvinciaId { get; set; }
    }

    public sealed class DistritoDto
    {
        public int Id { get; set; }
        public string Nombre { get; set; } = string.Empty;
        public int CantonId { get; set; }
    }

    public sealed class EmpleadoCreateDto
    {
        // Persona
        public long Cedula { get; set; }
        public string Nombre { get; set; } = string.Empty;
        public string Apellido1 { get; set; } = string.Empty;
        public string Apellido2 { get; set; } = string.Empty;
        public DateTime FechaNacimiento { get; set; }

        // Contacto
        public string Correo { get; set; } = string.Empty;
        public int TipoCorreoId { get; set; }

        public string Telefono { get; set; } = string.Empty;
        public string TelefonoEmergencia { get; set; } = string.Empty;
        public int TipoTelefonoId { get; set; }

        // Dirección (modo nuevo: nombres)
        public string ProvinciaNombre { get; set; } = string.Empty;
        public string CantonNombre { get; set; } = string.Empty;
        public string DistritoNombre { get; set; } = string.Empty;

        // Dirección (modo anterior: por id, se deja por compatibilidad)
        public int DistritoId { get; set; }

        public string DireccionExacta { get; set; } = string.Empty;

        // Colaborador
        public DateTime FechaIngreso { get; set; }
        public decimal SalarioMensual { get; set; }
        public int DepartamentoId { get; set; }
        public int PuestoId { get; set; }
        public bool Activo { get; set; } = false;

        // Usuario
        public string NombreUsuario { get; set; } = string.Empty;
        public string Contrasena { get; set; } = string.Empty;
        public int RolId { get; set; }
    }

    public sealed class UsuariosService
    {
        // Para proyecto académico: salario mínimo fijo (ajustable en código/config si se requiere).
        private const decimal SALARIO_MINIMO = 350000m;
        private const decimal SALARIO_MAXIMO = 4000000m;
        private const int PASSWORD_MIN = 6;

        // Username: solo letras y números (sin espacios ni caracteres especiales)
        private static readonly Regex RxUsername = new("^[A-Za-z0-9]+$", RegexOptions.Compiled);

        // Nombres/apellidos: no permite dígitos (se deja flexible para tildes/espacios/guiones)
        private static readonly Regex RxNombreSinNumeros = new("^[^0-9]+$", RegexOptions.Compiled);

        // Teléfonos: solo números (8-15 dígitos)
        private static readonly Regex RxTelefono = new("^\\d{8,15}$", RegexOptions.Compiled);

        // Correo: regex simple (validación de formulario)
        private static readonly Regex RxEmail = new("^[^\\s@]+@[^\\s@]+\\.[^\\s@]{2,}$", RegexOptions.Compiled | RegexOptions.IgnoreCase);

        private readonly string _cs;
        private readonly CultureInfo _cr = new("es-CR");

        public UsuariosService(IConfiguration configuration)
        {
            _cs = configuration.GetConnectionString("RRHH")
                  ?? configuration.GetConnectionString("DefaultConnection")
                  ?? configuration["ConnectionStrings:RRHH"]
                  ?? configuration["ConnectionStrings:DefaultConnection"]
                  ?? throw new InvalidOperationException("No se encontró ConnectionString RRHH/DefaultConnection.");
        }

        // =========================
        // Catálogos
        // =========================
        public Task<List<IdNombreDto>> GetDepartamentosAsync() => GetIdNombreAsync(
            "SELECT idDepartamento, NombreDepartamento FROM rrhh.departamento ORDER BY idDepartamento;",
            "idDepartamento", "NombreDepartamento");

        public Task<List<IdNombreDto>> GetPuestosAsync() => GetIdNombreAsync(
            "SELECT idPuesto, nombrePuesto FROM rrhh.puesto ORDER BY idPuesto;",
            "idPuesto", "nombrePuesto");

        public Task<List<IdNombreDto>> GetRolesAsync() => GetIdNombreAsync(
            "SELECT idrolcolaborador, nombreRol FROM rrhh.rol ORDER BY idrolcolaborador;",
            "idrolcolaborador", "nombreRol");

        public Task<List<IdNombreDto>> GetTiposCorreoAsync() => GetIdNombreAsync(
            "SELECT idTiposCorreoElectronico, nombreTiposCorreo FROM rrhh.tiposcorreoelectronico ORDER BY idTiposCorreoElectronico;",
            "idTiposCorreoElectronico", "nombreTiposCorreo");

        public Task<List<IdNombreDto>> GetTiposTelefonoAsync() => GetIdNombreAsync(
            "SELECT idTiposTelefono, nombreTiposTelefonocol AS NombreTipoTelefono FROM rrhh.tipostelefono ORDER BY idTiposTelefono;",
            "idTiposTelefono", "NombreTipoTelefono");

        public async Task<List<ProvinciaDto>> GetProvinciasAsync()
        {
            await using var con = new SqlConnection(_cs);
            await con.OpenAsync();

            const string sql = "SELECT idProvincia, nombreProvincia FROM rrhh.provincia ORDER BY idProvincia;";
            await using var cmd = new SqlCommand(sql, con);
            await using var rd = await cmd.ExecuteReaderAsync();

            var list = new List<ProvinciaDto>();
            while (await rd.ReadAsync())
            {
                list.Add(new ProvinciaDto
                {
                    Id = rd.GetInt32(0),
                    Nombre = rd.IsDBNull(1) ? string.Empty : rd.GetString(1)
                });
            }

            return list;
        }

        public async Task<List<CantonDto>> GetCantonesAsync(int provinciaId)
        {
            await using var con = new SqlConnection(_cs);
            await con.OpenAsync();

            const string sql = @"
SELECT idCanton, NombreCantoncol, Provincia_idProvincia
FROM rrhh.canton
WHERE Provincia_idProvincia = @pid
ORDER BY idCanton;";

            await using var cmd = new SqlCommand(sql, con);
            cmd.Parameters.AddWithValue("@pid", provinciaId);
            await using var rd = await cmd.ExecuteReaderAsync();

            var list = new List<CantonDto>();
            while (await rd.ReadAsync())
            {
                list.Add(new CantonDto
                {
                    Id = rd.GetInt32(0),
                    Nombre = rd.IsDBNull(1) ? string.Empty : rd.GetString(1),
                    ProvinciaId = rd.GetInt32(2)
                });
            }

            return list;
        }

        public async Task<List<DistritoDto>> GetDistritosAsync(int cantonId)
        {
            await using var con = new SqlConnection(_cs);
            await con.OpenAsync();

            const string sql = @"
SELECT isDistrito, NombreDistrito, Canton_idCanton
FROM rrhh.distrito
WHERE Canton_idCanton = @cid
ORDER BY isDistrito;";

            await using var cmd = new SqlCommand(sql, con);
            cmd.Parameters.AddWithValue("@cid", cantonId);
            await using var rd = await cmd.ExecuteReaderAsync();

            var list = new List<DistritoDto>();
            while (await rd.ReadAsync())
            {
                list.Add(new DistritoDto
                {
                    Id = rd.GetInt32(0),
                    Nombre = rd.IsDBNull(1) ? string.Empty : rd.GetString(1),
                    CantonId = rd.GetInt32(2)
                });
            }

            return list;
        }

        private static async Task<bool> ExisteDistritoAsync(SqlConnection con, SqlTransaction tx, int distritoId)
        {
            const string sql = @"SELECT COUNT(1) FROM rrhh.distrito WHERE isDistrito = @id;";
            await using var cmd = new SqlCommand(sql, con, tx);
            cmd.Parameters.AddWithValue("@id", distritoId);
            var obj = await cmd.ExecuteScalarAsync();
            var n = obj is null ? 0 : Convert.ToInt32(obj);
            return n > 0;
        }

        private async Task<List<IdNombreDto>> GetIdNombreAsync(string sql, string colId, string colNombre)
        {
            await using var con = new SqlConnection(_cs);
            await con.OpenAsync();

            await using var cmd = new SqlCommand(sql, con);
            await using var rd = await cmd.ExecuteReaderAsync();

            var list = new List<IdNombreDto>();
            while (await rd.ReadAsync())
            {
                list.Add(new IdNombreDto
                {
                    Id = Convert.ToInt32(rd.GetValue(0), _cr),
                    Nombre = rd.IsDBNull(1) ? string.Empty : rd.GetString(1)
                });
            }

            return list;
        }

        // =========================
        // Acciones
        // =========================
        /// <summary>
        /// Pre-validación: valida TODO lo relacionado a Cédula y NombreUsuario (formato + existencia en BD)
        /// antes de validar el resto de campos del formulario.
        /// </summary>
        public async Task<(bool ok, string? error)> ValidarCedulaYUsuarioAsync(long cedula, string nombreUsuario)
        {
            var vCed = ValidarCedulaSolo(cedula);
            if (!vCed.ok) return vCed;

            await using var con = new SqlConnection(_cs);
            await con.OpenAsync();

            // Primero: existencia de cédula.
            if (await ExistePersonaAsync(con, tx: null, cedula))
                return (false, "Ya existe una persona con esa cédula.");

            // Segundo: formato de usuario.
            var vUsr = ValidarUsuarioSolo(nombreUsuario);
            if (!vUsr.ok) return vUsr;

            // Tercero: existencia de usuario.
            if (await ExisteUsuarioAsync(con, tx: null, nombreUsuario))
                return (false, "Ese nombre de usuario ya existe.");

            return (true, null);
        }

        public async Task<(bool ok, string? error, (int idColaborador, int idUsuario)? ids)> CrearEmpleadoAsync(EmpleadoCreateDto dto)
        {
            // Tutor: primero se valida TODO sobre la Cédula, luego TODO sobre el Nombre de usuario,
            // y solo después se validan el resto de campos.
            var vCed = ValidarCedulaSolo(dto.Cedula);
            if (!vCed.ok) return (false, vCed.error, null);

            await using var con = new SqlConnection(_cs);
            await con.OpenAsync();
            await using var tx = await con.BeginTransactionAsync();

            try
            {
                // 1) Validaciones de existencia (primero cédula)
                if (await ExistePersonaAsync(con, (SqlTransaction)tx, dto.Cedula))
                    return (false, "Ya existe una persona con esa cédula.", null);

                // 2) Validaciones de usuario (formato + existencia)
                var vUsr = ValidarUsuarioSolo(dto.NombreUsuario);
                if (!vUsr.ok) return (false, vUsr.error, null);

                if (await ExisteUsuarioAsync(con, (SqlTransaction)tx, dto.NombreUsuario))
                    return (false, "Ese nombre de usuario ya existe.", null);

                // 3) Validar el resto de campos (solo después de Cédula/Usuario)
                var vResto = ValidarResto(dto);
                if (!vResto.ok) return (false, vResto.error, null);

                // 3) Localización (Provincia/Cantón/Distrito) debe venir desde catálogos oficiales
                var distritoId = dto.DistritoId;
                if (distritoId <= 0)
                    return (false, "Debe seleccionar Provincia/Cantón/Distrito desde el catálogo.", null);

                if (!await ExisteDistritoAsync(con, (SqlTransaction)tx, distritoId))
                    return (false, "Distrito inválido. Debe seleccionar un valor del catálogo.", null);

                // 4) ids (no identity)
                var idColab = await NextIdAsync(con, (SqlTransaction)tx, "rrhh.colaborador", "idColaborador");
                var idUsuario = await NextIdAsync(con, (SqlTransaction)tx, "rrhh.usuario", "idusuario");
                var idDireccion = await NextIdAsync(con, (SqlTransaction)tx, "rrhh.direccion", "idDireccion");

                // 4) Insert persona
                const string insPersona = @"
INSERT INTO rrhh.persona (Cedula, Nombre, Apellido1, Apellido2, FechaNacimiento)
VALUES (@cedula, @nombre, @a1, @a2, @fnac);";

                await using (var cmd = new SqlCommand(insPersona, con, (SqlTransaction)tx))
                {
                    cmd.Parameters.AddWithValue("@cedula", dto.Cedula);
                    cmd.Parameters.AddWithValue("@nombre", dto.Nombre.Trim());
                    cmd.Parameters.AddWithValue("@a1", dto.Apellido1.Trim());
                    cmd.Parameters.AddWithValue("@a2", dto.Apellido2.Trim());
                    cmd.Parameters.AddWithValue("@fnac", dto.FechaNacimiento.Date);
                    await cmd.ExecuteNonQueryAsync();
                }

                // 5) Insert colaborador
                const string insColab = @"
INSERT INTO rrhh.colaborador
(FechaIngreso, SalarioBase, Estado, idColaborador, Puesto_idPuesto, Departamento_idDepartamento, Persona_Cedula1)
VALUES
(@fing, @sal, @estado, @id, @puesto, @depto, @cedula);";

                await using (var cmd = new SqlCommand(insColab, con, (SqlTransaction)tx))
                {
                    cmd.Parameters.AddWithValue("@fing", dto.FechaIngreso.Date);
                    cmd.Parameters.AddWithValue("@sal", dto.SalarioMensual);
                    var estadoReal = dto.FechaIngreso.Date == DateTime.Today ? 'A' : 'I';
                    cmd.Parameters.Add("@estado", SqlDbType.Binary, 1).Value = new[] { (byte)estadoReal };
                    cmd.Parameters.AddWithValue("@id", idColab);
                    cmd.Parameters.AddWithValue("@puesto", dto.PuestoId);
                    cmd.Parameters.AddWithValue("@depto", dto.DepartamentoId);
                    cmd.Parameters.AddWithValue("@cedula", dto.Cedula);
                    await cmd.ExecuteNonQueryAsync();
                }

                // 6) Insert usuario
                const string insUsuario = @"
INSERT INTO rrhh.usuario
(idusuario, NombreUsuario, Contrasena, Rol_idrolcolaborador, Colaborador_idColaborador1, Colaborador_Persona_Cedula1)
VALUES
(@id, @u, @p, @rol, @colabId, @cedula);";

                await using (var cmd = new SqlCommand(insUsuario, con, (SqlTransaction)tx))
                {
                    cmd.Parameters.AddWithValue("@id", idUsuario);
                    cmd.Parameters.AddWithValue("@u", dto.NombreUsuario.Trim());
                    cmd.Parameters.AddWithValue("@p", dto.Contrasena);
                    cmd.Parameters.AddWithValue("@rol", dto.RolId);
                    cmd.Parameters.AddWithValue("@colabId", idColab);
                    cmd.Parameters.AddWithValue("@cedula", dto.Cedula);
                    await cmd.ExecuteNonQueryAsync();
                }

                // 7) Insert correo
                const string insCorreo = @"
INSERT INTO rrhh.correo_electronico
(CorreoElectronico, TiposCorreoElectronico_idTiposCorreoElectronico, Persona_Cedula)
VALUES
(@correo, @tipo, @cedula);";

                await using (var cmd = new SqlCommand(insCorreo, con, (SqlTransaction)tx))
                {
                    cmd.Parameters.AddWithValue("@correo", dto.Correo.Trim());
                    cmd.Parameters.AddWithValue("@tipo", dto.TipoCorreoId);
                    cmd.Parameters.AddWithValue("@cedula", dto.Cedula);
                    await cmd.ExecuteNonQueryAsync();
                }

                // 8) Insert teléfono
                const string insTel = @"
INSERT INTO rrhh.telefono
(NumeroTelefono, Telefono_Emergencia, TiposTelefono_idTiposTelefono, Persona_Cedula)
VALUES
(@tel, @emerg, @tipo, @cedula);";

                await using (var cmd = new SqlCommand(insTel, con, (SqlTransaction)tx))
                {
                    cmd.Parameters.AddWithValue("@tel", dto.Telefono.Trim());
                    cmd.Parameters.AddWithValue("@emerg", dto.TelefonoEmergencia.Trim());
                    cmd.Parameters.AddWithValue("@tipo", dto.TipoTelefonoId);
                    cmd.Parameters.AddWithValue("@cedula", dto.Cedula);
                    await cmd.ExecuteNonQueryAsync();
                }

                // 9) Insert dirección
                const string insDir = @"
INSERT INTO rrhh.direccion
(idDireccion, Direccion, Distrito_isDistrito, Persona_Cedula)
VALUES
(@id, @dir, @dist, @cedula);";

                await using (var cmd = new SqlCommand(insDir, con, (SqlTransaction)tx))
                {
                    cmd.Parameters.AddWithValue("@id", idDireccion);
                    cmd.Parameters.AddWithValue("@dir", dto.DireccionExacta.Trim());
                    cmd.Parameters.AddWithValue("@dist", distritoId);
                    cmd.Parameters.AddWithValue("@cedula", dto.Cedula);
                    await cmd.ExecuteNonQueryAsync();
                }

                await tx.CommitAsync();
                return (true, null, (idColab, idUsuario));
            }
            catch (SqlException ex)
            {
                await tx.RollbackAsync();
                return (false, TraducirErrorSqlCrearEmpleado(ex) ?? "No se pudo crear el empleado. Revise los datos ingresados.", null);
            }
            catch (Exception)
            {
                await tx.RollbackAsync();
                return (false, "Ocurrió un error inesperado al crear el empleado.", null);
            }
        }

        public async Task<(bool ok, string? error)> ResetPasswordAsync(string username, string newPassword)
        {
            if (string.IsNullOrWhiteSpace(username))
                return (false, "Debe indicar el usuario.");
            if (string.IsNullOrWhiteSpace(newPassword))
                return (false, "Debe indicar la nueva contraseña.");
            if (newPassword.Trim().Length < PASSWORD_MIN)
                return (false, $"La contraseña debe tener al menos {PASSWORD_MIN} caracteres.");

            await using var con = new SqlConnection(_cs);
            await con.OpenAsync();

            const string upd = "UPDATE rrhh.usuario SET Contrasena = @p WHERE NombreUsuario = @u;";
            await using var cmd = new SqlCommand(upd, con);
            cmd.Parameters.AddWithValue("@u", username.Trim());
            cmd.Parameters.AddWithValue("@p", newPassword);

            try
            {
                var n = await cmd.ExecuteNonQueryAsync();
                if (n <= 0) return (false, "No se encontró el usuario.");
                return (true, null);
            }
            catch (SqlException ex)
            {
                return (false, TraducirErrorSqlCrearEmpleado(ex) ?? "No se pudo actualizar la contraseña.");
            }
            catch (Exception)
            {
                return (false, "Ocurrió un error al actualizar la contraseña.");
            }
        }

        public async Task<(bool ok, string? error)> GenerarHorarioAsync(
            int colabId,
            long cedula,
            DateTime desde,
            DateTime hasta,
            TimeSpan horaEntrada,
            TimeSpan horaSalida)
        {
            desde = desde.Date;
            hasta = hasta.Date;
            if (hasta < desde) (desde, hasta) = (hasta, desde);

            if (horaSalida <= horaEntrada)
                return (false, "La hora de salida debe ser mayor que la hora de entrada.");

            var totales = horaSalida - horaEntrada;

            await using var con = new SqlConnection(_cs);
            await con.OpenAsync();
            await using var tx = await con.BeginTransactionAsync();

            try
            {
                for (var d = desde; d <= hasta; d = d.AddDays(1))
                {
                    const string upd = @"
UPDATE rrhh.horario
SET HoraEntrada = @he, HoraSalida = @hs, HorasTotales = @ht
WHERE FechaInicio = @f AND Colaborador_idColaborador = @colabId AND Colaborador_Persona_Cedula1 = @cedula;";

                    int rows;
                    await using (var cmdU = new SqlCommand(upd, con, (SqlTransaction)tx))
                    {
                        cmdU.Parameters.AddWithValue("@he", horaEntrada);
                        cmdU.Parameters.AddWithValue("@hs", horaSalida);
                        cmdU.Parameters.AddWithValue("@ht", totales);
                        cmdU.Parameters.AddWithValue("@f", d);
                        cmdU.Parameters.AddWithValue("@colabId", colabId);
                        cmdU.Parameters.AddWithValue("@cedula", cedula);
                        rows = await cmdU.ExecuteNonQueryAsync();
                    }

                    if (rows == 0)
                    {
                        const string ins = @"
INSERT INTO rrhh.horario
(FechaInicio, HoraEntrada, HoraSalida, HorasTotales, Colaborador_idColaborador, Colaborador_Persona_Cedula1)
VALUES
(@f, @he, @hs, @ht, @colabId, @cedula);";

                        await using var cmdI = new SqlCommand(ins, con, (SqlTransaction)tx);
                        cmdI.Parameters.AddWithValue("@f", d);
                        cmdI.Parameters.AddWithValue("@he", horaEntrada);
                        cmdI.Parameters.AddWithValue("@hs", horaSalida);
                        cmdI.Parameters.AddWithValue("@ht", totales);
                        cmdI.Parameters.AddWithValue("@colabId", colabId);
                        cmdI.Parameters.AddWithValue("@cedula", cedula);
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

        // =========================
        // Validaciones / helpers
        // =========================

        private static bool TienePrefijoTelefonicoInvalido(string telefono)
        {
            if (string.IsNullOrWhiteSpace(telefono)) return false;
            var t = telefono.Trim();
            return t.StartsWith("1") || t.StartsWith("3") || t.StartsWith("9");
        }

        private static string? TraducirErrorSqlCrearEmpleado(SqlException ex)
        {
            var msg = ex.Message ?? string.Empty;

            if (ex.Number == 2627 || ex.Number == 2601)
            {
                if (msg.Contains("Telefono_Emergencia", StringComparison.OrdinalIgnoreCase) ||
                    msg.Contains("telefono$Telefono_Emergencia", StringComparison.OrdinalIgnoreCase))
                    return "El teléfono de emergencia ya está registrado en el sistema.";

                if (msg.Contains("NumeroTelefono", StringComparison.OrdinalIgnoreCase) ||
                    msg.Contains("telefono$NumeroTelefono", StringComparison.OrdinalIgnoreCase))
                    return "El teléfono ya está registrado en el sistema.";

                if (msg.Contains("CorreoElectronico", StringComparison.OrdinalIgnoreCase) ||
                    msg.Contains("correo", StringComparison.OrdinalIgnoreCase))
                    return "El correo electrónico ya está registrado en el sistema.";

                if (msg.Contains("NombreUsuario", StringComparison.OrdinalIgnoreCase) ||
                    msg.Contains("usuario", StringComparison.OrdinalIgnoreCase))
                    return "El nombre de usuario ya existe.";

                if (msg.Contains("Cedula", StringComparison.OrdinalIgnoreCase) ||
                    msg.Contains("persona", StringComparison.OrdinalIgnoreCase))
                    return "Ya existe una persona con esa cédula.";

                return "Ya existe un registro con esos datos. Revise cédula, usuario, correo y teléfonos.";
            }

            if (ex.Number == 547)
                return "No se pudo guardar el empleado porque uno de los datos relacionados no es válido.";

            if (ex.Number == 515)
                return "Faltan datos obligatorios para completar el registro del empleado.";

            if (ex.Number == 245 || ex.Number == 8114)
                return "Hay datos con formato inválido. Revise números, fechas y catálogos seleccionados.";

            return null;
        }

        private static (bool ok, string? error) ValidarCedulaSolo(long cedula)
        {
            if (cedula <= 0) return (false, "Cédula inválida.");

            // Cédula: 9 a 12 dígitos y solo números.
            var cedTxt = cedula.ToString(CultureInfo.InvariantCulture);
            if (cedTxt.Length < 9 || cedTxt.Length > 12)
                return (false, "La cédula debe tener entre 9 y 12 dígitos.");
            if (!cedTxt.All(char.IsDigit))
                return (false, "La cédula solo puede contener números.");

            return (true, null);
        }

        private static (bool ok, string? error) ValidarUsuarioSolo(string nombreUsuario)
        {
            if (string.IsNullOrWhiteSpace(nombreUsuario))
                return (false, "Nombre de usuario requerido.");

            // Usuario: no permitir caracteres especiales (solo letras y números).
            var u = nombreUsuario.Trim();
            if (!RxUsername.IsMatch(u))
                return (false, "El nombre de usuario no debe contener espacios ni caracteres especiales (solo letras y números).");

            return (true, null);
        }

        private static (bool ok, string? error) ValidarResto(EmpleadoCreateDto dto)
        {
            // NOTA: aquí NO se valida cédula ni nombre de usuario.

            if (string.IsNullOrWhiteSpace(dto.Nombre)) return (false, "Nombre es requerido.");
            if (string.IsNullOrWhiteSpace(dto.Apellido1)) return (false, "Apellido 1 es requerido.");
            if (string.IsNullOrWhiteSpace(dto.Apellido2)) return (false, "Apellido 2 es requerido.");

            // Nombre y apellidos: NO permitir números.
            if (!RxNombreSinNumeros.IsMatch(dto.Nombre)) return (false, "Nombre inválido (no se permiten números).");
            if (!RxNombreSinNumeros.IsMatch(dto.Apellido1)) return (false, "Apellido 1 inválido (no se permiten números).");
            if (!RxNombreSinNumeros.IsMatch(dto.Apellido2)) return (false, "Apellido 2 inválido (no se permiten números).");

            // Mayor de edad (>= 18)
            var hoy = DateTime.Today;
            var mayorEdad = hoy.AddYears(-18);
            if (dto.FechaNacimiento.Date > mayorEdad)
                return (false, "No se puede registrar: la persona es menor de edad (debe tener 18 años o más).");

            // Salario: mínimo salario mínimo y máximo 2,000,000.
            if (dto.SalarioMensual < SALARIO_MINIMO || dto.SalarioMensual > SALARIO_MAXIMO)
                return (false, $"El salario mensual debe estar entre {SALARIO_MINIMO:N0} y {SALARIO_MAXIMO:N0}.");

            // Tutor: la fecha de ingreso NO puede ser en el pasado.
            if (dto.FechaIngreso.Date < hoy)
                return (false, "La fecha de ingreso no puede ser en el pasado.");

            if (dto.DepartamentoId <= 0) return (false, "Debe seleccionar un departamento.");
            if (dto.PuestoId <= 0) return (false, "Debe seleccionar un puesto.");

            // Contraseña / Rol (después de cédula/usuario)
            if (string.IsNullOrWhiteSpace(dto.Contrasena)) return (false, "Contraseña requerida.");
            if (dto.Contrasena.Trim().Length < PASSWORD_MIN) return (false, $"La contraseña debe tener al menos {PASSWORD_MIN} caracteres.");
            if (dto.RolId <= 0) return (false, "Debe seleccionar un rol.");

            // Correo
            if (string.IsNullOrWhiteSpace(dto.Correo)) return (false, "Correo requerido.");
            var correo = dto.Correo.Trim();
            if (!RxEmail.IsMatch(correo)) return (false, "Correo inválido.");
            if (dto.TipoCorreoId <= 0) return (false, "Debe seleccionar un tipo de correo.");

            if (string.IsNullOrWhiteSpace(dto.Telefono)) return (false, "Teléfono requerido.");
            if (string.IsNullOrWhiteSpace(dto.TelefonoEmergencia)) return (false, "Teléfono de emergencia requerido.");
            if (dto.TipoTelefonoId <= 0) return (false, "Debe seleccionar un tipo de teléfono.");

            // Teléfonos: exactamente 8 dígitos y no pueden iniciar con 1, 3 o 9.
            var telefono = dto.Telefono.Trim();
            var telEmerg = dto.TelefonoEmergencia.Trim();

            if (!RxTelefono.IsMatch(telefono)) return (false, "El teléfono debe tener exactamente 8 números.");
            if (!RxTelefono.IsMatch(telEmerg)) return (false, "El teléfono de emergencia debe tener exactamente 8 números.");

            if (TienePrefijoTelefonicoInvalido(telefono)) return (false, "El teléfono no puede iniciar con 1, 3 o 9.");
            if (TienePrefijoTelefonicoInvalido(telEmerg)) return (false, "El teléfono de emergencia no puede iniciar con 1, 3 o 9.");

            if (telefono == telEmerg) return (false, "El teléfono y el teléfono de emergencia no pueden ser iguales.");

            // Dirección: debe seleccionarse desde catálogos (no texto libre).
            if (dto.DistritoId <= 0)
                return (false, "Debe seleccionar Provincia/Cantón/Distrito desde el catálogo.");

            if (string.IsNullOrWhiteSpace(dto.DireccionExacta)) return (false, "Dirección exacta requerida.");

            return (true, null);
        }

        private static string Norm(string s) => (s ?? string.Empty).Trim();

        private static async Task<bool> ExistePersonaAsync(SqlConnection con, SqlTransaction? tx, long cedula)
        {
            const string sql = "SELECT COUNT(1) FROM rrhh.persona WHERE Cedula = @c;";
            await using var cmd = tx is null ? new SqlCommand(sql, con) : new SqlCommand(sql, con, tx);
            cmd.Parameters.AddWithValue("@c", cedula);
            return Convert.ToInt32(await cmd.ExecuteScalarAsync()) > 0;
        }

        private static async Task<bool> ExisteUsuarioAsync(SqlConnection con, SqlTransaction? tx, string username)
        {
            const string sql = "SELECT COUNT(1) FROM rrhh.usuario WHERE NombreUsuario = @u;";
            await using var cmd = tx is null ? new SqlCommand(sql, con) : new SqlCommand(sql, con, tx);
            cmd.Parameters.AddWithValue("@u", username.Trim());
            return Convert.ToInt32(await cmd.ExecuteScalarAsync()) > 0;
        }

        private static async Task<int> NextIdAsync(SqlConnection con, SqlTransaction tx, string table, string col)
        {
            var sql = $"SELECT ISNULL(MAX({col}), 0) FROM {table};";
            await using var cmd = new SqlCommand(sql, con, tx);
            return Convert.ToInt32(await cmd.ExecuteScalarAsync()) + 1;
        }

        // =========================
        // GetOrCreate Localidades
        // =========================
        private static async Task<int> GetOrCreateProvinciaAsync(SqlConnection con, SqlTransaction tx, string provinciaNombre)
        {
            var nombre = Norm(provinciaNombre);
            const string sel = @"
SELECT TOP(1) idProvincia
FROM rrhh.provincia
WHERE UPPER(LTRIM(RTRIM(nombreProvincia))) = UPPER(@n);";

            await using (var cmd = new SqlCommand(sel, con, tx))
            {
                cmd.Parameters.Add("@n", SqlDbType.VarChar, 50).Value = nombre;
                var obj = await cmd.ExecuteScalarAsync();
                if (obj is not null && obj != DBNull.Value)
                    return Convert.ToInt32(obj);
            }

            var newId = await NextIdAsync(con, tx, "rrhh.provincia", "idProvincia");

            const string ins = "INSERT INTO rrhh.provincia (idProvincia, nombreProvincia) VALUES (@id, @n);";
            await using (var cmd = new SqlCommand(ins, con, tx))
            {
                cmd.Parameters.Add("@id", SqlDbType.Int).Value = newId;
                cmd.Parameters.Add("@n", SqlDbType.VarChar, 50).Value = nombre;
                await cmd.ExecuteNonQueryAsync();
            }

            return newId;
        }

        private static async Task<int> GetOrCreateCantonAsync(SqlConnection con, SqlTransaction tx, int provinciaId, string cantonNombre)
        {
            var nombre = Norm(cantonNombre);

            const string sel = @"
SELECT TOP(1) idCanton
FROM rrhh.canton
WHERE Provincia_idProvincia = @pid
  AND UPPER(LTRIM(RTRIM(NombreCantoncol))) = UPPER(@n);";

            await using (var cmd = new SqlCommand(sel, con, tx))
            {
                cmd.Parameters.Add("@pid", SqlDbType.Int).Value = provinciaId;
                cmd.Parameters.Add("@n", SqlDbType.VarChar, 80).Value = nombre;

                var obj = await cmd.ExecuteScalarAsync();
                if (obj is not null && obj != DBNull.Value)
                    return Convert.ToInt32(obj);
            }

            var newId = await NextIdAsync(con, tx, "rrhh.canton", "idCanton");

            const string ins = @"
INSERT INTO rrhh.canton (idCanton, NombreCantoncol, Provincia_idProvincia)
VALUES (@id, @n, @pid);";

            await using (var cmd = new SqlCommand(ins, con, tx))
            {
                cmd.Parameters.Add("@id", SqlDbType.Int).Value = newId;
                cmd.Parameters.Add("@n", SqlDbType.VarChar, 80).Value = nombre;
                cmd.Parameters.Add("@pid", SqlDbType.Int).Value = provinciaId;
                await cmd.ExecuteNonQueryAsync();
            }

            return newId;
        }

        private static async Task<int> GetOrCreateDistritoAsync(SqlConnection con, SqlTransaction tx, int cantonId, string distritoNombre)
        {
            var nombre = Norm(distritoNombre);

            const string sel = @"
SELECT TOP(1) isDistrito
FROM rrhh.distrito
WHERE Canton_idCanton = @cid
  AND UPPER(LTRIM(RTRIM(NombreDistrito))) = UPPER(@n);";

            await using (var cmd = new SqlCommand(sel, con, tx))
            {
                cmd.Parameters.Add("@cid", SqlDbType.Int).Value = cantonId;
                cmd.Parameters.Add("@n", SqlDbType.VarChar, 80).Value = nombre;

                var obj = await cmd.ExecuteScalarAsync();
                if (obj is not null && obj != DBNull.Value)
                    return Convert.ToInt32(obj);
            }

            var newId = await NextIdAsync(con, tx, "rrhh.distrito", "isDistrito");

            const string ins = @"
INSERT INTO rrhh.distrito (isDistrito, NombreDistrito, Canton_idCanton)
VALUES (@id, @n, @cid);";

            await using (var cmd = new SqlCommand(ins, con, tx))
            {
                cmd.Parameters.Add("@id", SqlDbType.Int).Value = newId;
                cmd.Parameters.Add("@n", SqlDbType.VarChar, 80).Value = nombre;
                cmd.Parameters.Add("@cid", SqlDbType.Int).Value = cantonId;
                await cmd.ExecuteNonQueryAsync();
            }

            return newId;
        }
    }
}