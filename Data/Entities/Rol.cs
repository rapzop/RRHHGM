using System;
using System.Collections.Generic;

namespace RRHHGM.Data.Entities;

public partial class Rol
{
    public int Idrolcolaborador { get; set; }

    public string NombreRol { get; set; } = null!;

    public string Descripcion { get; set; } = null!;

    public virtual ICollection<Usuario> Usuarios { get; set; } = new List<Usuario>();
}
