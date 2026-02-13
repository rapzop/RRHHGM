using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore;
using RRHHGM.Data.Entities;

namespace RRHHGM.Data;

public partial class RRHHContext : DbContext
{
    public RRHHContext()
    {
    }

    public RRHHContext(DbContextOptions<RRHHContext> options)
        : base(options)
    {
    }

    public virtual DbSet<Aguinaldo> Aguinaldos { get; set; }

    public virtual DbSet<Asistencium> Asistencia { get; set; }

    public virtual DbSet<Bitacora> Bitacoras { get; set; }

    public virtual DbSet<Canton> Cantons { get; set; }

    public virtual DbSet<Colaborador> Colaboradors { get; set; }

    public virtual DbSet<CorreoElectronico> CorreoElectronicos { get; set; }

    public virtual DbSet<Departamento> Departamentos { get; set; }

    public virtual DbSet<Direccion> Direccions { get; set; }

    public virtual DbSet<Distrito> Distritos { get; set; }

    public virtual DbSet<Evaluacionrendimiento> Evaluacionrendimientos { get; set; }

    public virtual DbSet<Horario> Horarios { get; set; }

    public virtual DbSet<Horesextra> Horesextras { get; set; }

    public virtual DbSet<Incapacidade> Incapacidades { get; set; }

    public virtual DbSet<Liquidacion> Liquidacions { get; set; }

    public virtual DbSet<Movimiento> Movimientos { get; set; }

    public virtual DbSet<Nomina> Nominas { get; set; }

    public virtual DbSet<Notificacione> Notificaciones { get; set; }

    public virtual DbSet<Permiso> Permisos { get; set; }

    public virtual DbSet<Persona> Personas { get; set; }

    public virtual DbSet<Provincium> Provincia { get; set; }

    public virtual DbSet<Puesto> Puestos { get; set; }

    public virtual DbSet<Rol> Rols { get; set; }

    public virtual DbSet<Telefono> Telefonos { get; set; }

    public virtual DbSet<Tipoincapacidad> Tipoincapacidads { get; set; }

    public virtual DbSet<Tipoliquidacion> Tipoliquidacions { get; set; }

    public virtual DbSet<Tipopermiso> Tipopermisos { get; set; }

    public virtual DbSet<Tiposcorreoelectronico> Tiposcorreoelectronicos { get; set; }

    public virtual DbSet<Tipostelefono> Tipostelefonos { get; set; }

    public virtual DbSet<Usuario> Usuarios { get; set; }

