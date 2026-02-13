using System;
using System.Collections.Generic;

namespace RRHHGM.Data.Entities;

public partial class Nomina
{
    public int IdNomina { get; set; }

    public DateOnly PeriodoInicio { get; set; }

    public DateOnly PeriodoFinaliza { get; set; }

    public decimal SalarioBase { get; set; }

    public decimal Deducciones { get; set; }

    public decimal SalarioNeto { get; set; }

    public byte[] Estado { get; set; } = null!;

    public decimal HorasExtras { get; set; }

    public DateOnly FechaPago { get; set; }

    public int CantFeriados { get; set; }

    public int ColaboradorIdColaborador { get; set; }

    public long ColaboradorPersonaCedula1 { get; set; }

    public virtual Colaborador Colaborador { get; set; } = null!;
}
