using System;
using System.Collections.Generic;

namespace RRHHGM.Data.Entities;

public partial class Liquidacion
{
    public int IdLiquidacion { get; set; }

    public decimal MontoLiquidacion { get; set; }

    public DateOnly Fechaliquidacion { get; set; }

    public int TipoLiquidacionIdLiquidacion { get; set; }

    public int ColaboradorIdColaborador { get; set; }

    public long ColaboradorPersonaCedula1 { get; set; }

    public virtual Colaborador Colaborador { get; set; } = null!;

    public virtual Tipoliquidacion TipoLiquidacionIdLiquidacionNavigation { get; set; } = null!;
}
