using System;
using System.Collections.Generic;

namespace RRHHGM.Data.Entities;

public partial class Canton
{
    public int IdCanton { get; set; }

    public string NombreCantoncol { get; set; } = null!;

    public int ProvinciaIdProvincia { get; set; }

    public virtual ICollection<Distrito> Distritos { get; set; } = new List<Distrito>();

    public virtual Provincium ProvinciaIdProvinciaNavigation { get; set; } = null!;
}
