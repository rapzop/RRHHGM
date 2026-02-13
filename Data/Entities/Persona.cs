using System;
using System.Collections.Generic;

namespace RRHHGM.Data.Entities;

public partial class Persona
{
    public long Cedula { get; set; }

    public string Nombre { get; set; } = null!;

    public string Apellido1 { get; set; } = null!;

    public string Apellido2 { get; set; } = null!;

    public DateOnly FechaNacimiento { get; set; }

    public virtual ICollection<Colaborador> Colaboradors { get; set; } = new List<Colaborador>();

    public virtual ICollection<CorreoElectronico> CorreoElectronicos { get; set; } = new List<CorreoElectronico>();

    public virtual ICollection<Direccion> Direccions { get; set; } = new List<Direccion>();

    public virtual ICollection<Telefono> Telefonos { get; set; } = new List<Telefono>();
}
