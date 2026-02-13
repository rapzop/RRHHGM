using System;
using System.Collections.Generic;

namespace RRHHGM.Data.Entities;

public partial class Tipoincapacidad
{
    public string Descripcion { get; set; } = null!;

    public int IdIncapacidad { get; set; }

    public virtual ICollection<Incapacidade> Incapacidades { get; set; } = new List<Incapacidade>();
}
