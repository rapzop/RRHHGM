using System;
using System.Collections.Generic;

namespace RRHHGM.Data.Entities;

public partial class Movimiento
{
    public int IdMovimientos { get; set; }

    public string Descripcion { get; set; } = null!;

    public byte[] EsEntrada { get; set; } = null!;

    public virtual ICollection<Asistencium> Asistencia { get; set; } = new List<Asistencium>();
}
