using System;
using System.Collections.Generic;

namespace RRHHGM.Data.Entities;

public partial class Aguinaldo
{
    public int Ano { get; set; }

    public decimal Monto { get; set; }

    public DateOnly FechaPago { get; set; }

    public int ColaboradorIdColaborador { get; set; }

    public long ColaboradorPersonaCedula1 { get; set; }

    public virtual Colaborador Colaborador { get; set; } = null!;
}
