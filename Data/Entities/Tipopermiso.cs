using System;
using System.Collections.Generic;

namespace RRHHGM.Data.Entities;

public partial class Tipopermiso
{
    public string Descricion { get; set; } = null!;

    public int IdPermiso { get; set; }

    public virtual ICollection<Permiso> Permisos { get; set; } = new List<Permiso>();
}
