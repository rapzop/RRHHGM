using System;
using System.Collections.Generic;

namespace RRHHGM.Data.Entities;

public partial class Tipoliquidacion
{
    public int IdLiquidacion { get; set; }

    public string Descrpcion { get; set; } = null!;

    public virtual ICollection<Liquidacion> Liquidacions { get; set; } = new List<Liquidacion>();
}
