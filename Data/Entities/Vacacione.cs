using System;
using System.Collections.Generic;

namespace RRHHGM.Data.Entities;

public partial class Vacacione
{
    public DateOnly FechaInicio { get; set; }

    public DateOnly FechaFin { get; set; }

    public int CantidadDias { get; set; }

    public byte[] Estado { get; set; } = null!;

    public DateTime FechaSolicitud { get; set; }

    public DateTime FechaResolucion { get; set; }

    public int ColaboradorIdColaborador { get; set; }

    public long ColaboradorPersonaCedula { get; set; }

    public virtual Colaborador Colaborador { get; set; } = null!;
}
