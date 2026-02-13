using System;
using System.Collections.Generic;

namespace RRHHGM.Data.Entities;

public partial class Provincium
{
    public int IdProvincia { get; set; }

    public string NombreProvincia { get; set; } = null!;

    public virtual ICollection<Canton> Cantons { get; set; } = new List<Canton>();
}