    public virtual DbSet<Vacacione> Vacaciones { get; set; }

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    {
        if (!optionsBuilder.IsConfigured)
        {
            return; ;
        }
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Aguinaldo>(entity =>
        {
            entity.HasKey(e => new { e.Ano, e.ColaboradorIdColaborador, e.ColaboradorPersonaCedula1 }).HasName("PK_aguinaldo_Ano");

            entity.ToTable("aguinaldo", "rrhh");

            entity.HasIndex(e => new { e.ColaboradorIdColaborador, e.ColaboradorPersonaCedula1 }, "fk_Aguinaldo_Colaborador1_idx");

            entity.Property(e => e.ColaboradorIdColaborador).HasColumnName("Colaborador_idColaborador");
            entity.Property(e => e.ColaboradorPersonaCedula1).HasColumnName("Colaborador_Persona_Cedula1");
            entity.Property(e => e.Monto).HasColumnType("decimal(18, 2)");

            entity.HasOne(d => d.Colaborador).WithMany(p => p.Aguinaldos)
                .HasForeignKey(d => new { d.ColaboradorIdColaborador, d.ColaboradorPersonaCedula1 })
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("aguinaldo$fk_Aguinaldo_Colaborador1");
        });

        modelBuilder.Entity<Asistencium>(entity =>
        {
            entity.HasKey(e => new { e.Fecha, e.ColaboradorIdColaborador, e.ColaboradorPersonaCedula1 }).HasName("PK_asistencia_Fecha");

            entity.ToTable("asistencia", "rrhh");

            entity.HasIndex(e => new { e.ColaboradorIdColaborador, e.ColaboradorPersonaCedula1 }, "fk_Asistencia_Colaborador1_idx");

            entity.HasIndex(e => e.MovimientosIdMovimientos, "fk_Asistencia_Movimientos1_idx");

            entity.Property(e => e.ColaboradorIdColaborador).HasColumnName("Colaborador_idColaborador");
            entity.Property(e => e.ColaboradorPersonaCedula1).HasColumnName("Colaborador_Persona_Cedula1");
            entity.Property(e => e.MovimientosIdMovimientos).HasColumnName("Movimientos_idMovimientos");

            entity.HasOne(d => d.MovimientosIdMovimientosNavigation).WithMany(p => p.Asistencia)
                .HasForeignKey(d => d.MovimientosIdMovimientos)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("asistencia$fk_Asistencia_Movimientos1");

            entity.HasOne(d => d.Colaborador).WithMany(p => p.Asistencia)
                .HasForeignKey(d => new { d.ColaboradorIdColaborador, d.ColaboradorPersonaCedula1 })
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("asistencia$fk_Asistencia_Colaborador1");
        });

        modelBuilder.Entity<Bitacora>(entity =>
        {
            entity.HasKey(e => new { e.IdBitacora, e.UsuarioIdusuario, e.UsuarioColaboradorIdColaborador1, e.UsuarioColaboradorPersonaCedula1 }).HasName("PK_bitacora_idBitacora");

            entity.ToTable("bitacora", "rrhh");

            entity.HasIndex(e => e.UsuarioIdusuario, "fk_Bitacora_Usuario1_idx");

            entity.Property(e => e.IdBitacora).HasColumnName("idBitacora");
            entity.Property(e => e.UsuarioIdusuario).HasColumnName("Usuario_idusuario");
            entity.Property(e => e.UsuarioColaboradorIdColaborador1).HasColumnName("Usuario_Colaborador_idColaborador1");
            entity.Property(e => e.UsuarioColaboradorPersonaCedula1).HasColumnName("Usuario_Colaborador_Persona_Cedula1");
            entity.Property(e => e.Accion).HasMaxLength(50);
            entity.Property(e => e.Descripcion).HasMaxLength(300);
            entity.Property(e => e.Fecha).HasColumnName("fecha");

            entity.HasOne(d => d.UsuarioIdusuarioNavigation).WithMany(p => p.Bitacoras)
                .HasPrincipalKey(p => p.Idusuario)
                .HasForeignKey(d => d.UsuarioIdusuario)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("bitacora$fk_Bitacora_Usuario1");
        });

        modelBuilder.Entity<Canton>(entity =>
        {
            entity.HasKey(e => e.IdCanton).HasName("PK_canton_idCanton");

            entity.ToTable("canton", "rrhh");

            entity.HasIndex(e => e.ProvinciaIdProvincia, "fk_Canton_Provincia1_idx");

            entity.Property(e => e.IdCanton)
                .ValueGeneratedNever()
                .HasColumnName("idCanton");
            entity.Property(e => e.NombreCantoncol).HasMaxLength(100);
            entity.Property(e => e.ProvinciaIdProvincia).HasColumnName("Provincia_idProvincia");

            entity.HasOne(d => d.ProvinciaIdProvinciaNavigation).WithMany(p => p.Cantons)
                .HasForeignKey(d => d.ProvinciaIdProvincia)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("canton$fk_Canton_Provincia1");
        });

        modelBuilder.Entity<Colaborador>(entity =>
        {
            entity.HasKey(e => new { e.IdColaborador, e.PersonaCedula1 }).HasName("PK_colaborador_idColaborador");

            entity.ToTable("colaborador", "rrhh");

            entity.HasIndex(e => e.IdColaborador, "colaborador$uq_colaborador_id").IsUnique();

            entity.HasIndex(e => e.DepartamentoIdDepartamento, "fk_Colaborador_Departamento1_idx");

            entity.HasIndex(e => e.PersonaCedula1, "fk_Colaborador_Persona1_idx");

            entity.HasIndex(e => e.PuestoIdPuesto, "fk_Colaborador_Puesto1_idx");

            entity.Property(e => e.IdColaborador).HasColumnName("idColaborador");
            entity.Property(e => e.PersonaCedula1).HasColumnName("Persona_Cedula1");
            entity.Property(e => e.DepartamentoIdDepartamento).HasColumnName("Departamento_idDepartamento");
            entity.Property(e => e.Estado)
                .HasMaxLength(1)
                .IsFixedLength();
            entity.Property(e => e.PuestoIdPuesto).HasColumnName("Puesto_idPuesto");
            entity.Property(e => e.SalarioBase).HasColumnType("decimal(18, 2)");

            entity.HasOne(d => d.DepartamentoIdDepartamentoNavigation).WithMany(p => p.Colaboradors)
                .HasForeignKey(d => d.DepartamentoIdDepartamento)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("colaborador$fk_Colaborador_Departamento1");

            entity.HasOne(d => d.PersonaCedula1Navigation).WithMany(p => p.Colaboradors)
                .HasForeignKey(d => d.PersonaCedula1)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("colaborador$fk_Colaborador_Persona1");

            entity.HasOne(d => d.PuestoIdPuestoNavigation).WithMany(p => p.Colaboradors)
                .HasForeignKey(d => d.PuestoIdPuesto)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("colaborador$fk_Colaborador_Puesto1");
        });

        modelBuilder.Entity<CorreoElectronico>(entity =>
        {
            entity.HasKey(e => new { e.CorreoElectronico1, e.PersonaCedula }).HasName("PK_correo_electronico_CorreoElectronico");

            entity.ToTable("correo_electronico", "rrhh");

            entity.HasIndex(e => e.PersonaCedula, "fk_Correo_electronico_Persona1_idx");

            entity.HasIndex(e => e.TiposCorreoElectronicoIdTiposCorreoElectronico, "fk_Correo_electronico_TiposCorreoElectronico1_idx");

            entity.Property(e => e.CorreoElectronico1)
                .HasMaxLength(100)
                .HasColumnName("CorreoElectronico");
            entity.Property(e => e.PersonaCedula).HasColumnName("Persona_Cedula");
            entity.Property(e => e.TiposCorreoElectronicoIdTiposCorreoElectronico).HasColumnName("TiposCorreoElectronico_idTiposCorreoElectronico");

            entity.HasOne(d => d.PersonaCedulaNavigation).WithMany(p => p.CorreoElectronicos)
                .HasForeignKey(d => d.PersonaCedula)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("correo_electronico$fk_Correo_electronico_Persona1");

            entity.HasOne(d => d.TiposCorreoElectronicoIdTiposCorreoElectronicoNavigation).WithMany(p => p.CorreoElectronicos)
                .HasForeignKey(d => d.TiposCorreoElectronicoIdTiposCorreoElectronico)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("correo_electronico$fk_Correo_electronico_TiposCorreoElectronico1");
        });

        modelBuilder.Entity<Departamento>(entity =>
        {
            entity.HasKey(e => e.IdDepartamento).HasName("PK_departamento_idDepartamento");

            entity.ToTable("departamento", "rrhh");

            entity.Property(e => e.IdDepartamento)
                .ValueGeneratedNever()
                .HasColumnName("idDepartamento");
            entity.Property(e => e.NombreDepartamento)
                .HasMaxLength(100)
                .HasColumnName("nombreDepartamento");
        });

        modelBuilder.Entity<Direccion>(entity =>
        {
            entity.HasKey(e => new { e.IdDireccion, e.PersonaCedula }).HasName("PK_direccion_idDireccion");

            entity.ToTable("direccion", "rrhh");

            entity.HasIndex(e => e.DistritoIsDistrito, "fk_Direccion_Distrito1_idx");

            entity.HasIndex(e => e.PersonaCedula, "fk_Direccion_Persona1_idx");

            entity.Property(e => e.IdDireccion).HasColumnName("idDireccion");
            entity.Property(e => e.PersonaCedula).HasColumnName("Persona_Cedula");
            entity.Property(e => e.Direccion1)
                .HasMaxLength(100)
                .HasColumnName("Direccion");
            entity.Property(e => e.DistritoIsDistrito).HasColumnName("Distrito_isDistrito");

            entity.HasOne(d => d.DistritoIsDistritoNavigation).WithMany(p => p.Direccions)
                .HasForeignKey(d => d.DistritoIsDistrito)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("direccion$fk_Direccion_Distrito1");

            entity.HasOne(d => d.PersonaCedulaNavigation).WithMany(p => p.Direccions)
                .HasForeignKey(d => d.PersonaCedula)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("direccion$fk_Direccion_Persona1");
        });

        modelBuilder.Entity<Distrito>(entity =>
        {
            entity.HasKey(e => e.IsDistrito).HasName("PK_distrito_isDistrito");

            entity.ToTable("distrito", "rrhh");

            entity.HasIndex(e => e.CantonIdCanton, "fk_Distrito_Canton1_idx");

            entity.Property(e => e.IsDistrito)
                .ValueGeneratedNever()
                .HasColumnName("isDistrito");
            entity.Property(e => e.CantonIdCanton).HasColumnName("Canton_idCanton");
            entity.Property(e => e.NombreDistrito).HasMaxLength(100);

            entity.HasOne(d => d.CantonIdCantonNavigation).WithMany(p => p.Distritos)
                .HasForeignKey(d => d.CantonIdCanton)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("distrito$fk_Distrito_Canton1");
        });

        modelBuilder.Entity<Evaluacionrendimiento>(entity =>
        {
            entity.HasKey(e => new { e.FechaEvaluacion, e.ColaboradorIdColaborador, e.ColaboradorPersonaCedula1 }).HasName("PK_evaluacionrendimiento_Fecha_Evaluacion");

            entity.ToTable("evaluacionrendimiento", "rrhh");

            entity.HasIndex(e => new { e.ColaboradorIdColaborador, e.ColaboradorPersonaCedula1 }, "fk_EvaluacionRendimiento_Colaborador1_idx");

            entity.Property(e => e.FechaEvaluacion).HasColumnName("Fecha_Evaluacion");
            entity.Property(e => e.ColaboradorIdColaborador).HasColumnName("Colaborador_idColaborador");
            entity.Property(e => e.ColaboradorPersonaCedula1).HasColumnName("Colaborador_Persona_Cedula1");
            entity.Property(e => e.HorasTrabajadas).HasColumnType("decimal(10, 2)");
            entity.Property(e => e.PorcenAsistencia).HasColumnType("decimal(5, 2)");
            entity.Property(e => e.Puntaje).HasColumnType("decimal(5, 2)");

            entity.HasOne(d => d.Colaborador).WithMany(p => p.Evaluacionrendimientos)
                .HasForeignKey(d => new { d.ColaboradorIdColaborador, d.ColaboradorPersonaCedula1 })
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("evaluacionrendimiento$fk_EvaluacionRendimiento_Colaborador1");
        });

        modelBuilder.Entity<Horario>(entity =>
        {
            entity.HasKey(e => new { e.FechaInicio, e.ColaboradorIdColaborador, e.ColaboradorPersonaCedula1 }).HasName("PK_horario_FechaInicio");

            entity.ToTable("horario", "rrhh");

            entity.HasIndex(e => new { e.ColaboradorIdColaborador, e.ColaboradorPersonaCedula1 }, "fk_Horario_Colaborador1_idx");

            entity.Property(e => e.ColaboradorIdColaborador).HasColumnName("Colaborador_idColaborador");
            entity.Property(e => e.ColaboradorPersonaCedula1).HasColumnName("Colaborador_Persona_Cedula1");

            entity.HasOne(d => d.Colaborador).WithMany(p => p.Horarios)
                .HasForeignKey(d => new { d.ColaboradorIdColaborador, d.ColaboradorPersonaCedula1 })
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("horario$fk_Horario_Colaborador1");
        });

        modelBuilder.Entity<Horesextra>(entity =>
        {
            entity.HasKey(e => new { e.FechaSolicitud, e.ColaboradorIdColaborador, e.ColaboradorPersonaCedula1 }).HasName("PK_horesextras_FechaSolicitud");

            entity.ToTable("horesextras", "rrhh");

            entity.HasIndex(e => new { e.ColaboradorIdColaborador, e.ColaboradorPersonaCedula1 }, "fk_HoresExtras_Colaborador1_idx");

            entity.Property(e => e.FechaSolicitud).HasPrecision(0);
            entity.Property(e => e.ColaboradorIdColaborador).HasColumnName("Colaborador_idColaborador");
            entity.Property(e => e.ColaboradorPersonaCedula1).HasColumnName("Colaborador_Persona_Cedula1");
            entity.Property(e => e.Estado)
                .HasMaxLength(1)
                .IsFixedLength();
            entity.Property(e => e.MontoHoraExtra).HasColumnType("decimal(18, 2)");

            entity.HasOne(d => d.Colaborador).WithMany(p => p.Horesextras)
                .HasForeignKey(d => new { d.ColaboradorIdColaborador, d.ColaboradorPersonaCedula1 })
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("horesextras$fk_HoresExtras_Colaborador1");
        });

        modelBuilder.Entity<Incapacidade>(entity =>
        {
            entity.HasKey(e => new { e.FechaInicio, e.FechaFinaliza, e.ColaboradorIdColaborador, e.ColaboradorPersonaCedula1 }).HasName("PK_incapacidades_fechaInicio");

            entity.ToTable("incapacidades", "rrhh");

            entity.HasIndex(e => new { e.ColaboradorIdColaborador, e.ColaboradorPersonaCedula1 }, "fk_Incapacidades_Colaborador1_idx");

            entity.HasIndex(e => e.TipoIncapacidadIdIncapacidad, "fk_Incapacidades_TipoIncapacidad1_idx");

            entity.Property(e => e.FechaInicio).HasColumnName("fechaInicio");
            entity.Property(e => e.FechaFinaliza).HasColumnName("fechaFinaliza");
            entity.Property(e => e.ColaboradorIdColaborador).HasColumnName("Colaborador_idColaborador");
            entity.Property(e => e.ColaboradorPersonaCedula1).HasColumnName("Colaborador_Persona_Cedula1");
            entity.Property(e => e.DocumentoAdjunto).HasMaxLength(225);
            entity.Property(e => e.Estado)
                .HasMaxLength(1)
                .IsFixedLength();
            entity.Property(e => e.Motivo).HasMaxLength(200);
            entity.Property(e => e.TipoIncapacidadIdIncapacidad).HasColumnName("TipoIncapacidad_idIncapacidad");

            entity.HasOne(d => d.TipoIncapacidadIdIncapacidadNavigation).WithMany(p => p.Incapacidades)
                .HasForeignKey(d => d.TipoIncapacidadIdIncapacidad)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("incapacidades$fk_Incapacidades_TipoIncapacidad1");

            entity.HasOne(d => d.Colaborador).WithMany(p => p.Incapacidades)
                .HasForeignKey(d => new { d.ColaboradorIdColaborador, d.ColaboradorPersonaCedula1 })
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("incapacidades$fk_Incapacidades_Colaborador1");
        });

        modelBuilder.Entity<Liquidacion>(entity =>
        {
            entity.HasKey(e => new { e.IdLiquidacion, e.ColaboradorIdColaborador, e.ColaboradorPersonaCedula1 }).HasName("PK_liquidacion_idLiquidacion");

            entity.ToTable("liquidacion", "rrhh");

            entity.HasIndex(e => new { e.ColaboradorIdColaborador, e.ColaboradorPersonaCedula1 }, "fk_Liquidacion_Colaborador1_idx");

            entity.HasIndex(e => e.TipoLiquidacionIdLiquidacion, "fk_Liquidacion_TipoLiquidacion1_idx");

            entity.Property(e => e.IdLiquidacion).HasColumnName("idLiquidacion");
            entity.Property(e => e.ColaboradorIdColaborador).HasColumnName("Colaborador_idColaborador");
            entity.Property(e => e.ColaboradorPersonaCedula1).HasColumnName("Colaborador_Persona_Cedula1");
            entity.Property(e => e.MontoLiquidacion).HasColumnType("decimal(18, 2)");
            entity.Property(e => e.TipoLiquidacionIdLiquidacion).HasColumnName("TipoLiquidacion_idLiquidacion");

            entity.HasOne(d => d.TipoLiquidacionIdLiquidacionNavigation).WithMany(p => p.Liquidacions)
                .HasForeignKey(d => d.TipoLiquidacionIdLiquidacion)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("liquidacion$fk_Liquidacion_TipoLiquidacion1");

            entity.HasOne(d => d.Colaborador).WithMany(p => p.Liquidacions)
                .HasForeignKey(d => new { d.ColaboradorIdColaborador, d.ColaboradorPersonaCedula1 })
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("liquidacion$fk_Liquidacion_Colaborador1");
        });

        modelBuilder.Entity<Movimiento>(entity =>
        {
            entity.HasKey(e => e.IdMovimientos).HasName("PK_movimientos_idMovimientos");

            entity.ToTable("movimientos", "rrhh");

            entity.Property(e => e.IdMovimientos)
                .ValueGeneratedNever()
                .HasColumnName("idMovimientos");
            entity.Property(e => e.Descripcion).HasMaxLength(50);
            entity.Property(e => e.EsEntrada)
                .HasMaxLength(1)
                .IsFixedLength();
        });

        modelBuilder.Entity<Nomina>(entity =>
        {
            entity.HasKey(e => e.IdNomina).HasName("PK_nomina_idNomina");

            entity.ToTable("nomina", "rrhh");

            entity.HasIndex(e => new { e.ColaboradorIdColaborador, e.ColaboradorPersonaCedula1 }, "fk_Nomina_Colaborador1_idx");

            entity.Property(e => e.IdNomina)
                .ValueGeneratedNever()
                .HasColumnName("idNomina");
            entity.Property(e => e.ColaboradorIdColaborador).HasColumnName("Colaborador_idColaborador");
            entity.Property(e => e.ColaboradorPersonaCedula1).HasColumnName("Colaborador_Persona_Cedula1");
            entity.Property(e => e.Deducciones).HasColumnType("decimal(18, 2)");
            entity.Property(e => e.Estado)
                .HasMaxLength(1)
                .IsFixedLength();
            entity.Property(e => e.HorasExtras).HasColumnType("decimal(18, 2)");
            entity.Property(e => e.SalarioBase)
                .HasColumnType("decimal(18, 2)")
                .HasColumnName("salarioBase");
            entity.Property(e => e.SalarioNeto).HasColumnType("decimal(18, 2)");

            entity.HasOne(d => d.Colaborador).WithMany(p => p.Nominas)
                .HasForeignKey(d => new { d.ColaboradorIdColaborador, d.ColaboradorPersonaCedula1 })
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("nomina$fk_Nomina_Colaborador1");
        });

        modelBuilder.Entity<Notificacione>(entity =>
        {
            entity.HasKey(e => new { e.IdNotificacion, e.ColaboradorIdColaborador, e.ColaboradorPersonaCedula1 }).HasName("PK_notificaciones_idNotificacion");

            entity.ToTable("notificaciones", "rrhh");

            entity.HasIndex(e => new { e.ColaboradorIdColaborador, e.ColaboradorPersonaCedula1 }, "fk_Notificaciones_Colaborador1_idx");

            entity.Property(e => e.IdNotificacion).HasColumnName("idNotificacion");
            entity.Property(e => e.ColaboradorIdColaborador).HasColumnName("Colaborador_idColaborador");
            entity.Property(e => e.ColaboradorPersonaCedula1).HasColumnName("Colaborador_Persona_Cedula1");
            entity.Property(e => e.DatoNotificacion).HasMaxLength(100);
            entity.Property(e => e.Leida)
                .HasMaxLength(1)
                .IsFixedLength();

            entity.HasOne(d => d.Colaborador).WithMany(p => p.Notificaciones)
                .HasForeignKey(d => new { d.ColaboradorIdColaborador, d.ColaboradorPersonaCedula1 })
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("notificaciones$fk_Notificaciones_Colaborador1");
        });

        modelBuilder.Entity<Permiso>(entity =>
        {
            entity.HasKey(e => new { e.FechaInicio, e.FechaFinaliza, e.ColaboradorIdColaborador, e.ColaboradorPersonaCedula1 }).HasName("PK_permiso_FechaInicio");

            entity.ToTable("permiso", "rrhh");

            entity.HasIndex(e => new { e.ColaboradorIdColaborador, e.ColaboradorPersonaCedula1 }, "fk_Permiso_Colaborador1_idx");

            entity.HasIndex(e => e.TipoPermisoIdPermiso, "fk_Permiso_TipoPermiso1_idx");

            entity.Property(e => e.ColaboradorIdColaborador).HasColumnName("Colaborador_idColaborador");
            entity.Property(e => e.ColaboradorPersonaCedula1).HasColumnName("Colaborador_Persona_Cedula1");
            entity.Property(e => e.ConGoceSalarial)
                .HasMaxLength(1)
                .IsFixedLength();
            entity.Property(e => e.Estado)
                .HasMaxLength(1)
                .IsFixedLength();
            entity.Property(e => e.TipoPermisoIdPermiso).HasColumnName("TipoPermiso_idPermiso");

            entity.HasOne(d => d.TipoPermisoIdPermisoNavigation).WithMany(p => p.Permisos)
                .HasForeignKey(d => d.TipoPermisoIdPermiso)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("permiso$fk_Permiso_TipoPermiso1");

            entity.HasOne(d => d.Colaborador).WithMany(p => p.Permisos)
                .HasForeignKey(d => new { d.ColaboradorIdColaborador, d.ColaboradorPersonaCedula1 })
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("permiso$fk_Permiso_Colaborador1");
        });

        modelBuilder.Entity<Persona>(entity =>
        {
            entity.HasKey(e => e.Cedula).HasName("PK_persona_Cedula");

            entity.ToTable("persona", "rrhh");

            entity.Property(e => e.Cedula).ValueGeneratedNever();
            entity.Property(e => e.Apellido1).HasMaxLength(100);
            entity.Property(e => e.Apellido2).HasMaxLength(100);
            entity.Property(e => e.Nombre).HasMaxLength(100);
        });

        modelBuilder.Entity<Provincium>(entity =>
        {
            entity.HasKey(e => e.IdProvincia).HasName("PK_provincia_idProvincia");

            entity.ToTable("provincia", "rrhh");

            entity.Property(e => e.IdProvincia)
                .ValueGeneratedNever()
                .HasColumnName("idProvincia");
            entity.Property(e => e.NombreProvincia)
                .HasMaxLength(100)
                .HasColumnName("nombreProvincia");
        });

        modelBuilder.Entity<Puesto>(entity =>
        {
            entity.HasKey(e => e.IdPuesto).HasName("PK_puesto_idPuesto");

            entity.ToTable("puesto", "rrhh");

            entity.Property(e => e.IdPuesto)
                .ValueGeneratedNever()
                .HasColumnName("idPuesto");
            entity.Property(e => e.NombrePuesto)
                .HasMaxLength(100)
                .HasColumnName("nombrePuesto");
        });

        modelBuilder.Entity<Rol>(entity =>
        {
            entity.HasKey(e => e.Idrolcolaborador).HasName("PK_rol_idrolcolaborador");

            entity.ToTable("rol", "rrhh");

            entity.Property(e => e.Idrolcolaborador)
                .ValueGeneratedNever()
                .HasColumnName("idrolcolaborador");
            entity.Property(e => e.Descripcion)
                .HasMaxLength(200)
                .HasColumnName("descripcion");
            entity.Property(e => e.NombreRol)
                .HasMaxLength(50)
                .HasColumnName("nombreRol");
        });

        modelBuilder.Entity<Telefono>(entity =>
        {
            entity.HasKey(e => new { e.NumeroTelefono, e.PersonaCedula }).HasName("PK_telefono_NumeroTelefono");

            entity.ToTable("telefono", "rrhh");

            entity.HasIndex(e => e.PersonaCedula, "fk_Telefono_Persona1_idx");

            entity.HasIndex(e => e.TiposTelefonoIdTiposTelefono, "fk_Telefono_TiposTelefono1_idx");

            entity.HasIndex(e => e.TelefonoEmergencia, "telefono$Telefono_Emergencia_UNIQUE").IsUnique();

            entity.HasIndex(e => e.NumeroTelefono, "telefono$Telefono_Persona_UNIQUE").IsUnique();

            entity.Property(e => e.NumeroTelefono).HasMaxLength(20);
            entity.Property(e => e.PersonaCedula).HasColumnName("Persona_Cedula");
            entity.Property(e => e.TelefonoEmergencia)
                .HasMaxLength(100)
                .HasColumnName("Telefono_Emergencia");
            entity.Property(e => e.TiposTelefonoIdTiposTelefono).HasColumnName("TiposTelefono_idTiposTelefono");

            entity.HasOne(d => d.PersonaCedulaNavigation).WithMany(p => p.Telefonos)
                .HasForeignKey(d => d.PersonaCedula)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("telefono$fk_Telefono_Persona1");

            entity.HasOne(d => d.TiposTelefonoIdTiposTelefonoNavigation).WithMany(p => p.Telefonos)
                .HasForeignKey(d => d.TiposTelefonoIdTiposTelefono)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("telefono$fk_Telefono_TiposTelefono1");
        });

        modelBuilder.Entity<Tipoincapacidad>(entity =>
        {
            entity.HasKey(e => e.IdIncapacidad).HasName("PK_tipoincapacidad_idIncapacidad");

            entity.ToTable("tipoincapacidad", "rrhh");

            entity.Property(e => e.IdIncapacidad)
                .ValueGeneratedNever()
                .HasColumnName("idIncapacidad");
            entity.Property(e => e.Descripcion).HasMaxLength(50);
        });

        modelBuilder.Entity<Tipoliquidacion>(entity =>
        {
            entity.HasKey(e => e.IdLiquidacion).HasName("PK_tipoliquidacion_idLiquidacion");

            entity.ToTable("tipoliquidacion", "rrhh");

            entity.Property(e => e.IdLiquidacion)
                .ValueGeneratedNever()
                .HasColumnName("idLiquidacion");
            entity.Property(e => e.Descrpcion).HasMaxLength(50);
        });

        modelBuilder.Entity<Tipopermiso>(entity =>
        {
            entity.HasKey(e => e.IdPermiso).HasName("PK_tipopermiso_idPermiso");

            entity.ToTable("tipopermiso", "rrhh");

            entity.Property(e => e.IdPermiso)
                .ValueGeneratedNever()
                .HasColumnName("idPermiso");
            entity.Property(e => e.Descricion).HasMaxLength(50);
        });

        modelBuilder.Entity<Tiposcorreoelectronico>(entity =>
        {
            entity.HasKey(e => e.IdTiposCorreoElectronico).HasName("PK_tiposcorreoelectronico_idTiposCorreoElectronico");

            entity.ToTable("tiposcorreoelectronico", "rrhh");

            entity.Property(e => e.IdTiposCorreoElectronico)
                .ValueGeneratedNever()
                .HasColumnName("idTiposCorreoElectronico");
            entity.Property(e => e.NombreTiposCorreo).HasMaxLength(100);
        });

        modelBuilder.Entity<Tipostelefono>(entity =>
        {
            entity.HasKey(e => e.IdTiposTelefono).HasName("PK_tipostelefono_idTiposTelefono");

            entity.ToTable("tipostelefono", "rrhh");

            entity.Property(e => e.IdTiposTelefono)
                .ValueGeneratedNever()
                .HasColumnName("idTiposTelefono");
            entity.Property(e => e.NombreTiposTelefonocol)
                .HasMaxLength(50)
                .HasColumnName("nombreTiposTelefonocol");
        });

        modelBuilder.Entity<Usuario>(entity =>
        {
            entity.HasKey(e => new { e.Idusuario, e.ColaboradorIdColaborador1, e.ColaboradorPersonaCedula1 }).HasName("PK_usuario_idusuario");

            entity.ToTable("usuario", "rrhh");

            entity.HasIndex(e => e.RolIdrolcolaborador, "fk_Colaborador_Rol1_idx");

            entity.HasIndex(e => new { e.ColaboradorIdColaborador1, e.ColaboradorPersonaCedula1 }, "fk_Usuario_Colaborador1_idx");

            entity.HasIndex(e => e.NombreUsuario, "usuario$Nombre_Usuario_UNIQUE").IsUnique();

            entity.HasIndex(e => e.Idusuario, "usuario$uq_usuario_id").IsUnique();

            entity.Property(e => e.Idusuario).HasColumnName("idusuario");
            entity.Property(e => e.ColaboradorIdColaborador1).HasColumnName("Colaborador_idColaborador1");
            entity.Property(e => e.ColaboradorPersonaCedula1).HasColumnName("Colaborador_Persona_Cedula1");
            entity.Property(e => e.Contrasena).HasMaxLength(255);
            entity.Property(e => e.NombreUsuario).HasMaxLength(50);
            entity.Property(e => e.RolIdrolcolaborador).HasColumnName("Rol_idrolcolaborador");

            entity.HasOne(d => d.RolIdrolcolaboradorNavigation).WithMany(p => p.Usuarios)
                .HasForeignKey(d => d.RolIdrolcolaborador)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("usuario$fk_Colaborador_Rol1");

            entity.HasOne(d => d.Colaborador).WithMany(p => p.Usuarios)
                .HasForeignKey(d => new { d.ColaboradorIdColaborador1, d.ColaboradorPersonaCedula1 })
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("usuario$fk_Usuario_Colaborador1");
        });

        modelBuilder.Entity<Vacacione>(entity =>
        {
            entity.HasKey(e => new { e.FechaInicio, e.FechaFin, e.ColaboradorIdColaborador, e.ColaboradorPersonaCedula }).HasName("PK_vacaciones_fechaInicio");

            entity.ToTable("vacaciones", "rrhh");

            entity.HasIndex(e => new { e.ColaboradorIdColaborador, e.ColaboradorPersonaCedula }, "fk_Vacaciones_Colaborador1_idx");

            entity.Property(e => e.FechaInicio).HasColumnName("fechaInicio");
            entity.Property(e => e.ColaboradorIdColaborador).HasColumnName("Colaborador_idColaborador");
            entity.Property(e => e.ColaboradorPersonaCedula).HasColumnName("Colaborador_Persona_Cedula");
            entity.Property(e => e.Estado)
                .HasMaxLength(1)
                .IsFixedLength();
            entity.Property(e => e.FechaResolucion).HasPrecision(0);
            entity.Property(e => e.FechaSolicitud).HasPrecision(0);

            entity.HasOne(d => d.Colaborador).WithMany(p => p.Vacaciones)
                .HasForeignKey(d => new { d.ColaboradorIdColaborador, d.ColaboradorPersonaCedula })
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("vacaciones$fk_Vacaciones_Colaborador1");
        });

        OnModelCreatingPartial(modelBuilder);
    }

    partial void OnModelCreatingPartial(ModelBuilder modelBuilder);
}
