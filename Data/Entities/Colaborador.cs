using System;
using System.Collections.Generic;

namespace RRHHGM.Data.Entities;

public partial class Colaborador
{
    public DateOnly FechaIngreso { get; set; }

    public decimal SalarioBase { get; set; }

    public byte[] Estado { get; set; } = null!;

    public int IdColaborador { get; set; }

    public int PuestoIdPuesto { get; set; }

    public int DepartamentoIdDepartamento { get; set; }

    public long PersonaCedula1 { get; set; }

    public virtual ICollection<Aguinaldo> Aguinaldos { get; set; } = new List<Aguinaldo>();

    public virtual ICollection<Asistencium> Asistencia { get; set; } = new List<Asistencium>();

    public virtual Departamento DepartamentoIdDepartamentoNavigation { get; set; } = null!;

    public virtual ICollection<Evaluacionrendimiento> Evaluacionrendimientos { get; set; } = new List<Evaluacionrendimiento>();

    public virtual ICollection<Horario> Horarios { get; set; } = new List<Horario>();

    public virtual ICollection<Horesextra> Horesextras { get; set; } = new List<Horesextra>();

    public virtual ICollection<Incapacidade> Incapacidades { get; set; } = new List<Incapacidade>();

    public virtual ICollection<Liquidacion> Liquidacions { get; set; } = new List<Liquidacion>();

    public virtual ICollection<Nomina> Nominas { get; set; } = new List<Nomina>();

    public virtual ICollection<Notificacione> Notificaciones { get; set; } = new List<Notificacione>();

    public virtual ICollection<Permiso> Permisos { get; set; } = new List<Permiso>();

    public virtual Persona PersonaCedula1Navigation { get; set; } = null!;

    public virtual Puesto PuestoIdPuestoNavigation { get; set; } = null!;

    public virtual ICollection<Usuario> Usuarios { get; set; } = new List<Usuario>();

    public virtual ICollection<Vacacione> Vacaciones { get; set; } = new List<Vacacione>();
}
