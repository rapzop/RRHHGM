using System;
using System.Collections.Generic;

namespace RRHHGM.Data.Entities;

public partial class Asistencium
{
    public DateOnly Fecha { get; set; }

    public TimeOnly Hora { get; set; }

    public int MovimientosIdMovimientos { get; set; }

    public int ColaboradorIdColaborador { get; set; }

    public long ColaboradorPersonaCedula1 { get; set; }

    public virtual Colaborador Colaborador { get; set; } = null!;

    public virtual Movimiento MovimientosIdMovimientosNavigation { get; set; } = null!;
}
