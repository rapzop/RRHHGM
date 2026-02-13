using System;
using System.Collections.Generic;

namespace RRHHGM.Data.Entities;

public partial class Distrito
{
    public int IsDistrito { get; set; }

    public string NombreDistrito { get; set; } = null!;

    public int CantonIdCanton { get; set; }

    public virtual Canton CantonIdCantonNavigation { get; set; } = null!;

    public virtual ICollection<Direccion> Direccions { get; set; } = new List<Direccion>();
}
